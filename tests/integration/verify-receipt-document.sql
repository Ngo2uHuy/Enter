-- capability: PUR-04, INV-02, FIN-04, IAM-04
-- WP-10 ONLY / SEQ-01: never execute during coding.
-- Run with erp_app on an isolated database after the real API has posted a synthetic multi-line receipt.
-- Caller supplies tenant_id/company_id/principal_id from the verified synthetic API fixture and receipt_document_id.
-- Example input: psql ... -v tenant_id=<id> -v company_id=<id> -v principal_id=<id> -v receipt_document_id=<API result> -f this-file.sql
-- All probes run under an outer ROLLBACK. No fabricated posted fixture is committed.
\set ON_ERROR_STOP on
BEGIN;
SELECT set_config('erp.tenant_id', (:'tenant_id'::uuid)::text, true),
       set_config('erp.company_ids', (:'company_id'::uuid)::text, true),
       set_config('erp.principal', (:'principal_id'::uuid)::text, true),
       set_config('erp.correlation_id', 'wp10-receipt-document-probes', true);
SELECT set_config('erp_test.receipt_document_id', :'receipt_document_id', true);
DO $checks$
DECLARE
    document purchasing.goods_receipt_document%ROWTYPE;
    line purchasing.goods_receipt%ROWTYPE;
    candidate purchasing.goods_receipt_document%ROWTYPE;
    candidate_line purchasing.goods_receipt%ROWTYPE;
    candidate_id uuid;
    child_count integer;
    journal_lines integer;
    total_debit numeric;
    total_credit numeric;
BEGIN
    IF current_user <> 'erp_app' THEN RAISE EXCEPTION 'WP-10 precondition: execute as restricted erp_app'; END IF;
    SELECT * INTO document FROM purchasing.goods_receipt_document
        WHERE id = current_setting('erp_test.receipt_document_id')::uuid AND status = 'posted';
    IF NOT FOUND OR document.line_count < 2 THEN
        RAISE EXCEPTION 'WP-10 precondition: a visible actual API-posted multi-line receipt is required';
    END IF;
    IF NOT EXISTS (SELECT 1 FROM purchasing.purchase_order p WHERE p.tenant_id = document.tenant_id
        AND p.company_id = document.company_id AND p.id = document.po_id AND p.approved_by IS NOT NULL
        AND p.status IN ('partially_received', 'received')) THEN
        RAISE EXCEPTION 'WP-10 precondition: use the fresh receipt fixture before any PO amendments';
    END IF;
    SELECT count(*) INTO child_count FROM purchasing.goods_receipt
        WHERE tenant_id = document.tenant_id AND company_id = document.company_id AND receipt_document_id = document.id;
    SELECT count(*), sum(debit), sum(credit) INTO journal_lines, total_debit, total_credit FROM finance.journal_line
        WHERE tenant_id = document.tenant_id AND company_id = document.company_id
            AND journal_id = document.journal_id AND posting_date = document.receipt_date;
    IF child_count <> document.line_count OR journal_lines <> child_count * 2
        OR total_debit <> document.functional_amount OR total_credit <> document.functional_amount THEN
        RAISE EXCEPTION 'PUR-04 FAIL: actual document/line/journal cardinality or exact balance mismatch';
    END IF;
    SELECT * INTO line FROM purchasing.goods_receipt
        WHERE tenant_id = document.tenant_id AND company_id = document.company_id
            AND receipt_document_id = document.id ORDER BY document_line_no LIMIT 1;

    BEGIN
        UPDATE purchasing.goods_receipt_document SET receipt_no = receipt_no || '-tamper'
            WHERE tenant_id = document.tenant_id AND company_id = document.company_id AND id = document.id;
        RAISE EXCEPTION 'PUR-04 FAIL: posted header edit was accepted';
    EXCEPTION WHEN SQLSTATE 'ERB01' THEN
        IF SQLERRM <> 'pur.receipt_document.posted_immutable' THEN RAISE; END IF;
    END;
    BEGIN
        UPDATE purchasing.goods_receipt SET quantity = quantity + 1
            WHERE tenant_id = line.tenant_id AND company_id = line.company_id AND id = line.id;
        RAISE EXCEPTION 'PUR-04 FAIL: posted line edit was accepted';
    EXCEPTION WHEN SQLSTATE 'ERB01' THEN
        IF SQLERRM <> 'pur.receipt.posted_immutable' THEN RAISE; END IF;
    END;
    BEGIN
        candidate_line := line;
        candidate_line.id := gen_random_uuid();
        candidate_line.receipt_no := 'PROBE-' || candidate_line.id::text;
        INSERT INTO purchasing.goods_receipt SELECT (candidate_line).*;
        RAISE EXCEPTION 'PUR-04 FAIL: late append to a posted receipt document was accepted';
    EXCEPTION WHEN SQLSTATE 'ERB01' THEN
        IF SQLERRM <> 'pur.receipt_document.line_invalid' THEN RAISE; END IF;
    END;

    -- UPDATE must not attach a legacy draft row to a receipt that was already posted.
    candidate_line := line; candidate_line.id := gen_random_uuid();
    candidate_line.receipt_no := 'PROBE-' || candidate_line.id::text;
    candidate_line.status := 'draft'; candidate_line.posted_by := NULL; candidate_line.returned_qty := 0;
    candidate_line.receipt_document_id := NULL; candidate_line.document_line_no := NULL;
    candidate_line.functional_amount := NULL; candidate_line.inventory_account_id := NULL;
    candidate_line.grni_account_id := NULL; candidate_line.account_policy_version := NULL;
    BEGIN
        INSERT INTO purchasing.goods_receipt SELECT (candidate_line).*;
        UPDATE purchasing.goods_receipt SET receipt_document_id = document.id, document_line_no = document.line_count + 1,
            functional_amount = line.functional_amount, inventory_account_id = line.inventory_account_id,
            grni_account_id = line.grni_account_id, account_policy_version = line.account_policy_version,
            status = 'posted', posted_by = created_by
            WHERE tenant_id = candidate_line.tenant_id AND company_id = candidate_line.company_id AND id = candidate_line.id;
        RAISE EXCEPTION 'PUR-04 FAIL: legacy draft could be attached after document posting';
    EXCEPTION WHEN SQLSTATE 'ERB01' THEN
        IF SQLERRM <> 'pur.receipt_document.line_immutable' THEN RAISE; END IF;
    END;
    IF EXISTS (SELECT 1 FROM purchasing.goods_receipt WHERE tenant_id = candidate_line.tenant_id
        AND company_id = candidate_line.company_id AND id = candidate_line.id) THEN
        RAISE EXCEPTION 'PUR-04 FAIL: rejected attachment retained its draft source';
    END IF;

    -- A draft assembly cannot be committed without its complete stock/journal effects.
    candidate := document;
    candidate.id := gen_random_uuid();
    candidate_id := candidate.id;
    candidate.receipt_no := 'PROBE-' || candidate.id::text;
    candidate.status := 'draft'; candidate.posted_by := NULL; candidate.journal_id := NULL;
    BEGIN
        INSERT INTO purchasing.goods_receipt_document SELECT (candidate).*;
        SET CONSTRAINTS ALL IMMEDIATE;
        RAISE EXCEPTION 'PUR-04 FAIL: incomplete assembly was accepted';
    EXCEPTION WHEN SQLSTATE 'ERB01' THEN
        IF SQLERRM <> 'pur.receipt_document.incomplete' THEN RAISE; END IF;
    END;
    IF EXISTS (SELECT 1 FROM purchasing.goods_receipt_document WHERE tenant_id = document.tenant_id
        AND company_id = document.company_id AND id = candidate_id) THEN
        RAISE EXCEPTION 'PUR-04 FAIL: failed deferred assembly survived rollback';
    END IF;

    -- Missing later lines must reject the whole transaction even when the first line has a valid source snapshot.
    candidate.id := gen_random_uuid(); candidate_id := candidate.id;
    candidate.receipt_no := 'PROBE-' || candidate.id::text; candidate.line_count := 2;
    candidate.total_amount := round(line.quantity * line.unit_cost,
        (SELECT minor_unit::integer FROM platform.currency WHERE code = document.currency_code));
    candidate.functional_amount := line.functional_amount;
    candidate_line := line; candidate_line.id := gen_random_uuid(); candidate_line.receipt_document_id := candidate.id;
    candidate_line.document_line_no := 1; candidate_line.receipt_no := candidate.receipt_no; candidate_line.returned_qty := 0; candidate_line.status := 'posted';
    BEGIN
        INSERT INTO purchasing.goods_receipt_document SELECT (candidate).*;
        INSERT INTO purchasing.goods_receipt SELECT (candidate_line).*;
        UPDATE purchasing.goods_receipt_document SET status = 'posted', posted_by = created_by, journal_id = document.journal_id
            WHERE tenant_id = candidate.tenant_id AND company_id = candidate.company_id AND id = candidate.id;
        SET CONSTRAINTS ALL IMMEDIATE;
        RAISE EXCEPTION 'PUR-04 FAIL: partial document was accepted';
    EXCEPTION WHEN SQLSTATE 'ERB01' THEN
        IF SQLERRM <> 'pur.receipt_document.totals_mismatch' THEN RAISE; END IF;
    END;
    IF EXISTS (SELECT 1 FROM purchasing.goods_receipt_document WHERE tenant_id = document.tenant_id
        AND company_id = document.company_id AND id = candidate_id)
        OR EXISTS (SELECT 1 FROM purchasing.goods_receipt WHERE tenant_id = document.tenant_id
            AND company_id = document.company_id AND receipt_document_id = candidate_id) THEN
        RAISE EXCEPTION 'PUR-04 FAIL: rejected partial receipt left source rows';
    END IF;
    RAISE NOTICE 'PUR-04 receipt document SQL probes passed for this fixture only';
END;
$checks$;
ROLLBACK;
