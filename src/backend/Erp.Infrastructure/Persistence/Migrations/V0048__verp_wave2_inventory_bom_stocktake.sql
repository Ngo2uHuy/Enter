-- capability: INV-02, INV-05, INV-06, WMS-01, WMS-02
-- Wave 2 (VErp Inventory, BOM & StockTake): Product BOM & Lines, Stock Requirements, Warehouse Zone/Bin Layout, StockTake Period & Lines.

CREATE TABLE inventory.product_bom (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    bom_code text NOT NULL CHECK (length(bom_code) BETWEEN 1 AND 64),
    parent_item_code text NOT NULL CHECK (length(parent_item_code) BETWEEN 1 AND 64),
    version_no int NOT NULL DEFAULT 1 CHECK (version_no >= 1),
    base_output_qty numeric(28,8) NOT NULL DEFAULT 1 CHECK (base_output_qty > 0),
    is_active boolean NOT NULL DEFAULT true,
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, bom_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE inventory.product_bom_line (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    bom_id uuid NOT NULL,
    component_item_code text NOT NULL CHECK (length(component_item_code) BETWEEN 1 AND 64),
    qty_per_base numeric(28,8) NOT NULL CHECK (qty_per_base > 0),
    scrap_rate_pct numeric(28,8) NOT NULL DEFAULT 0 CHECK (scrap_rate_pct >= 0 AND scrap_rate_pct <= 100),
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    FOREIGN KEY (tenant_id, company_id, bom_id) REFERENCES inventory.product_bom (tenant_id, company_id, id)
);

CREATE TABLE inventory.stock_requirement (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    req_no text NOT NULL CHECK (length(req_no) BETWEEN 1 AND 64),
    req_kind text NOT NULL CHECK (req_kind IN ('inbound', 'outbound')),
    warehouse_code text NOT NULL CHECK (length(warehouse_code) BETWEEN 1 AND 64),
    item_code text NOT NULL CHECK (length(item_code) BETWEEN 1 AND 64),
    requested_qty numeric(28,8) NOT NULL CHECK (requested_qty > 0),
    fulfilled_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (fulfilled_qty >= 0 AND fulfilled_qty <= requested_qty),
    status text NOT NULL CHECK (status IN ('draft', 'approved', 'fulfilled', 'rejected')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, req_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE inventory.warehouse_zone_bin (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    warehouse_code text NOT NULL CHECK (length(warehouse_code) BETWEEN 1 AND 64),
    zone_code text NOT NULL CHECK (length(zone_code) BETWEEN 1 AND 32),
    aisle_code text NOT NULL CHECK (length(aisle_code) BETWEEN 1 AND 32),
    rack_code text NOT NULL CHECK (length(rack_code) BETWEEN 1 AND 32),
    bin_code text NOT NULL CHECK (length(bin_code) BETWEEN 1 AND 32),
    max_capacity_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (max_capacity_qty >= 0),
    is_active boolean NOT NULL DEFAULT true,
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, warehouse_code, zone_code, aisle_code, rack_code, bin_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE inventory.stock_take_period (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    take_no text NOT NULL CHECK (length(take_no) BETWEEN 1 AND 64),
    period_ym text NOT NULL CHECK (period_ym ~ '^[0-9]{4}-[0-9]{2}$'),
    warehouse_code text NOT NULL CHECK (length(warehouse_code) BETWEEN 1 AND 64),
    zone_code text NOT NULL CHECK (length(zone_code) BETWEEN 1 AND 32),
    item_code text NOT NULL CHECK (length(item_code) BETWEEN 1 AND 64),
    book_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (book_qty >= 0),
    counted_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (counted_qty >= 0),
    variance_qty numeric(28,8) NOT NULL DEFAULT 0,
    status text NOT NULL CHECK (status IN ('counting', 'submitted', 'accounting_confirmed')),
    created_by uuid NOT NULL,
    accounting_confirmed_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, take_no),
    CHECK (variance_qty = counted_qty - book_qty),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- Explicit ENABLE + FORCE ROW LEVEL SECURITY & Policies
ALTER TABLE inventory.product_bom ENABLE ROW LEVEL SECURITY;
ALTER TABLE inventory.product_bom FORCE ROW LEVEL SECURITY;
CREATE POLICY inv_product_bom_iso ON inventory.product_bom
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE inventory.product_bom_line ENABLE ROW LEVEL SECURITY;
ALTER TABLE inventory.product_bom_line FORCE ROW LEVEL SECURITY;
CREATE POLICY inv_product_bom_line_iso ON inventory.product_bom_line
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE inventory.stock_requirement ENABLE ROW LEVEL SECURITY;
ALTER TABLE inventory.stock_requirement FORCE ROW LEVEL SECURITY;
CREATE POLICY inv_stock_requirement_iso ON inventory.stock_requirement
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE inventory.warehouse_zone_bin ENABLE ROW LEVEL SECURITY;
ALTER TABLE inventory.warehouse_zone_bin FORCE ROW LEVEL SECURITY;
CREATE POLICY inv_warehouse_zone_bin_iso ON inventory.warehouse_zone_bin
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE inventory.stock_take_period ENABLE ROW LEVEL SECURITY;
ALTER TABLE inventory.stock_take_period FORCE ROW LEVEL SECURITY;
CREATE POLICY inv_stock_take_period_iso ON inventory.stock_take_period
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

GRANT SELECT, INSERT, UPDATE ON
    inventory.product_bom,
    inventory.product_bom_line,
    inventory.stock_requirement,
    inventory.warehouse_zone_bin,
    inventory.stock_take_period
TO erp_app;
