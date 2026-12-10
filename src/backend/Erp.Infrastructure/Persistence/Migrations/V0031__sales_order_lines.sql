-- capability: SAL-02, SAL-05, SAL-06
-- adr: ADR-003, ADR-004, ADR-013
-- SAL-02 / UX-01, BP-03: scoped line identity and immutable fulfillment lineage.
-- Expand/backfill; rollback requires restoring the pre-migration snapshot, never dropping live lines.
ALTER TABLE sales.sales_order ADD COLUMN last_amended_by uuid REFERENCES identity.user_account (id);
CREATE TABLE sales.sales_order_line (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    sales_order_id uuid NOT NULL,
    id uuid NOT NULL,
    line_no bigint NOT NULL,
    item_id uuid NOT NULL,
    uom_id uuid NOT NULL,
    base_uom_id uuid NOT NULL,
    conversion_factor numeric(28,8) NOT NULL,
    quantity numeric(28,8) NOT NULL,
    base_quantity numeric(28,8) NOT NULL,
    delivered_qty numeric(28,8) NOT NULL DEFAULT 0,
    billed_qty numeric(28,8) NOT NULL DEFAULT 0,
    unit_price numeric(28,8) NOT NULL,
    discount_pct numeric(10,6) NOT NULL,
    max_discount_pct numeric(10,6) NOT NULL,
    tax_rate numeric(10,6) NOT NULL,
    net_amount numeric(28,8) NOT NULL,
    tax_amount numeric(28,8) NOT NULL,
    total_amount numeric(28,8) NOT NULL,
    delivery_date date NOT NULL,
    price_list_id uuid,
    price_list_version bigint,
    minor_unit bigint NOT NULL,
    quantity_scale bigint NOT NULL DEFAULT 8 CHECK (quantity_scale BETWEEN 0 AND 8),
    base_quantity_scale bigint NOT NULL DEFAULT 8 CHECK (base_quantity_scale BETWEEN 0 AND 8),
    CONSTRAINT sal_line_pk PRIMARY KEY (tenant_id, company_id, sales_order_id, id),
    CONSTRAINT sal_line_no_uq UNIQUE (tenant_id, company_id, sales_order_id, line_no) DEFERRABLE INITIALLY DEFERRED,
    CONSTRAINT sal_line_item_uq UNIQUE (tenant_id, company_id, sales_order_id, id, item_id),
    CONSTRAINT sal_line_order_fk FOREIGN KEY (tenant_id, company_id, sales_order_id) REFERENCES sales.sales_order (tenant_id, company_id, id),
    CONSTRAINT sal_line_item_fk FOREIGN KEY (tenant_id, item_id) REFERENCES master.item (tenant_id, id),
    CONSTRAINT sal_line_uom_fk FOREIGN KEY (tenant_id, uom_id) REFERENCES master.uom (tenant_id, id),
    CONSTRAINT sal_line_base_uom_fk FOREIGN KEY (tenant_id, base_uom_id) REFERENCES master.uom (tenant_id, id),
    CONSTRAINT sal_line_price_fk FOREIGN KEY (tenant_id, company_id, price_list_id) REFERENCES sales.price_list (tenant_id, company_id, id),
    CONSTRAINT sal_line_qty_ck CHECK (line_no BETWEEN 1 AND 100 AND quantity > 0 AND conversion_factor > 0 AND base_quantity > 0 AND base_quantity = quantity * conversion_factor AND delivered_qty BETWEEN 0 AND quantity AND billed_qty BETWEEN 0 AND quantity),
    CONSTRAINT sal_line_money_ck CHECK (unit_price >= 0 AND discount_pct BETWEEN 0 AND 1 AND max_discount_pct BETWEEN discount_pct AND 1 AND tax_rate BETWEEN 0 AND 1 AND net_amount >= 0 AND tax_amount >= 0 AND total_amount = net_amount + tax_amount AND minor_unit BETWEEN 0 AND 8),
    CONSTRAINT sal_line_policy_ck CHECK ((price_list_id IS NULL AND price_list_version IS NULL) OR (price_list_id IS NOT NULL AND price_list_version > 0))
);
-- Old orders contain one base-UOM line. Do not invent a historical price-list approval.
-- The legacy service rounded every currency at scale 0; retain that historical scale.
-- Newly created lines use platform.currency.minor_unit. This backfill does not restate old amounts.
INSERT INTO sales.sales_order_line
    (tenant_id, company_id, sales_order_id, id, line_no, item_id, uom_id, base_uom_id, conversion_factor,
     quantity, base_quantity, delivered_qty, billed_qty, unit_price, discount_pct, max_discount_pct, tax_rate,
     net_amount, tax_amount, total_amount, delivery_date, minor_unit, quantity_scale, base_quantity_scale)
SELECT o.tenant_id, o.company_id, o.id, o.id, 1, o.item_id, i.base_uom_id, i.base_uom_id, 1,
       o.quantity, o.quantity, o.delivered_qty, o.billed_qty, o.unit_price, o.discount_pct, o.discount_pct, o.tax_rate,
       round(round(o.quantity * o.unit_price, 0) * (1 - o.discount_pct), 0),
       o.total_amount - round(round(o.quantity * o.unit_price, 0) * (1 - o.discount_pct), 0),
       o.total_amount, o.order_date, 0, u.decimal_precision, u.decimal_precision
FROM sales.sales_order o
JOIN master.item i ON i.tenant_id = o.tenant_id AND i.id = o.item_id
JOIN platform.currency c ON c.code = o.currency_code
JOIN master.uom u ON u.tenant_id = i.tenant_id AND u.id = i.base_uom_id;

ALTER TABLE sales.sales_delivery ADD COLUMN sales_order_line_id uuid;
UPDATE sales.sales_delivery SET sales_order_line_id = sales_order_id;
ALTER TABLE sales.sales_delivery ALTER COLUMN sales_order_line_id SET NOT NULL;
ALTER TABLE sales.sales_delivery ADD CONSTRAINT sal_delivery_line_fk
    FOREIGN KEY (tenant_id, company_id, sales_order_id, sales_order_line_id, item_id)
    REFERENCES sales.sales_order_line (tenant_id, company_id, sales_order_id, id, item_id);
ALTER TABLE sales.sales_delivery ADD CONSTRAINT sal_delivery_source_uq
    UNIQUE (tenant_id, company_id, sales_order_id, sales_order_line_id, id);
ALTER TABLE sales.invoice_request ADD COLUMN sales_order_line_id uuid;
UPDATE sales.invoice_request SET sales_order_line_id = sales_order_id;
ALTER TABLE sales.invoice_request ALTER COLUMN sales_order_line_id SET NOT NULL;
ALTER TABLE sales.invoice_request ADD CONSTRAINT sal_invoice_line_fk
    FOREIGN KEY (tenant_id, company_id, sales_order_id, sales_order_line_id)
    REFERENCES sales.sales_order_line (tenant_id, company_id, sales_order_id, id);
ALTER TABLE sales.invoice_request ADD CONSTRAINT sal_invoice_delivery_line_fk
    FOREIGN KEY (tenant_id, company_id, sales_order_id, sales_order_line_id, delivery_id)
    REFERENCES sales.sales_delivery (tenant_id, company_id, sales_order_id, sales_order_line_id, id);
CREATE INDEX sal_invoice_delivery_ix ON sales.invoice_request (tenant_id, company_id, delivery_id);
ALTER TABLE sales.sales_order_line ENABLE ROW LEVEL SECURITY;
ALTER TABLE sales.sales_order_line FORCE ROW LEVEL SECURITY;
CREATE POLICY sal_line_company_iso ON sales.sales_order_line
    USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
GRANT SELECT, INSERT, UPDATE, DELETE ON sales.sales_order_line TO erp_app;
GRANT SELECT ON sales.sales_order_line TO erp_report;

-- Preserve fulfilled-line meaning even if an application path regresses.
CREATE FUNCTION sales.guard_fulfilled_order_line() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.delivered_qty > 0 OR OLD.billed_qty > 0 THEN
        IF TG_OP = 'DELETE' THEN
            RAISE EXCEPTION 'fulfilled order line cannot be deleted' USING ERRCODE = '23514';
        END IF;
        IF ROW(NEW.item_id, NEW.uom_id, NEW.base_uom_id, NEW.conversion_factor, NEW.unit_price, NEW.discount_pct, NEW.tax_rate, NEW.minor_unit, NEW.quantity_scale, NEW.base_quantity_scale)
            IS DISTINCT FROM ROW(OLD.item_id, OLD.uom_id, OLD.base_uom_id, OLD.conversion_factor, OLD.unit_price, OLD.discount_pct, OLD.tax_rate, OLD.minor_unit, OLD.quantity_scale, OLD.base_quantity_scale) THEN
            RAISE EXCEPTION 'fulfilled order line identity and price snapshot are immutable' USING ERRCODE = '23514';
        END IF;
    END IF;
    IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
    RETURN NEW;
END;
$$;
CREATE TRIGGER sal_line_fulfillment_guard BEFORE UPDATE OR DELETE ON sales.sales_order_line
    FOR EACH ROW EXECUTE FUNCTION sales.guard_fulfilled_order_line();
ALTER TABLE sales.sales_order ADD CONSTRAINT sal_so_amender_sod_ck CHECK (approved_by IS NULL OR last_amended_by IS NULL OR approved_by <> last_amended_by);
