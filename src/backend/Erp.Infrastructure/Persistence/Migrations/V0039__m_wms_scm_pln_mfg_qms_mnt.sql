-- capability: WMS-01, WMS-02, WMS-03, WMS-04, WMS-05, WMS-06, SCM-01, SCM-02, SCM-03, SCM-04, PLN-01, PLN-02, PLN-03, PLN-04, PLN-05, MFG-01, MFG-02, MFG-03, MFG-04, MFG-05, MFG-06, MFG-07, QMS-01, QMS-02, QMS-03, QMS-04, MNT-01, MNT-02, MNT-03, MNT-04, MNT-05
-- Release M Batch 2: WMS, SCM, Planning (MRP), Manufacturing, QMS & Maintenance.

CREATE SCHEMA IF NOT EXISTS wms AUTHORIZATION erp_owner;
CREATE SCHEMA IF NOT EXISTS scm AUTHORIZATION erp_owner;
CREATE SCHEMA IF NOT EXISTS planning AUTHORIZATION erp_owner;
CREATE SCHEMA IF NOT EXISTS mfg AUTHORIZATION erp_owner;
CREATE SCHEMA IF NOT EXISTS qms AUTHORIZATION erp_owner;
CREATE SCHEMA IF NOT EXISTS mnt AUTHORIZATION erp_owner;

GRANT USAGE ON SCHEMA wms, scm, planning, mfg, qms, mnt TO erp_app, erp_worker, erp_report;

-- WMS-01..06
CREATE TABLE wms.bin_location (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    warehouse_id uuid NOT NULL,
    zone_code text NOT NULL CHECK (length(zone_code) BETWEEN 1 AND 32),
    bin_code text NOT NULL CHECK (length(bin_code) BETWEEN 1 AND 64),
    max_weight_kg numeric(28,8) NOT NULL CHECK (max_weight_kg > 0),
    used_weight_kg numeric(28,8) NOT NULL DEFAULT 0 CHECK (used_weight_kg >= 0 AND used_weight_kg <= max_weight_kg),
    hazard_class text NOT NULL DEFAULT 'standard',
    is_active boolean NOT NULL DEFAULT true,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, warehouse_id, bin_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE wms.warehouse_task (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    task_kind text NOT NULL CHECK (task_kind IN ('putaway', 'wave_pick', 'pack_sscc', 'cycle_count')),
    task_no text NOT NULL CHECK (length(task_no) BETWEEN 1 AND 64),
    warehouse_id uuid NOT NULL,
    item_id uuid NOT NULL,
    lot_no text NULL,
    picking_policy text NOT NULL DEFAULT 'FEFO' CHECK (picking_policy IN ('FEFO', 'FIFO', 'NONE')),
    planned_qty numeric(28,8) NOT NULL CHECK (planned_qty >= 0),
    actual_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (actual_qty >= 0),
    sscc_code text NULL,
    status text NOT NULL CHECK (status IN ('open', 'assigned', 'completed', 'variance_pending', 'approved')),
    assigned_to uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, task_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- SCM-01..04
CREATE TABLE scm.shipment (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    shipment_no text NOT NULL CHECK (length(shipment_no) BETWEEN 1 AND 64),
    direction text NOT NULL CHECK (direction IN ('outbound', 'reverse_rma')),
    carrier_code text NOT NULL CHECK (length(carrier_code) BETWEEN 1 AND 64),
    quoted_freight numeric(28,8) NOT NULL DEFAULT 0 CHECK (quoted_freight >= 0),
    actual_freight numeric(28,8) NOT NULL DEFAULT 0 CHECK (actual_freight >= 0),
    currency_code text NOT NULL DEFAULT 'VND' CHECK (length(currency_code) = 3),
    status text NOT NULL CHECK (status IN ('planned', 'dispatched', 'in_transit', 'delivered', 'exception')),
    status_seq int NOT NULL DEFAULT 1 CHECK (status_seq >= 1),
    pod_reference text NULL,
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, shipment_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- PLN-01..05
CREATE TABLE planning.mrp_proposal (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    proposal_no text NOT NULL CHECK (length(proposal_no) BETWEEN 1 AND 64),
    proposal_kind text NOT NULL CHECK (proposal_kind IN ('purchase', 'production', 'transfer')),
    item_id uuid NOT NULL,
    site_id uuid NOT NULL,
    demand_source text NOT NULL CHECK (demand_source IN ('forecast', 'firm_order', 'safety_stock')),
    gross_qty numeric(28,8) NOT NULL CHECK (gross_qty >= 0),
    net_qty numeric(28,8) NOT NULL CHECK (net_qty >= 0),
    due_date date NOT NULL,
    pegging_ref text NOT NULL CHECK (length(pegging_ref) BETWEEN 1 AND 128),
    status text NOT NULL CHECK (status IN ('proposed', 'approved', 'released', 'cancelled')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, proposal_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- MFG-01..07
CREATE TABLE mfg.bom_routing (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    definition_kind text NOT NULL CHECK (definition_kind IN ('bom', 'routing')),
    code text NOT NULL CHECK (length(code) BETWEEN 1 AND 64),
    item_id uuid NOT NULL,
    version_no int NOT NULL CHECK (version_no >= 1),
    effective_from date NOT NULL,
    spec_json jsonb NOT NULL,
    status text NOT NULL CHECK (status IN ('draft', 'active', 'superseded')),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, definition_kind, code, version_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE mfg.production_order (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    order_no text NOT NULL CHECK (length(order_no) BETWEEN 1 AND 64),
    item_id uuid NOT NULL,
    bom_version_id uuid NOT NULL,
    routing_version_id uuid NULL,
    is_subcontract boolean NOT NULL DEFAULT false,
    planned_qty numeric(28,8) NOT NULL CHECK (planned_qty > 0),
    completed_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (completed_qty >= 0),
    scrap_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (scrap_qty >= 0),
    wip_cost numeric(28,8) NOT NULL DEFAULT 0 CHECK (wip_cost >= 0),
    status text NOT NULL CHECK (status IN ('draft', 'released', 'in_progress', 'closed')),
    created_by uuid NOT NULL,
    released_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, order_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- QMS-01..04
CREATE TABLE qms.inspection_record (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    inspection_no text NOT NULL CHECK (length(inspection_no) BETWEEN 1 AND 64),
    stage text NOT NULL CHECK (stage IN ('incoming', 'in_process', 'final')),
    spec_version text NOT NULL CHECK (length(spec_version) BETWEEN 1 AND 64),
    item_id uuid NOT NULL,
    lot_no text NOT NULL CHECK (length(lot_no) BETWEEN 1 AND 64),
    measured_value numeric(28,8) NOT NULL,
    min_spec numeric(28,8) NOT NULL,
    max_spec numeric(28,8) NOT NULL,
    disposition text NOT NULL CHECK (disposition IN ('quarantine', 'released', 'rework', 'scrap')),
    inspected_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, inspection_no),
    CHECK (max_spec >= min_spec),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- MNT-01..05
CREATE TABLE mnt.equipment (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    equipment_code text NOT NULL CHECK (length(equipment_code) BETWEEN 1 AND 64),
    name text NOT NULL CHECK (length(name) BETWEEN 1 AND 200),
    parent_equipment_id uuid NULL,
    criticality text NOT NULL CHECK (criticality IN ('low', 'medium', 'high', 'critical')),
    meter_reading numeric(28,8) NOT NULL DEFAULT 0 CHECK (meter_reading >= 0),
    pm_interval_meter numeric(28,8) NOT NULL DEFAULT 0 CHECK (pm_interval_meter >= 0),
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, equipment_code),
    CHECK (parent_equipment_id IS NULL OR parent_equipment_id <> id),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE mnt.work_order (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    work_order_no text NOT NULL CHECK (length(work_order_no) BETWEEN 1 AND 64),
    equipment_id uuid NOT NULL,
    trigger_kind text NOT NULL CHECK (trigger_kind IN ('breakdown', 'preventive_schedule', 'meter')),
    failure_code text NULL,
    spare_cost numeric(28,8) NOT NULL DEFAULT 0 CHECK (spare_cost >= 0),
    labor_cost numeric(28,8) NOT NULL DEFAULT 0 CHECK (labor_cost >= 0),
    downtime_minutes int NOT NULL DEFAULT 0 CHECK (downtime_minutes >= 0),
    status text NOT NULL CHECK (status IN ('open', 'in_progress', 'completed', 'closed')),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, work_order_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- Explicit ENABLE + FORCE RLS & Policies
ALTER TABLE wms.bin_location ENABLE ROW LEVEL SECURITY;
ALTER TABLE wms.bin_location FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON wms.bin_location FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE wms.warehouse_task ENABLE ROW LEVEL SECURITY;
ALTER TABLE wms.warehouse_task FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON wms.warehouse_task FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE scm.shipment ENABLE ROW LEVEL SECURITY;
ALTER TABLE scm.shipment FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON scm.shipment FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE planning.mrp_proposal ENABLE ROW LEVEL SECURITY;
ALTER TABLE planning.mrp_proposal FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON planning.mrp_proposal FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE mfg.bom_routing ENABLE ROW LEVEL SECURITY;
ALTER TABLE mfg.bom_routing FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON mfg.bom_routing FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE mfg.production_order ENABLE ROW LEVEL SECURITY;
ALTER TABLE mfg.production_order FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON mfg.production_order FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE qms.inspection_record ENABLE ROW LEVEL SECURITY;
ALTER TABLE qms.inspection_record FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON qms.inspection_record FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE mnt.equipment ENABLE ROW LEVEL SECURITY;
ALTER TABLE mnt.equipment FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON mnt.equipment FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE mnt.work_order ENABLE ROW LEVEL SECURITY;
ALTER TABLE mnt.work_order FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON mnt.work_order FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

GRANT SELECT, INSERT, UPDATE ON ALL TABLES IN SCHEMA wms, scm, planning, mfg, qms, mnt TO erp_app;
GRANT SELECT ON ALL TABLES IN SCHEMA wms, scm, planning, mfg, qms, mnt TO erp_report;
