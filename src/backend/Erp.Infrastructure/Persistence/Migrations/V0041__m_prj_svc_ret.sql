-- capability: PRJ-01, PRJ-02, PRJ-03, PRJ-04, PRJ-05, SVC-01, SVC-02, SVC-03, SVC-04, SVC-05, SVC-06, RET-01, RET-02, RET-03, RET-04, RET-05
-- Release M Batch 4: Projects (PRJ), Field Service (SVC) & Retail POS (RET).

CREATE SCHEMA IF NOT EXISTS project AUTHORIZATION erp_owner;
CREATE SCHEMA IF NOT EXISTS service AUTHORIZATION erp_owner;
CREATE SCHEMA IF NOT EXISTS retail AUTHORIZATION erp_owner;

GRANT USAGE ON SCHEMA project, service, retail TO erp_app, erp_worker, erp_report;

-- PRJ-01..05
CREATE TABLE project.project_header (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    project_code text NOT NULL CHECK (length(project_code) BETWEEN 1 AND 64),
    name text NOT NULL CHECK (length(name) BETWEEN 1 AND 200),
    billing_model text NOT NULL CHECK (billing_model IN ('tm', 'fixed_price', 'milestone')),
    baseline_budget numeric(28,8) NOT NULL CHECK (baseline_budget >= 0),
    actual_cost numeric(28,8) NOT NULL DEFAULT 0 CHECK (actual_cost >= 0),
    billed_amount numeric(28,8) NOT NULL DEFAULT 0 CHECK (billed_amount >= 0),
    retention_percent numeric(28,8) NOT NULL DEFAULT 0 CHECK (retention_percent BETWEEN 0 AND 100),
    status text NOT NULL CHECK (status IN ('draft', 'active', 'on_hold', 'closed')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, project_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- SVC-01..06
CREATE TABLE service.service_ticket (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    ticket_no text NOT NULL CHECK (length(ticket_no) BETWEEN 1 AND 64),
    installed_asset_code text NOT NULL CHECK (length(installed_asset_code) BETWEEN 1 AND 64),
    entitlement_kind text NOT NULL CHECK (entitlement_kind IN ('warranty', 'contract', 'billable')),
    severity text NOT NULL CHECK (severity IN ('p1', 'p2', 'p3', 'p4')),
    sla_minutes int NOT NULL CHECK (sla_minutes > 0),
    assigned_technician_id uuid NULL,
    billable_amount numeric(28,8) NOT NULL DEFAULT 0 CHECK (billable_amount >= 0),
    status text NOT NULL CHECK (status IN ('open', 'dispatched', 'paused_sla', 'resolved', 'billed')),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, ticket_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- RET-01..05
CREATE TABLE retail.pos_shift (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    store_code text NOT NULL CHECK (length(store_code) BETWEEN 1 AND 32),
    register_code text NOT NULL CHECK (length(register_code) BETWEEN 1 AND 32),
    shift_no text NOT NULL CHECK (length(shift_no) BETWEEN 1 AND 64),
    cashier_user_id uuid NOT NULL,
    opening_float numeric(28,8) NOT NULL CHECK (opening_float >= 0),
    expected_cash numeric(28,8) NOT NULL DEFAULT 0 CHECK (expected_cash >= 0),
    counted_cash numeric(28,8) NULL CHECK (counted_cash IS NULL OR counted_cash >= 0),
    variance_amount numeric(28,8) NOT NULL DEFAULT 0,
    status text NOT NULL CHECK (status IN ('open', 'closed', 'reconciled')),
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, shift_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE retail.pos_sale (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    shift_id uuid NOT NULL,
    receipt_no text NOT NULL CHECK (length(receipt_no) BETWEEN 1 AND 64),
    offline_sync_key text NULL,
    amount_due numeric(28,8) NOT NULL CHECK (amount_due >= 0),
    tender_total numeric(28,8) NOT NULL CHECK (tender_total = amount_due),
    refunded_amount numeric(28,8) NOT NULL DEFAULT 0 CHECK (refunded_amount >= 0 AND refunded_amount <= amount_due),
    status text NOT NULL CHECK (status IN ('completed', 'partially_refunded', 'refunded')),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, receipt_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- Explicit ENABLE + FORCE RLS & Policies
ALTER TABLE project.project_header ENABLE ROW LEVEL SECURITY;
ALTER TABLE project.project_header FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON project.project_header FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE service.service_ticket ENABLE ROW LEVEL SECURITY;
ALTER TABLE service.service_ticket FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON service.service_ticket FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE retail.pos_shift ENABLE ROW LEVEL SECURITY;
ALTER TABLE retail.pos_shift FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON retail.pos_shift FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE retail.pos_sale ENABLE ROW LEVEL SECURITY;
ALTER TABLE retail.pos_sale FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON retail.pos_sale FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

GRANT SELECT, INSERT, UPDATE ON ALL TABLES IN SCHEMA project, service, retail TO erp_app;
GRANT SELECT ON ALL TABLES IN SCHEMA project, service, retail TO erp_report;
