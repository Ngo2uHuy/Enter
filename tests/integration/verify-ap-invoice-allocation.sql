-- capability: AP-01, AP-02, PUR-05, CAS-02, IAM-04
-- WP-10 ONLY / SEQ-01: never execute during coding.
-- Use erp_app in an isolated database after the real API creates a synthetic multi-line AP invoice
-- and matches every line against approved PO sources. The invoice must still be unposted.
-- Inputs: tenant_id, company_id, principal_id, invoice_id (actual synthetic API result).
-- Example: psql ... -v tenant_id=<id> -v company_id=<id> -v principal_id=<id> -v invoice_id=<id> -f this-file.sql
-- All mutations are rolled back. This does not fabricate legal approval, post an invoice, or prove concurrency.
\set ON_ERROR_STOP on
BEGIN;
SELECT set_config('erp.tenant_id', (:'tenant_id'::uuid)::text, true),
       set_config('erp.company_ids', (:'company_id'::uuid)::text, true),
       set_config('erp.principal', (:'principal_id'::uuid)::text, true),
       set_config('erp.correlation_id', 'wp10-ap-allocation-probes', true);
SELECT set_config('erp_test.invoice_id', :'invoice_id', true);
DO $checks$
DECLARE
    invoice payables.supplier_invoice%ROWTYPE;
    allocation payables.supplier_invoice_line%ROWTYPE;
    candidate payables.supplier_invoice_line%ROWTYPE;
    source_match purchasing.invoice_match%ROWTYPE;
    line_count integer;
    last_line integer;
    original_company_scope text;
    original_tenant_scope text;
BEGIN
    IF current_user <> 'erp_app' THEN RAISE EXCEPTION 'WP-10 precondition: execute as restricted erp_app'; END IF;
    SELECT * INTO invoice FROM payables.supplier_invoice
        WHERE id = current_setting('erp_test.invoice_id')::uuid;
    IF NOT FOUND OR invoice.state NOT IN ('draft', 'submitted', 'approved') THEN
        RAISE EXCEPTION 'WP-10 precondition: actual API-created visible unposted invoice required';
    END IF;
    SELECT count(*), max(line_no) INTO line_count, last_line FROM payables.supplier_invoice_line
        WHERE tenant_id = invoice.tenant_id AND company_id = invoice.company_id AND invoice_id = invoice.id;
    IF line_count < 2 OR last_line >= 100 OR NOT payables.invoice_match_ready(invoice.tenant_id, invoice.company_id, invoice.id) THEN
        RAISE EXCEPTION 'WP-10 precondition: use 2..99 lines with current valid source matches';
    END IF;
    IF (SELECT count(*) FROM payables.supplier_invoice_line WHERE tenant_id = invoice.tenant_id
        AND company_id = invoice.company_id AND invoice_id = invoice.id AND net_amount > 0 AND net_amount < invoice.subtotal_amount) < 2 THEN
        RAISE EXCEPTION 'WP-10 precondition: at least two positive lines must differ from header subtotal to exercise multi-line matching';
    END IF;
    SELECT * INTO allocation FROM payables.supplier_invoice_line
        WHERE tenant_id = invoice.tenant_id AND company_id = invoice.company_id AND invoice_id = invoice.id
        ORDER BY line_no LIMIT 1;
    SELECT * INTO source_match FROM purchasing.invoice_match
        WHERE tenant_id = invoice.tenant_id AND company_id = invoice.company_id
            AND supplier_invoice_id = invoice.id AND is_current ORDER BY id LIMIT 1;

    BEGIN
        candidate := allocation; candidate.id := gen_random_uuid(); candidate.line_no := last_line + 1;
        INSERT INTO payables.supplier_invoice_line SELECT (candidate).*;
        RAISE EXCEPTION 'AP-01 FAIL: late append after matching accepted';
    EXCEPTION WHEN raise_exception THEN
        IF SQLERRM <> 'Invoice lines sealed' THEN RAISE; END IF;
    END;
    BEGIN
        UPDATE payables.supplier_invoice_line SET net_amount = net_amount + 1
            WHERE tenant_id = invoice.tenant_id AND company_id = invoice.company_id
                AND invoice_id = invoice.id AND id = allocation.id;
        RAISE EXCEPTION 'AP-01 FAIL: immutable invoice line edit accepted';
    EXCEPTION WHEN insufficient_privilege THEN
        NULL; -- erp_app deliberately has SELECT/INSERT only on sealed allocation lines.
    WHEN raise_exception THEN
        IF SQLERRM <> 'Invoice lines are immutable; cancel and recreate draft' THEN RAISE; END IF;
    END;

    BEGIN
        UPDATE payables.supplier_invoice SET subtotal_amount = subtotal_amount + 1,
            total_amount = total_amount + 1, open_amount = open_amount + 1
            WHERE tenant_id = invoice.tenant_id AND company_id = invoice.company_id AND id = invoice.id;
        SET CONSTRAINTS ALL IMMEDIATE;
        RAISE EXCEPTION 'AP-01 FAIL: header totals diverged from allocation lines';
    EXCEPTION WHEN raise_exception THEN
        IF SQLERRM NOT IN ('Invoice financial fields immutable; recreate draft', 'Invoice line/header totals differ') THEN RAISE; END IF;
    END;

    -- A valid historical match must become unusable after a source approval revision changes.
    BEGIN
        UPDATE purchasing.purchase_order SET row_version = row_version + 1
            WHERE tenant_id = invoice.tenant_id AND company_id = invoice.company_id AND id = source_match.po_id;
        IF NOT payables.invoice_match_ready(invoice.tenant_id, invoice.company_id, invoice.id) THEN
            RAISE EXCEPTION 'PUR-05 FAIL: ordinary PO row version incorrectly invalidated approval revision';
        END IF;
        UPDATE purchasing.purchase_order SET revision_no = revision_no + 1, row_version = row_version + 1
            WHERE tenant_id = invoice.tenant_id AND company_id = invoice.company_id AND id = source_match.po_id;
        IF payables.invoice_match_ready(invoice.tenant_id, invoice.company_id, invoice.id) THEN
            RAISE EXCEPTION 'PUR-05 FAIL: changed PO revision retained payment eligibility';
        END IF;
        RAISE EXCEPTION 'Rollback source revision probe' USING ERRCODE = 'ERB99';
    EXCEPTION WHEN SQLSTATE 'ERB99' THEN NULL;
    END;
    IF NOT payables.invoice_match_ready(invoice.tenant_id, invoice.company_id, invoice.id) THEN
        RAISE EXCEPTION 'PUR-05 FAIL: source probe rollback did not restore eligibility';
    END IF;

    SELECT * INTO source_match FROM purchasing.invoice_match
        WHERE tenant_id = invoice.tenant_id AND company_id = invoice.company_id
            AND supplier_invoice_id = invoice.id AND is_current AND receipt_id IS NOT NULL ORDER BY id LIMIT 1;
    IF FOUND THEN
        BEGIN
            -- Simulate a changed receipt snapshot, not an actual stock return or its accounting.
            UPDATE purchasing.goods_receipt SET row_version = row_version + 1
                WHERE tenant_id = invoice.tenant_id AND company_id = invoice.company_id AND id = source_match.receipt_id;
            IF payables.invoice_match_ready(invoice.tenant_id, invoice.company_id, invoice.id) THEN
                RAISE EXCEPTION 'PUR-05 FAIL: changed receipt snapshot retained payment eligibility';
            END IF;
            RAISE EXCEPTION 'Rollback receipt snapshot probe' USING ERRCODE = 'ERB99';
        EXCEPTION WHEN SQLSTATE 'ERB99' THEN NULL;
        END;
    ELSE
        RAISE NOTICE 'Receipt-version probe skipped: fixture contains only two-way matches';
    END IF;

    -- Readiness and rows must remain scoped even when the caller knows a real invoice UUID.
    original_company_scope := current_setting('erp.company_ids');
    original_tenant_scope := current_setting('erp.tenant_id');
    PERFORM set_config('erp.company_ids', gen_random_uuid()::text, true);
    IF EXISTS (SELECT 1 FROM payables.supplier_invoice_line WHERE invoice_id = invoice.id)
        OR payables.invoice_match_ready(invoice.tenant_id, invoice.company_id, invoice.id) THEN
        RAISE EXCEPTION 'IAM-04 FAIL: invoice allocation leaked across company scope';
    END IF;
    PERFORM set_config('erp.company_ids', original_company_scope, true);
    PERFORM set_config('erp.tenant_id', gen_random_uuid()::text, true);
    IF EXISTS (SELECT 1 FROM payables.supplier_invoice_line WHERE invoice_id = invoice.id)
        OR payables.invoice_match_ready(invoice.tenant_id, invoice.company_id, invoice.id) THEN
        RAISE EXCEPTION 'IAM-04 FAIL: invoice allocation leaked across tenant scope';
    END IF;
    PERFORM set_config('erp.tenant_id', original_tenant_scope, true);
    IF payables.invoice_match_ready(invoice.tenant_id, invoice.company_id, gen_random_uuid()) THEN
        RAISE EXCEPTION 'AP-02 FAIL: missing invoice was payment-eligible';
    END IF;
    RAISE NOTICE 'AP allocation probes passed for this fixture only; posting/payment/concurrency gates remain separate';
END;
$checks$;
ROLLBACK;
