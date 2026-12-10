-- capability: PUR-03, PUR-04, PUR-05, MDM-03
-- adr: ADR-003, ADR-004, ADR-007, ADR-013
-- No inferred backfill: legacy PO/receipt/match records retain their original scalar interpretation.
CREATE TABLE purchasing.purchase_order_line (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    po_id uuid NOT NULL,
    id uuid NOT NULL,
    line_no integer NOT NULL,
    item_id uuid NOT NULL,
    item_code text NOT NULL,
    item_name text NOT NULL,
    base_uom_id uuid NOT NULL,
    base_uom_code text NOT NULL,
    quantity_scale integer NOT NULL,
    quantity numeric(28,8) NOT NULL,
    received_qty numeric(28,8) NOT NULL DEFAULT 0,
    unit_price numeric(28,8) NOT NULL,
    total_amount numeric(28,8) NOT NULL,
    delivery_date date NOT NULL,
    minor_unit integer NOT NULL,
    CONSTRAINT pur_po_line_pk PRIMARY KEY (tenant_id, company_id, po_id, id),
    CONSTRAINT pur_po_line_no_uq UNIQUE (tenant_id, company_id, po_id, line_no) DEFERRABLE INITIALLY DEFERRED,
    CONSTRAINT pur_po_line_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
    CONSTRAINT pur_po_line_order_fk FOREIGN KEY (tenant_id, company_id, po_id) REFERENCES purchasing.purchase_order (tenant_id, company_id, id),
    CONSTRAINT pur_po_line_item_fk FOREIGN KEY (tenant_id, item_id) REFERENCES master.item (tenant_id, id),
    CONSTRAINT pur_po_line_uom_fk FOREIGN KEY (tenant_id, base_uom_id) REFERENCES master.uom (tenant_id, id),
    CONSTRAINT pur_po_line_qty_ck CHECK (line_no BETWEEN 1 AND 100 AND quantity > 0 AND received_qty >= 0
        AND unit_price >= 0 AND total_amount >= 0 AND quantity_scale BETWEEN 0 AND 8
        AND quantity = round(quantity, quantity_scale) AND received_qty = round(received_qty, quantity_scale)
        AND minor_unit BETWEEN 0 AND 8 AND total_amount = round(quantity * unit_price, minor_unit))
);
CREATE INDEX pur_po_line_item_ix ON purchasing.purchase_order_line (tenant_id, company_id, item_id, po_id);
ALTER TABLE purchasing.purchase_order_line ENABLE ROW LEVEL SECURITY;
ALTER TABLE purchasing.purchase_order_line FORCE ROW LEVEL SECURITY;
CREATE POLICY pur_po_line_company_iso ON purchasing.purchase_order_line
    USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
GRANT SELECT, INSERT, UPDATE, DELETE ON purchasing.purchase_order_line TO erp_app;
GRANT SELECT ON purchasing.purchase_order_line TO erp_report;

ALTER TABLE purchasing.goods_receipt ADD COLUMN po_line_id uuid,
    ADD CONSTRAINT pur_gr_po_line_fk FOREIGN KEY (tenant_id, company_id, po_id, po_line_id)
        REFERENCES purchasing.purchase_order_line (tenant_id, company_id, po_id, id);
ALTER TABLE purchasing.invoice_match ADD COLUMN po_line_id uuid,
    ADD CONSTRAINT pur_match_po_line_fk FOREIGN KEY (tenant_id, company_id, po_id, po_line_id)
        REFERENCES purchasing.purchase_order_line (tenant_id, company_id, po_id, id),
    ADD CONSTRAINT pur_match_invoice_fk FOREIGN KEY (tenant_id, company_id, supplier_invoice_id)
        REFERENCES payables.supplier_invoice (tenant_id, company_id, id);
CREATE INDEX pur_gr_line_ix ON purchasing.goods_receipt (tenant_id, company_id, po_id, po_line_id);
CREATE INDEX pur_match_line_ix ON purchasing.invoice_match (tenant_id, company_id, po_id, po_line_id);
CREATE INDEX pur_match_invoice_ix ON purchasing.invoice_match (tenant_id, company_id, supplier_invoice_id);

CREATE FUNCTION purchasing.guard_po_line() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE
    p purchasing.purchase_order%ROWTYPE;
BEGIN
    IF TG_OP = 'DELETE' THEN
        SELECT * INTO p FROM purchasing.purchase_order
            WHERE tenant_id = OLD.tenant_id AND company_id = OLD.company_id AND id = OLD.po_id FOR UPDATE;
        IF NOT FOUND OR p.status NOT IN ('draft', 'submitted') OR OLD.received_qty <> 0 THEN
            RAISE EXCEPTION 'pur.order.line_immutable' USING ERRCODE = 'ERB01';
        END IF;
        RETURN OLD;
    END IF;
    IF TG_OP = 'UPDATE' THEN
        IF ROW(NEW.tenant_id, NEW.company_id, NEW.po_id, NEW.id) IS DISTINCT FROM ROW(OLD.tenant_id, OLD.company_id, OLD.po_id, OLD.id)
            OR NEW.received_qty < OLD.received_qty THEN
            RAISE EXCEPTION 'pur.order.line_immutable' USING ERRCODE = 'ERB01';
        END IF;
    END IF;
    SELECT * INTO p FROM purchasing.purchase_order
        WHERE tenant_id = NEW.tenant_id AND company_id = NEW.company_id AND id = NEW.po_id FOR UPDATE;
    IF NOT FOUND OR NEW.delivery_date < p.order_date
        OR NEW.received_qty > round(NEW.quantity * (1 + p.tolerance_pct), 8) THEN
        RAISE EXCEPTION 'pur.order.line_invalid' USING ERRCODE = 'ERB01';
    END IF;
    IF TG_OP = 'INSERT' THEN
        IF p.status NOT IN ('draft', 'submitted') THEN
            RAISE EXCEPTION 'pur.order.line_immutable' USING ERRCODE = 'ERB01';
        END IF;
    ELSIF (p.status NOT IN ('draft', 'submitted') AND (to_jsonb(NEW) - 'received_qty') IS DISTINCT FROM (to_jsonb(OLD) - 'received_qty'))
        OR ((OLD.received_qty > 0
            OR EXISTS (SELECT 1 FROM purchasing.goods_receipt r WHERE r.tenant_id = OLD.tenant_id AND r.company_id = OLD.company_id AND r.po_id = OLD.po_id AND r.po_line_id = OLD.id)
            OR EXISTS (SELECT 1 FROM purchasing.invoice_match m WHERE m.tenant_id = OLD.tenant_id AND m.company_id = OLD.company_id AND m.po_id = OLD.po_id AND m.po_line_id = OLD.id))
            AND ROW(NEW.item_id, NEW.base_uom_id, NEW.base_uom_code, NEW.quantity_scale, NEW.unit_price, NEW.minor_unit)
                IS DISTINCT FROM ROW(OLD.item_id, OLD.base_uom_id, OLD.base_uom_code, OLD.quantity_scale, OLD.unit_price, OLD.minor_unit)) THEN
        RAISE EXCEPTION 'pur.order.line_immutable' USING ERRCODE = 'ERB01';
    END IF;
    RETURN NEW;
END;
$$;
CREATE TRIGGER pur_po_line_guard BEFORE INSERT OR UPDATE OR DELETE ON purchasing.purchase_order_line
    FOR EACH ROW EXECUTE FUNCTION purchasing.guard_po_line();

CREATE FUNCTION purchasing.guard_receipt_source_line() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.po_line_id IS NULL THEN
        IF EXISTS (SELECT 1 FROM purchasing.purchase_order_line l
            WHERE l.tenant_id = NEW.tenant_id AND l.company_id = NEW.company_id AND l.po_id = NEW.po_id) THEN
            RAISE EXCEPTION 'pur.receipt.source_line_required' USING ERRCODE = 'ERB01';
        END IF;
    ELSIF NOT EXISTS (SELECT 1 FROM purchasing.purchase_order_line l
        WHERE l.tenant_id = NEW.tenant_id AND l.company_id = NEW.company_id AND l.po_id = NEW.po_id AND l.id = NEW.po_line_id
            AND l.item_id = NEW.item_id AND l.base_uom_id = NEW.base_uom_id AND l.quantity_scale = NEW.base_quantity_scale
            AND l.unit_price = NEW.unit_cost) THEN
        RAISE EXCEPTION 'pur.receipt.source_line_invalid' USING ERRCODE = 'ERB01';
    END IF;
    RETURN NEW;
END;
$$;
CREATE TRIGGER pur_receipt_source_line BEFORE INSERT ON purchasing.goods_receipt
    FOR EACH ROW EXECUTE FUNCTION purchasing.guard_receipt_source_line();

CREATE FUNCTION purchasing.guard_match_source_line() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM payables.supplier_invoice i
        JOIN purchasing.purchase_order p ON p.tenant_id = i.tenant_id AND p.company_id = i.company_id AND p.id = NEW.po_id
        WHERE i.tenant_id = NEW.tenant_id AND i.company_id = NEW.company_id AND i.id = NEW.supplier_invoice_id
            AND i.party_id = p.supplier_party_id AND i.currency_code = p.currency_code
            AND i.subtotal_amount = NEW.invoice_amount AND i.state IN ('draft', 'submitted', 'approved')) THEN
        RAISE EXCEPTION 'pur.match.invoice_source_invalid' USING ERRCODE = 'ERB01';
    END IF;
    IF NEW.po_line_id IS NULL AND EXISTS (SELECT 1 FROM purchasing.purchase_order_line l
        WHERE l.tenant_id = NEW.tenant_id AND l.company_id = NEW.company_id AND l.po_id = NEW.po_id) THEN
        RAISE EXCEPTION 'pur.match.source_line_required' USING ERRCODE = 'ERB01';
    END IF;
    IF (NEW.match_mode = 'two_way' AND NEW.receipt_id IS NOT NULL)
        OR (NEW.match_mode = 'three_way' AND NOT EXISTS (SELECT 1 FROM purchasing.goods_receipt r
            WHERE r.tenant_id = NEW.tenant_id AND r.company_id = NEW.company_id AND r.id = NEW.receipt_id
                AND r.po_id = NEW.po_id AND r.po_line_id IS NOT DISTINCT FROM NEW.po_line_id AND r.status = 'posted')) THEN
        RAISE EXCEPTION 'pur.match.receipt_source_invalid' USING ERRCODE = 'ERB01';
    END IF;
    RETURN NEW;
END;
$$;
CREATE TRIGGER pur_match_source_line BEFORE INSERT ON purchasing.invoice_match
    FOR EACH ROW EXECUTE FUNCTION purchasing.guard_match_source_line();
