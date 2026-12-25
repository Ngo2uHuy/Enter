-- capability: MFG-04, INV-07, PUR-03, HRM-04, CFG-01, DOC-04
-- V0054 (Wave 7): Complete D:\Source\verp-api business gap closure
-- Covers: Molds, Product Semi, Month Plan, Turn Shift, Outsource Tracking, Purity Calc, Product Properties,
-- Inventory Rotation, MRP Material Calc, Supplier Price List, Timekeeping Symbols, Department Calendar,
-- Barcode Config, User Notifications, and Internal User Guides (SOP).

CREATE TABLE mfg.production_mold (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    mold_code text NOT NULL CHECK (length(mold_code) BETWEEN 1 AND 64),
    mold_name text NOT NULL CHECK (length(mold_name) BETWEEN 1 AND 200),
    work_step_code text NOT NULL CHECK (length(work_step_code) BETWEEN 1 AND 64),
    cavity_count integer NOT NULL DEFAULT 1 CHECK (cavity_count >= 1),
    cycle_time_seconds numeric(28,8) NOT NULL DEFAULT 0 CHECK (cycle_time_seconds >= 0),
    shot_count integer NOT NULL DEFAULT 0 CHECK (shot_count >= 0),
    max_shot_count integer NOT NULL DEFAULT 100000 CHECK (max_shot_count >= 1),
    status text NOT NULL DEFAULT 'active' CHECK (status IN ('active', 'maintenance', 'retired')),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, mold_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE mfg.product_semi (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    semi_code text NOT NULL CHECK (length(semi_code) BETWEEN 1 AND 64),
    semi_name text NOT NULL CHECK (length(semi_name) BETWEEN 1 AND 200),
    parent_item_code text NOT NULL CHECK (length(parent_item_code) BETWEEN 1 AND 64),
    work_step_code text NOT NULL CHECK (length(work_step_code) BETWEEN 1 AND 64),
    loss_rate_pct numeric(28,8) NOT NULL DEFAULT 0 CHECK (loss_rate_pct >= 0 AND loss_rate_pct < 100),
    is_active boolean NOT NULL DEFAULT true,
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, semi_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE mfg.month_plan (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    plan_code text NOT NULL CHECK (length(plan_code) BETWEEN 1 AND 64),
    period_ym text NOT NULL CHECK (period_ym ~ '^[0-9]{4}-[0-9]{2}$'),
    item_code text NOT NULL CHECK (length(item_code) BETWEEN 1 AND 64),
    target_qty numeric(28,8) NOT NULL CHECK (target_qty > 0),
    completed_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (completed_qty >= 0),
    status text NOT NULL DEFAULT 'draft' CHECK (status IN ('draft', 'approved', 'in_progress', 'done')),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, plan_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE mfg.production_turn_shift (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    schedule_date date NOT NULL,
    shift_code text NOT NULL CHECK (length(shift_code) BETWEEN 1 AND 32),
    line_code text NOT NULL CHECK (length(line_code) BETWEEN 1 AND 64),
    work_step_code text NOT NULL CHECK (length(work_step_code) BETWEEN 1 AND 64),
    planned_qty numeric(28,8) NOT NULL CHECK (planned_qty > 0),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, schedule_date, shift_code, line_code, work_step_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE mfg.outsource_track (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    track_no text NOT NULL CHECK (length(track_no) BETWEEN 1 AND 64),
    outsource_req_no text NOT NULL CHECK (length(outsource_req_no) BETWEEN 1 AND 64),
    supplier_code text NOT NULL CHECK (length(supplier_code) BETWEEN 1 AND 64),
    item_code text NOT NULL CHECK (length(item_code) BETWEEN 1 AND 64),
    issued_material_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (issued_material_qty >= 0),
    received_output_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (received_output_qty >= 0),
    scrap_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (scrap_qty >= 0),
    status text NOT NULL DEFAULT 'in_progress' CHECK (status IN ('in_progress', 'reconciled', 'closed')),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, track_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE inventory.product_purity_calc (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    calc_no text NOT NULL CHECK (length(calc_no) BETWEEN 1 AND 64),
    item_code text NOT NULL CHECK (length(item_code) BETWEEN 1 AND 64),
    lot_no text NOT NULL CHECK (length(lot_no) BETWEEN 1 AND 64),
    raw_qty numeric(28,8) NOT NULL CHECK (raw_qty > 0),
    standard_purity_pct numeric(28,8) NOT NULL CHECK (standard_purity_pct > 0 AND standard_purity_pct <= 100),
    actual_purity_pct numeric(28,8) NOT NULL CHECK (actual_purity_pct > 0 AND actual_purity_pct <= 100),
    adjusted_qty numeric(28,8) NOT NULL CHECK (adjusted_qty > 0),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, calc_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE inventory.product_property (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    property_code text NOT NULL CHECK (length(property_code) BETWEEN 1 AND 64),
    property_name text NOT NULL CHECK (length(property_name) BETWEEN 1 AND 128),
    data_type text NOT NULL CHECK (data_type IN ('text', 'numeric', 'boolean', 'enum')),
    unit_label text NULL CHECK (unit_label IS NULL OR length(unit_label) <= 32),
    is_active boolean NOT NULL DEFAULT true,
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, property_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE inventory.inventory_rotation_snapshot (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    period_ym text NOT NULL CHECK (period_ym ~ '^[0-9]{4}-[0-9]{2}$'),
    warehouse_code text NOT NULL CHECK (length(warehouse_code) BETWEEN 1 AND 64),
    item_code text NOT NULL CHECK (length(item_code) BETWEEN 1 AND 64),
    avg_inventory_value numeric(28,8) NOT NULL CHECK (avg_inventory_value >= 0),
    cogs_period_value numeric(28,8) NOT NULL CHECK (cogs_period_value >= 0),
    turnover_ratio numeric(28,8) NOT NULL DEFAULT 0 CHECK (turnover_ratio >= 0),
    days_on_hand numeric(28,8) NOT NULL DEFAULT 0 CHECK (days_on_hand >= 0),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, period_ym, warehouse_code, item_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE purchasing.material_calc_run (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    calc_no text NOT NULL CHECK (length(calc_no) BETWEEN 1 AND 64),
    period_ym text NOT NULL CHECK (period_ym ~ '^[0-9]{4}-[0-9]{2}$'),
    item_code text NOT NULL CHECK (length(item_code) BETWEEN 1 AND 64),
    gross_required_qty numeric(28,8) NOT NULL CHECK (gross_required_qty >= 0),
    on_hand_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (on_hand_qty >= 0),
    on_order_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (on_order_qty >= 0),
    net_purchase_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (net_purchase_qty >= 0),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, calc_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE purchasing.supplier_price_list (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    supplier_code text NOT NULL CHECK (length(supplier_code) BETWEEN 1 AND 64),
    item_code text NOT NULL CHECK (length(item_code) BETWEEN 1 AND 64),
    uom_code text NOT NULL CHECK (length(uom_code) BETWEEN 1 AND 32),
    min_qty numeric(28,8) NOT NULL DEFAULT 1 CHECK (min_qty > 0),
    unit_price numeric(28,8) NOT NULL CHECK (unit_price >= 0),
    currency_code text NOT NULL DEFAULT 'VND' CHECK (length(currency_code) = 3),
    valid_from date NOT NULL,
    valid_to date NULL,
    is_active boolean NOT NULL DEFAULT true,
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, supplier_code, item_code, min_qty, valid_from),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE hrm.timekeeping_symbol (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    symbol_code text NOT NULL CHECK (length(symbol_code) BETWEEN 1 AND 16),
    symbol_name text NOT NULL CHECK (length(symbol_name) BETWEEN 1 AND 128),
    symbol_kind text NOT NULL CHECK (symbol_kind IN ('attendance', 'absence', 'overtime')),
    work_unit_factor numeric(28,8) NOT NULL DEFAULT 1 CHECK (work_unit_factor >= 0 AND work_unit_factor <= 4),
    is_paid boolean NOT NULL DEFAULT true,
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, symbol_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE hrm.department_calendar (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    department_code text NOT NULL CHECK (length(department_code) BETWEEN 1 AND 64),
    calendar_date date NOT NULL,
    day_kind text NOT NULL CHECK (day_kind IN ('workday', 'day_off', 'makeup_workday')),
    shift_code text NULL CHECK (shift_code IS NULL OR length(shift_code) <= 32),
    note text NULL CHECK (note IS NULL OR length(note) <= 256),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, department_code, calendar_date),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE platform.barcode_config (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    config_code text NOT NULL CHECK (length(config_code) BETWEEN 1 AND 64),
    standard_kind text NOT NULL CHECK (standard_kind IN ('CODE128', 'EAN13', 'QR', 'GS1_128')),
    prefix text NOT NULL DEFAULT '' CHECK (length(prefix) <= 32),
    pattern_template text NOT NULL CHECK (length(pattern_template) BETWEEN 1 AND 128),
    is_active boolean NOT NULL DEFAULT true,
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, config_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE platform.user_notification (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    title text NOT NULL CHECK (length(title) BETWEEN 1 AND 200),
    body text NOT NULL CHECK (length(body) BETWEEN 1 AND 1000),
    severity text NOT NULL DEFAULT 'info' CHECK (severity IN ('info', 'warning', 'urgent')),
    ref_route text NULL CHECK (ref_route IS NULL OR length(ref_route) <= 200),
    is_read boolean NOT NULL DEFAULT false,
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE platform.user_guide (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    guide_code text NOT NULL CHECK (length(guide_code) BETWEEN 1 AND 64),
    module_code text NOT NULL CHECK (length(module_code) BETWEEN 2 AND 16),
    title text NOT NULL CHECK (length(title) BETWEEN 1 AND 200),
    content_md text NOT NULL CHECK (length(content_md) BETWEEN 1 AND 8000),
    is_published boolean NOT NULL DEFAULT true,
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, guide_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- RLS (ENABLE + FORCE) on all 15 tables
ALTER TABLE mfg.production_mold ENABLE ROW LEVEL SECURITY;
ALTER TABLE mfg.production_mold FORCE ROW LEVEL SECURITY;
CREATE POLICY mfg_production_mold_iso ON mfg.production_mold
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE mfg.product_semi ENABLE ROW LEVEL SECURITY;
ALTER TABLE mfg.product_semi FORCE ROW LEVEL SECURITY;
CREATE POLICY mfg_product_semi_iso ON mfg.product_semi
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE mfg.month_plan ENABLE ROW LEVEL SECURITY;
ALTER TABLE mfg.month_plan FORCE ROW LEVEL SECURITY;
CREATE POLICY mfg_month_plan_iso ON mfg.month_plan
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE mfg.production_turn_shift ENABLE ROW LEVEL SECURITY;
ALTER TABLE mfg.production_turn_shift FORCE ROW LEVEL SECURITY;
CREATE POLICY mfg_production_turn_shift_iso ON mfg.production_turn_shift
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE mfg.outsource_track ENABLE ROW LEVEL SECURITY;
ALTER TABLE mfg.outsource_track FORCE ROW LEVEL SECURITY;
CREATE POLICY mfg_outsource_track_iso ON mfg.outsource_track
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE inventory.product_purity_calc ENABLE ROW LEVEL SECURITY;
ALTER TABLE inventory.product_purity_calc FORCE ROW LEVEL SECURITY;
CREATE POLICY inv_product_purity_calc_iso ON inventory.product_purity_calc
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE inventory.product_property ENABLE ROW LEVEL SECURITY;
ALTER TABLE inventory.product_property FORCE ROW LEVEL SECURITY;
CREATE POLICY inv_product_property_iso ON inventory.product_property
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE inventory.inventory_rotation_snapshot ENABLE ROW LEVEL SECURITY;
ALTER TABLE inventory.inventory_rotation_snapshot FORCE ROW LEVEL SECURITY;
CREATE POLICY inv_inventory_rotation_snapshot_iso ON inventory.inventory_rotation_snapshot
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE purchasing.material_calc_run ENABLE ROW LEVEL SECURITY;
ALTER TABLE purchasing.material_calc_run FORCE ROW LEVEL SECURITY;
CREATE POLICY pur_material_calc_run_iso ON purchasing.material_calc_run
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE purchasing.supplier_price_list ENABLE ROW LEVEL SECURITY;
ALTER TABLE purchasing.supplier_price_list FORCE ROW LEVEL SECURITY;
CREATE POLICY pur_supplier_price_list_iso ON purchasing.supplier_price_list
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE hrm.timekeeping_symbol ENABLE ROW LEVEL SECURITY;
ALTER TABLE hrm.timekeeping_symbol FORCE ROW LEVEL SECURITY;
CREATE POLICY hrm_timekeeping_symbol_iso ON hrm.timekeeping_symbol
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE hrm.department_calendar ENABLE ROW LEVEL SECURITY;
ALTER TABLE hrm.department_calendar FORCE ROW LEVEL SECURITY;
CREATE POLICY hrm_department_calendar_iso ON hrm.department_calendar
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE platform.barcode_config ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.barcode_config FORCE ROW LEVEL SECURITY;
CREATE POLICY platform_barcode_config_iso ON platform.barcode_config
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE platform.user_notification ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.user_notification FORCE ROW LEVEL SECURITY;
CREATE POLICY platform_user_notification_iso ON platform.user_notification
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE platform.user_guide ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.user_guide FORCE ROW LEVEL SECURITY;
CREATE POLICY platform_user_guide_iso ON platform.user_guide
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

GRANT SELECT, INSERT, UPDATE ON
    mfg.production_mold,
    mfg.product_semi,
    mfg.month_plan,
    mfg.production_turn_shift,
    mfg.outsource_track,
    inventory.product_purity_calc,
    inventory.product_property,
    inventory.inventory_rotation_snapshot,
    purchasing.material_calc_run,
    purchasing.supplier_price_list,
    hrm.timekeeping_symbol,
    hrm.department_calendar,
    platform.barcode_config,
    platform.user_notification,
    platform.user_guide
TO erp_app;
