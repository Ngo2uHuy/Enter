-- capability: PUR-04, INV-02, FIN-04
-- adr: ADR-003, ADR-004, ADR-007, ADR-013
-- PM-021 / ARCH-TXN-01: newly posted receipts cannot commit without stock and a posted GRNI journal.
-- No fabricated backfill: existing legacy orphan receipts require a separately approved reconciliation.
CREATE FUNCTION purchasing.guard_posted_receipt() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.status IN ('posted', 'reversed') THEN
        IF TG_OP = 'DELETE' THEN
            RAISE EXCEPTION 'pur.receipt.posted_immutable' USING ERRCODE = 'ERB01';
        END IF;
        IF ROW(NEW.tenant_id, NEW.company_id, NEW.id, NEW.receipt_no, NEW.po_id, NEW.warehouse_id,
               NEW.item_id, NEW.quantity, NEW.unit_cost, NEW.receipt_date, NEW.created_by, NEW.posted_by)
            IS DISTINCT FROM ROW(OLD.tenant_id, OLD.company_id, OLD.id, OLD.receipt_no, OLD.po_id, OLD.warehouse_id,
               OLD.item_id, OLD.quantity, OLD.unit_cost, OLD.receipt_date, OLD.created_by, OLD.posted_by)
            OR NEW.status NOT IN ('posted', 'reversed') OR (OLD.status = 'reversed' AND NEW.status <> 'reversed') THEN
            RAISE EXCEPTION 'pur.receipt.posted_immutable' USING ERRCODE = 'ERB01';
        END IF;
    END IF;
    IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
    RETURN NEW;
END;
$$;
CREATE TRIGGER pur_receipt_immutable BEFORE UPDATE OR DELETE ON purchasing.goods_receipt
    FOR EACH ROW EXECUTE FUNCTION purchasing.guard_posted_receipt();

CREATE FUNCTION purchasing.check_receipt_posting() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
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
CREATE CONSTRAINT TRIGGER pur_receipt_posting_complete AFTER INSERT OR UPDATE ON purchasing.goods_receipt
    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION purchasing.check_receipt_posting();
