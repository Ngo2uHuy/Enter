-- capability: PUR-04, MDM-03, INV-02
-- adr: ADR-003, ADR-004, ADR-007
-- Additive; legacy posted receipts keep null snapshots. Never infer their historical UOM from current masters.
ALTER TABLE purchasing.goods_receipt
    ADD COLUMN uom_id uuid,
    ADD COLUMN base_uom_id uuid,
    ADD COLUMN received_quantity numeric(28,8),
    ADD COLUMN conversion_factor numeric(28,8),
    ADD COLUMN quantity_scale integer,
    ADD COLUMN base_quantity_scale integer,
    ADD COLUMN uom_policy_version text,
    ADD CONSTRAINT pur_gr_uom_fk FOREIGN KEY (tenant_id, uom_id) REFERENCES master.uom (tenant_id, id),
    ADD CONSTRAINT pur_gr_base_uom_fk FOREIGN KEY (tenant_id, base_uom_id) REFERENCES master.uom (tenant_id, id),
    ADD CONSTRAINT pur_gr_uom_snapshot_ck CHECK (
        (uom_id IS NULL AND base_uom_id IS NULL AND received_quantity IS NULL AND conversion_factor IS NULL
            AND quantity_scale IS NULL AND base_quantity_scale IS NULL AND uom_policy_version IS NULL)
        OR (uom_id IS NOT NULL AND base_uom_id IS NOT NULL AND received_quantity IS NOT NULL AND conversion_factor IS NOT NULL
            AND quantity_scale IS NOT NULL AND base_quantity_scale IS NOT NULL AND uom_policy_version IS NOT NULL
            AND length(uom_policy_version) BETWEEN 1 AND 200
            AND received_quantity > 0 AND conversion_factor > 0
            AND quantity_scale BETWEEN 0 AND 8 AND base_quantity_scale BETWEEN 0 AND 8
            AND received_quantity = round(received_quantity, quantity_scale)
            AND quantity = round(quantity, base_quantity_scale)
            AND quantity = received_quantity * conversion_factor));

CREATE OR REPLACE FUNCTION purchasing.guard_posted_receipt() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF TG_OP = 'INSERT' THEN
        IF NEW.uom_id IS NULL THEN
            RAISE EXCEPTION 'pur.receipt.uom_snapshot_required' USING ERRCODE = 'ERB01';
        END IF;
        RETURN NEW;
    END IF;
    IF OLD.status IN ('posted', 'reversed') THEN
        IF TG_OP = 'DELETE' THEN
            RAISE EXCEPTION 'pur.receipt.posted_immutable' USING ERRCODE = 'ERB01';
        END IF;
        IF (to_jsonb(NEW) - ARRAY['returned_qty', 'status', 'row_version'])
            IS DISTINCT FROM (to_jsonb(OLD) - ARRAY['returned_qty', 'status', 'row_version'])
            OR NEW.status NOT IN ('posted', 'reversed') OR (OLD.status = 'reversed' AND NEW.status <> 'reversed') THEN
            RAISE EXCEPTION 'pur.receipt.posted_immutable' USING ERRCODE = 'ERB01';
        END IF;
    END IF;
    IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
    RETURN NEW;
END;
$$;
CREATE TRIGGER pur_receipt_uom_required BEFORE INSERT ON purchasing.goods_receipt
    FOR EACH ROW EXECUTE FUNCTION purchasing.guard_posted_receipt();
