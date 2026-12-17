-- capability: PUR-04, INV-02, FIN-04, IAM-04
-- adr: ADR-003, ADR-004, ADR-007, ADR-013
-- Additive document header; existing receipt IDs remain the immutable line sources used by stock/matching/returns.
CREATE TABLE purchasing.goods_receipt_document (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    receipt_no text NOT NULL,
    po_id uuid NOT NULL,
    warehouse_id uuid NOT NULL,
    receipt_date date NOT NULL,
    currency_code text NOT NULL REFERENCES platform.currency (code),
    total_amount numeric(28,8) NOT NULL,
    ledger_id uuid NOT NULL,
    functional_currency text NOT NULL REFERENCES platform.currency (code),
    functional_scale integer NOT NULL,
    functional_amount numeric(28,8) NOT NULL,
    policy_version text NOT NULL,
    line_count integer NOT NULL,
    status text NOT NULL,
    created_by uuid NOT NULL REFERENCES identity.user_account (id),
    posted_by uuid REFERENCES identity.user_account (id),
    journal_id uuid,
    row_version bigint NOT NULL DEFAULT 1,
    created_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT pur_gr_doc_pk PRIMARY KEY (tenant_id, company_id, id),
    CONSTRAINT pur_gr_doc_no_uq UNIQUE (tenant_id, company_id, receipt_no),
    CONSTRAINT pur_gr_doc_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
    CONSTRAINT pur_gr_doc_po_fk FOREIGN KEY (tenant_id, company_id, po_id) REFERENCES purchasing.purchase_order (tenant_id, company_id, id),
    CONSTRAINT pur_gr_doc_wh_fk FOREIGN KEY (tenant_id, company_id, warehouse_id) REFERENCES platform.warehouse (tenant_id, company_id, id),
    CONSTRAINT pur_gr_doc_ledger_fk FOREIGN KEY (tenant_id, company_id, ledger_id) REFERENCES finance.ledger (tenant_id, company_id, id),
    CONSTRAINT pur_gr_doc_journal_fk FOREIGN KEY (tenant_id, company_id, journal_id) REFERENCES finance.journal (tenant_id, company_id, id),
    CONSTRAINT pur_gr_doc_state_ck CHECK (status IN ('draft', 'posted') AND line_count BETWEEN 1 AND 100 AND row_version = 1
        AND total_amount > 0 AND functional_amount > 0 AND functional_scale BETWEEN 0 AND 8
        AND functional_amount = round(functional_amount, functional_scale)
        AND (status <> 'posted' OR (posted_by IS NOT NULL AND journal_id IS NOT NULL))),
    CONSTRAINT pur_gr_doc_no_ck CHECK (length(receipt_no) BETWEEN 1 AND 64)
);
CREATE INDEX pur_gr_doc_po_ix ON purchasing.goods_receipt_document (tenant_id, company_id, po_id, receipt_date);
CREATE INDEX pur_gr_doc_wh_ix ON purchasing.goods_receipt_document (tenant_id, company_id, warehouse_id, created_at, id);
ALTER TABLE purchasing.goods_receipt_document ENABLE ROW LEVEL SECURITY;
ALTER TABLE purchasing.goods_receipt_document FORCE ROW LEVEL SECURITY;
CREATE POLICY pur_gr_doc_company_iso ON purchasing.goods_receipt_document
    USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
GRANT SELECT, INSERT, UPDATE ON purchasing.goods_receipt_document TO erp_app;
GRANT SELECT ON purchasing.goods_receipt_document TO erp_report;

ALTER TABLE purchasing.goods_receipt
    ADD COLUMN receipt_document_id uuid,
    ADD COLUMN document_line_no integer,
    ADD COLUMN functional_amount numeric(28,8),
    ADD COLUMN inventory_account_id uuid,
    ADD COLUMN grni_account_id uuid,
    ADD COLUMN account_policy_version text,
    ADD COLUMN item_code text,
    ADD COLUMN item_name text,
    ADD COLUMN uom_code text,
    ADD COLUMN base_uom_code text,
    ADD CONSTRAINT pur_gr_document_fk FOREIGN KEY (tenant_id, company_id, receipt_document_id)
        REFERENCES purchasing.goods_receipt_document (tenant_id, company_id, id),
    ADD CONSTRAINT pur_gr_doc_line_uq UNIQUE (tenant_id, company_id, receipt_document_id, document_line_no),
    ADD CONSTRAINT pur_gr_doc_source_uq UNIQUE (tenant_id, company_id, receipt_document_id, po_line_id),
    ADD CONSTRAINT pur_gr_inventory_account_fk FOREIGN KEY (tenant_id, company_id, inventory_account_id) REFERENCES finance.account (tenant_id, company_id, id),
    ADD CONSTRAINT pur_gr_grni_account_fk FOREIGN KEY (tenant_id, company_id, grni_account_id) REFERENCES finance.account (tenant_id, company_id, id),
    ADD CONSTRAINT pur_gr_document_snapshot_ck CHECK (
        (receipt_document_id IS NULL AND document_line_no IS NULL AND functional_amount IS NULL
            AND inventory_account_id IS NULL AND grni_account_id IS NULL AND account_policy_version IS NULL)
        OR (receipt_document_id IS NOT NULL AND document_line_no IS NOT NULL AND functional_amount IS NOT NULL
            AND inventory_account_id IS NOT NULL AND grni_account_id IS NOT NULL AND account_policy_version IS NOT NULL
            AND item_code IS NOT NULL AND item_name IS NOT NULL AND uom_code IS NOT NULL AND base_uom_code IS NOT NULL
            AND document_line_no BETWEEN 1 AND 100 AND functional_amount > 0 AND inventory_account_id <> grni_account_id
            AND status IN ('posted', 'reversed') AND length(account_policy_version) > 0)),
    ADD CONSTRAINT pur_gr_display_snapshot_ck CHECK (
        (item_code IS NULL AND item_name IS NULL AND uom_code IS NULL AND base_uom_code IS NULL)
        OR (item_code IS NOT NULL AND item_name IS NOT NULL AND uom_code IS NOT NULL AND base_uom_code IS NOT NULL));
CREATE INDEX pur_gr_document_ix ON purchasing.goods_receipt (tenant_id, company_id, receipt_document_id, document_line_no);

CREATE FUNCTION purchasing.guard_receipt_document_header() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.status = 'posted' OR TG_OP = 'DELETE' THEN
        RAISE EXCEPTION 'pur.receipt_document.posted_immutable' USING ERRCODE = 'ERB01';
    END IF;
    IF NEW.status <> 'posted' OR NEW.posted_by <> NEW.created_by
        OR (to_jsonb(NEW) - ARRAY['status', 'posted_by', 'journal_id'])
            IS DISTINCT FROM (to_jsonb(OLD) - ARRAY['status', 'posted_by', 'journal_id']) THEN
        RAISE EXCEPTION 'pur.receipt_document.invalid_transition' USING ERRCODE = 'ERB01';
    END IF;
    RETURN NEW;
END;
$$;
CREATE TRIGGER pur_gr_document_immutable BEFORE UPDATE OR DELETE ON purchasing.goods_receipt_document
    FOR EACH ROW EXECUTE FUNCTION purchasing.guard_receipt_document_header();

CREATE FUNCTION purchasing.guard_receipt_document_line() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE
    d purchasing.goods_receipt_document%ROWTYPE;
BEGIN
    IF TG_OP = 'UPDATE' THEN
        IF ROW(NEW.receipt_document_id, NEW.document_line_no) IS DISTINCT FROM ROW(OLD.receipt_document_id, OLD.document_line_no) THEN
            RAISE EXCEPTION 'pur.receipt_document.line_immutable' USING ERRCODE = 'ERB01';
        END IF;
        RETURN NEW;
    END IF;
    IF NEW.receipt_document_id IS NULL THEN RETURN NEW; END IF;
    SELECT * INTO d FROM purchasing.goods_receipt_document
        WHERE tenant_id = NEW.tenant_id AND company_id = NEW.company_id AND id = NEW.receipt_document_id FOR UPDATE;
    IF NOT FOUND OR d.status <> 'draft' OR d.po_id <> NEW.po_id OR d.warehouse_id <> NEW.warehouse_id
        OR d.receipt_date <> NEW.receipt_date OR d.created_by <> NEW.created_by OR d.created_by <> NEW.posted_by
        OR NEW.document_line_no > d.line_count OR NEW.functional_amount <> round(NEW.functional_amount, d.functional_scale)
        OR NEW.status <> 'posted' OR NEW.returned_qty <> 0 OR (d.line_count > 1 AND NEW.po_line_id IS NULL)
        OR (NEW.document_line_no = 1 AND NEW.receipt_no <> d.receipt_no) THEN
        RAISE EXCEPTION 'pur.receipt_document.line_invalid' USING ERRCODE = 'ERB01';
    END IF;
    RETURN NEW;
END;
$$;
CREATE TRIGGER pur_gr_document_line_guard BEFORE INSERT OR UPDATE ON purchasing.goods_receipt
    FOR EACH ROW EXECUTE FUNCTION purchasing.guard_receipt_document_line();

CREATE FUNCTION purchasing.check_receipt_document_posting() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE
    d purchasing.goods_receipt_document%ROWTYPE;
    actual_count bigint;
    actual_functional numeric;
    actual_transaction numeric;
BEGIN
    -- INSERT draft and seal happen in the same transaction: inspect the final row, never the event's old snapshot.
    SELECT * INTO d FROM purchasing.goods_receipt_document
        WHERE tenant_id = NEW.tenant_id AND company_id = NEW.company_id AND id = NEW.id;
    IF NOT FOUND OR d.status <> 'posted' OR NOT EXISTS (
        SELECT 1 FROM purchasing.purchase_order p WHERE p.tenant_id = d.tenant_id AND p.company_id = d.company_id AND p.id = d.po_id
            AND p.created_by <> d.posted_by AND p.approved_by IS NOT NULL AND p.status IN ('partially_received', 'received')
    ) THEN
        RAISE EXCEPTION 'pur.receipt_document.incomplete' USING ERRCODE = 'ERB01';
    END IF;
    SELECT count(*), coalesce(sum(r.functional_amount), 0), coalesce(sum(round(r.quantity * r.unit_cost, c.minor_unit::integer)), 0)
        INTO actual_count, actual_functional, actual_transaction
    FROM purchasing.goods_receipt r JOIN platform.currency c ON c.code = d.currency_code
    WHERE r.tenant_id = d.tenant_id AND r.company_id = d.company_id AND r.receipt_document_id = d.id;
    IF actual_count <> d.line_count OR actual_functional <> d.functional_amount OR actual_transaction <> d.total_amount THEN
        RAISE EXCEPTION 'pur.receipt_document.totals_mismatch' USING ERRCODE = 'ERB01';
    END IF;
    IF NOT EXISTS (
        SELECT 1 FROM finance.posting_source_registry pr JOIN finance.journal j
            ON j.tenant_id = pr.tenant_id AND j.company_id = pr.company_id AND j.id = pr.journal_id
        WHERE pr.tenant_id = d.tenant_id AND pr.company_id = d.company_id AND pr.source_type = 'purchasing.goods_receipt_document'
            AND pr.source_id = d.id AND pr.source_version = 1 AND pr.posting_purpose = 'grni' AND pr.ledger_id = d.ledger_id
            AND j.id = d.journal_id AND j.state = 'posted' AND j.posting_date = d.receipt_date
            AND j.ledger_id = d.ledger_id AND j.functional_currency = d.functional_currency AND j.policy_version = d.policy_version
    ) OR EXISTS (
        SELECT 1 FROM purchasing.goods_receipt r
        WHERE r.tenant_id = d.tenant_id AND r.company_id = d.company_id AND r.receipt_document_id = d.id AND NOT EXISTS (
            SELECT 1 FROM inventory.movement_source_registry mr JOIN inventory.stock_movement sm
                ON sm.tenant_id = mr.tenant_id AND sm.company_id = mr.company_id AND sm.id = mr.movement_id AND sm.posting_date = mr.posting_date
            JOIN finance.journal_line dr ON dr.tenant_id = r.tenant_id AND dr.company_id = r.company_id AND dr.journal_id = d.journal_id
                AND dr.posting_date = d.receipt_date AND dr.line_no = r.document_line_no * 2 - 1
            JOIN finance.journal_line cr ON cr.tenant_id = dr.tenant_id AND cr.company_id = dr.company_id AND cr.journal_id = dr.journal_id
                AND cr.posting_date = dr.posting_date AND cr.line_no = r.document_line_no * 2
            WHERE mr.tenant_id = r.tenant_id AND mr.company_id = r.company_id AND mr.source_type = 'purchasing.goods_receipt'
                AND mr.source_id = r.id AND mr.source_line_no = 1 AND mr.movement_purpose = 'receipt'
                AND sm.warehouse_id = r.warehouse_id AND sm.item_id = r.item_id AND sm.quantity = r.quantity
                AND sm.direction = 'in' AND sm.movement_type = 'receipt' AND sm.posting_date = r.receipt_date
                AND sm.total_cost = r.functional_amount AND sm.currency_code = d.functional_currency
                AND dr.account_id = r.inventory_account_id AND dr.debit = r.functional_amount AND dr.credit = 0
                AND cr.account_id = r.grni_account_id AND cr.credit = r.functional_amount AND cr.debit = 0
                AND dr.transaction_currency = d.currency_code AND cr.transaction_currency = d.currency_code
                AND dr.transaction_debit = round(r.quantity * r.unit_cost, dr.transaction_scale::integer)
                AND dr.transaction_credit = 0 AND cr.transaction_credit = dr.transaction_debit AND cr.transaction_debit = 0
                AND EXISTS (SELECT 1 FROM inventory.cost_layer cl WHERE cl.tenant_id = sm.tenant_id AND cl.company_id = sm.company_id
                    AND cl.source_movement_id = sm.id AND cl.warehouse_id = sm.warehouse_id AND cl.item_id = sm.item_id
                    AND cl.posting_date = sm.posting_date AND cl.original_qty = sm.quantity AND cl.unit_cost = sm.unit_cost)
        )
    ) OR (SELECT count(*) FROM finance.journal_line jl WHERE jl.tenant_id = d.tenant_id AND jl.company_id = d.company_id
        AND jl.journal_id = d.journal_id AND jl.posting_date = d.receipt_date) <> d.line_count * 2 THEN
        RAISE EXCEPTION 'pur.receipt_document.posting_incomplete' USING ERRCODE = 'ERB01';
    END IF;
    RETURN NEW;
END;
$$;
CREATE CONSTRAINT TRIGGER pur_gr_document_complete AFTER INSERT OR UPDATE ON purchasing.goods_receipt_document
    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION purchasing.check_receipt_document_posting();

-- Existing immutable receipt trigger (V0033) protects all added columns as well.
-- Replace only its deferred posting verifier: grouped rows are verified once against their common header/journal above.
CREATE OR REPLACE FUNCTION purchasing.check_receipt_posting() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.receipt_document_id IS NOT NULL THEN RETURN NEW; END IF;
    IF NEW.status <> 'posted' THEN RETURN NEW; END IF;
    IF TG_OP = 'UPDATE' THEN
        IF OLD.status = 'posted' THEN RETURN NEW; END IF;
    END IF;
    IF NEW.posted_by IS NULL OR NOT EXISTS (
        SELECT 1 FROM inventory.movement_source_registry mr
        JOIN inventory.stock_movement sm ON sm.tenant_id = mr.tenant_id AND sm.company_id = mr.company_id
            AND sm.id = mr.movement_id AND sm.posting_date = mr.posting_date
        JOIN finance.posting_source_registry pr ON pr.tenant_id = mr.tenant_id AND pr.company_id = mr.company_id
            AND pr.source_type = mr.source_type AND pr.source_id = mr.source_id
        JOIN finance.journal j ON j.tenant_id = pr.tenant_id AND j.company_id = pr.company_id AND j.id = pr.journal_id
        WHERE mr.tenant_id = NEW.tenant_id AND mr.company_id = NEW.company_id
            AND mr.source_type = 'purchasing.goods_receipt' AND mr.source_id = NEW.id
            AND mr.source_line_no = 1 AND mr.movement_purpose = 'receipt'
            AND sm.warehouse_id = NEW.warehouse_id AND sm.item_id = NEW.item_id
            AND sm.quantity = NEW.quantity AND sm.direction = 'in' AND sm.movement_type = 'receipt'
            AND sm.posting_date = NEW.receipt_date AND sm.total_cost > 0
            AND pr.source_version = 1 AND pr.posting_purpose = 'grni'
            AND j.state = 'posted' AND j.posting_date = NEW.receipt_date AND j.functional_currency = sm.currency_code
            AND EXISTS (SELECT 1 FROM inventory.cost_layer cl
                WHERE cl.tenant_id = sm.tenant_id AND cl.company_id = sm.company_id
                    AND cl.source_movement_id = sm.id AND cl.warehouse_id = sm.warehouse_id
                    AND cl.item_id = sm.item_id AND cl.posting_date = sm.posting_date
                    AND cl.original_qty = sm.quantity AND cl.unit_cost = sm.unit_cost)
            AND sm.total_cost = (SELECT sum(jl.debit) FROM finance.journal_line jl
                WHERE jl.tenant_id = j.tenant_id AND jl.company_id = j.company_id
                    AND jl.journal_id = j.id AND jl.posting_date = j.posting_date)
    ) THEN
        RAISE EXCEPTION 'pur.receipt.posting_incomplete' USING ERRCODE = 'ERB01';
    END IF;
    RETURN NEW;
END;
$$;
