-- capability: INV-02, INV-03, SAL-02, SAL-05, PUR-04, MFG-01, MFG-04, MFG-06, CST-04, QMS-01, QMS-02, QMS-03
-- VErp Business Practices Upgrade (BP-01, BP-03, BP-10, BP-11):
-- 1) Material Reservation, Priority Queue & Product Substitutes (inventory.material_reservation, inventory.product_substitute)
-- 2) Production Order Material Consumption Snapshot & Net Cost excluding WIP transfers (mfg.production_material_snapshot)
-- 3) QC Inspection Batch (SampleDetail / QuantitySummary) with distinct-unit bottleneck aggregation (qms.inspection_batch)
-- 4) Sales Order Priority & Per-Line Fulfillment Progress (sales.order_priority_progress)

CREATE TABLE inventory.material_reservation (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    reservation_no text NOT NULL CHECK (length(reservation_no) BETWEEN 1 AND 64),
    source_kind text NOT NULL CHECK (source_kind IN ('sales_order', 'production_order')),
    source_ref_no text NOT NULL CHECK (length(source_ref_no) BETWEEN 1 AND 64),
    warehouse_code text NOT NULL CHECK (length(warehouse_code) BETWEEN 1 AND 64),
    item_code text NOT NULL CHECK (length(item_code) BETWEEN 1 AND 64),
    priority_level int NOT NULL DEFAULT 1 CHECK (priority_level IN (1, 2, 3)),
    requested_qty numeric(28,8) NOT NULL CHECK (requested_qty > 0),
    reserved_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (reserved_qty >= 0 AND reserved_qty <= requested_qty),
    consumed_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (consumed_qty >= 0 AND consumed_qty <= reserved_qty),
    shortage_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (shortage_qty >= 0),
    delivery_due_date date NULL,
    expires_at timestamptz NULL,
    status text NOT NULL CHECK (status IN ('active', 'partial', 'fulfilled', 'released', 'expired')),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, reservation_no),
    CHECK (shortage_qty = requested_qty - reserved_qty),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE inventory.product_substitute (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    primary_item_code text NOT NULL CHECK (length(primary_item_code) BETWEEN 1 AND 64),
    substitute_item_code text NOT NULL CHECK (length(substitute_item_code) BETWEEN 1 AND 64),
    conversion_rate numeric(28,8) NOT NULL CHECK (conversion_rate > 0),
    priority_order int NOT NULL DEFAULT 1 CHECK (priority_order >= 1),
    is_active boolean NOT NULL DEFAULT true,
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, primary_item_code, substitute_item_code),
    CHECK (primary_item_code <> substitute_item_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE mfg.production_material_snapshot (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    production_order_no text NOT NULL CHECK (length(production_order_no) BETWEEN 1 AND 64),
    item_code text NOT NULL CHECK (length(item_code) BETWEEN 1 AND 64),
    generation_no int NOT NULL CHECK (generation_no >= 1),
    planned_qty numeric(28,8) NOT NULL CHECK (planned_qty >= 0),
    issued_qty numeric(28,8) NOT NULL CHECK (issued_qty >= 0),
    returned_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (returned_qty >= 0),
    wip_transfer_excluded_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (wip_transfer_excluded_qty >= 0),
    net_consumed_qty numeric(28,8) NOT NULL,
    actual_material_cost numeric(28,8) NOT NULL DEFAULT 0 CHECK (actual_material_cost >= 0),
    unit_cost numeric(28,8) NOT NULL DEFAULT 0 CHECK (unit_cost >= 0),
    is_stale boolean NOT NULL DEFAULT false,
    completion_mark timestamptz NOT NULL DEFAULT now(),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, production_order_no, item_code, generation_no),
    CHECK (net_consumed_qty = issued_qty - returned_qty),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE qms.inspection_batch (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    batch_no text NOT NULL CHECK (length(batch_no) BETWEEN 1 AND 64),
    flow_type text NOT NULL CHECK (flow_type IN ('purchase_order', 'production_process', 'finished_goods', 'outbound_return')),
    entry_mode text NOT NULL CHECK (entry_mode IN ('sample_detail', 'quantity_summary')),
    item_code text NOT NULL CHECK (length(item_code) BETWEEN 1 AND 64),
    lot_no text NOT NULL CHECK (length(lot_no) BETWEEN 1 AND 64),
    aql_level text NOT NULL DEFAULT 'G2' CHECK (length(aql_level) BETWEEN 1 AND 16),
    inspected_qty numeric(28,8) NOT NULL CHECK (inspected_qty > 0),
    passed_qty numeric(28,8) NOT NULL CHECK (passed_qty >= 0),
    batch_nonconforming_qty numeric(28,8) NOT NULL CHECK (batch_nonconforming_qty >= 0),
    criteria_summary_json jsonb NOT NULL DEFAULT '[]'::jsonb,
    disposition text NOT NULL CHECK (disposition IN ('pending', 'quarantine', 'released', 'rework', 'scrap')),
    inspected_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, batch_no),
    CHECK (passed_qty + batch_nonconforming_qty <= inspected_qty),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE sales.order_priority_progress (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    order_no text NOT NULL CHECK (length(order_no) BETWEEN 1 AND 64),
    line_no int NOT NULL CHECK (line_no >= 1),
    item_code text NOT NULL CHECK (length(item_code) BETWEEN 1 AND 64),
    priority_level int NOT NULL DEFAULT 1 CHECK (priority_level IN (1, 2, 3)),
    ordered_qty numeric(28,8) NOT NULL CHECK (ordered_qty > 0),
    reserved_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (reserved_qty >= 0 AND reserved_qty <= ordered_qty),
    delivered_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (delivered_qty >= 0 AND delivered_qty <= ordered_qty),
    invoiced_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (invoiced_qty >= 0 AND invoiced_qty <= delivered_qty),
    fulfillment_status text NOT NULL CHECK (fulfillment_status IN ('none', 'partial', 'full')),
    delivery_due_date date NULL,
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, order_no, line_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- Explicit ENABLE + FORCE RLS & Policies
ALTER TABLE inventory.material_reservation ENABLE ROW LEVEL SECURITY;
ALTER TABLE inventory.material_reservation FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON inventory.material_reservation FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE inventory.product_substitute ENABLE ROW LEVEL SECURITY;
ALTER TABLE inventory.product_substitute FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON inventory.product_substitute FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE mfg.production_material_snapshot ENABLE ROW LEVEL SECURITY;
ALTER TABLE mfg.production_material_snapshot FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON mfg.production_material_snapshot FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE qms.inspection_batch ENABLE ROW LEVEL SECURITY;
ALTER TABLE qms.inspection_batch FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON qms.inspection_batch FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE sales.order_priority_progress ENABLE ROW LEVEL SECURITY;
ALTER TABLE sales.order_priority_progress FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON sales.order_priority_progress FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

GRANT SELECT, INSERT, UPDATE ON inventory.material_reservation, inventory.product_substitute, mfg.production_material_snapshot, qms.inspection_batch, sales.order_priority_progress TO erp_app;
GRANT SELECT ON inventory.material_reservation, inventory.product_substitute, mfg.production_material_snapshot, qms.inspection_batch, sales.order_priority_progress TO erp_report;
