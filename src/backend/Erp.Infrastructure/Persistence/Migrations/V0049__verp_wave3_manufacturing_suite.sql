-- capability: MFG-01, MFG-02, MFG-03, MFG-05, MFG-06
-- Wave 3 (VErp Manufacturing Suite): Work Steps & Molds, Production Plans, Assignments, Outsource Requests, Labor Logs.

CREATE TABLE mfg.work_step (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    step_code text NOT NULL CHECK (length(step_code) BETWEEN 1 AND 64),
    step_name text NOT NULL CHECK (length(step_name) BETWEEN 1 AND 200),
    mold_code text NULL,
    target_qty_per_hour numeric(28,8) NOT NULL CHECK (target_qty_per_hour > 0),
    is_active boolean NOT NULL DEFAULT true,
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, step_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE mfg.production_plan (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    plan_no text NOT NULL CHECK (length(plan_no) BETWEEN 1 AND 64),
    period_ym text NOT NULL CHECK (period_ym ~ '^[0-9]{4}-[0-9]{2}$'),
    item_code text NOT NULL CHECK (length(item_code) BETWEEN 1 AND 64),
    planned_qty numeric(28,8) NOT NULL CHECK (planned_qty > 0),
    shift_code text NOT NULL DEFAULT 'CA-1',
    status text NOT NULL CHECK (status IN ('draft', 'scheduled', 'released', 'completed')),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, plan_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE mfg.production_assignment (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    assign_no text NOT NULL CHECK (length(assign_no) BETWEEN 1 AND 64),
    production_order_no text NOT NULL CHECK (length(production_order_no) BETWEEN 1 AND 64),
    step_code text NOT NULL CHECK (length(step_code) BETWEEN 1 AND 64),
    work_center_code text NOT NULL CHECK (length(work_center_code) BETWEEN 1 AND 64),
    assigned_qty numeric(28,8) NOT NULL CHECK (assigned_qty > 0),
    completed_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (completed_qty >= 0 AND completed_qty <= assigned_qty),
    status text NOT NULL CHECK (status IN ('assigned', 'in_progress', 'done')),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, assign_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE mfg.outsource_request (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    outsource_no text NOT NULL CHECK (length(outsource_no) BETWEEN 1 AND 64),
    outsource_kind text NOT NULL CHECK (outsource_kind IN ('part', 'step')),
    production_order_no text NOT NULL CHECK (length(production_order_no) BETWEEN 1 AND 64),
    vendor_code text NOT NULL CHECK (length(vendor_code) BETWEEN 1 AND 64),
    item_or_step_code text NOT NULL CHECK (length(item_or_step_code) BETWEEN 1 AND 64),
    qty numeric(28,8) NOT NULL CHECK (qty > 0),
    status text NOT NULL CHECK (status IN ('draft', 'approved', 'sent', 'received')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, outsource_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE mfg.labor_log (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    production_order_no text NOT NULL CHECK (length(production_order_no) BETWEEN 1 AND 64),
    step_code text NOT NULL CHECK (length(step_code) BETWEEN 1 AND 64),
    employee_code text NOT NULL CHECK (length(employee_code) BETWEEN 1 AND 64),
    work_date date NOT NULL,
    hours_worked numeric(28,8) NOT NULL CHECK (hours_worked > 0 AND hours_worked <= 24),
    good_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (good_qty >= 0),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- Explicit ENABLE + FORCE ROW LEVEL SECURITY & Policies
ALTER TABLE mfg.work_step ENABLE ROW LEVEL SECURITY;
ALTER TABLE mfg.work_step FORCE ROW LEVEL SECURITY;
CREATE POLICY mfg_work_step_iso ON mfg.work_step
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE mfg.production_plan ENABLE ROW LEVEL SECURITY;
ALTER TABLE mfg.production_plan FORCE ROW LEVEL SECURITY;
CREATE POLICY mfg_production_plan_iso ON mfg.production_plan
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE mfg.production_assignment ENABLE ROW LEVEL SECURITY;
ALTER TABLE mfg.production_assignment FORCE ROW LEVEL SECURITY;
CREATE POLICY mfg_production_assignment_iso ON mfg.production_assignment
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE mfg.outsource_request ENABLE ROW LEVEL SECURITY;
ALTER TABLE mfg.outsource_request FORCE ROW LEVEL SECURITY;
CREATE POLICY mfg_outsource_request_iso ON mfg.outsource_request
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE mfg.labor_log ENABLE ROW LEVEL SECURITY;
ALTER TABLE mfg.labor_log FORCE ROW LEVEL SECURITY;
CREATE POLICY mfg_labor_log_iso ON mfg.labor_log
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

GRANT SELECT, INSERT, UPDATE ON
    mfg.work_step,
    mfg.production_plan,
    mfg.production_assignment,
    mfg.outsource_request,
    mfg.labor_log
TO erp_app;
