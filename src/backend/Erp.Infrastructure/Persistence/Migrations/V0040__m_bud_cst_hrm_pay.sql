-- capability: BUD-01, BUD-02, BUD-03, BUD-04, BUD-05, BUD-06, CST-01, CST-02, CST-03, CST-04, CST-05, CST-06, HRM-01, HRM-02, HRM-03, HRM-04, HRM-05, HRM-06, HRM-07, PAY-01, PAY-02, PAY-03, PAY-04, PAY-05, PAY-06
-- Release M Batch 3: Budgeting, Cost Accounting, HRM & Full Payroll Engine.

CREATE SCHEMA IF NOT EXISTS budget AUTHORIZATION erp_owner;
CREATE SCHEMA IF NOT EXISTS costing AUTHORIZATION erp_owner;
CREATE SCHEMA IF NOT EXISTS hrm AUTHORIZATION erp_owner;

GRANT USAGE ON SCHEMA budget, costing, hrm TO erp_app, erp_worker, erp_report;

-- BUD-01..06
CREATE TABLE budget.budget_envelope (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    budget_code text NOT NULL CHECK (length(budget_code) BETWEEN 1 AND 64),
    fiscal_year int NOT NULL CHECK (fiscal_year BETWEEN 2000 AND 2100),
    version_no int NOT NULL CHECK (version_no >= 1),
    cost_center_code text NOT NULL CHECK (length(cost_center_code) BETWEEN 1 AND 64),
    account_code text NOT NULL CHECK (length(account_code) BETWEEN 1 AND 32),
    control_mode text NOT NULL CHECK (control_mode IN ('warning', 'hard_stop')),
    is_restricted boolean NOT NULL DEFAULT false,
    envelope_amount numeric(28,8) NOT NULL CHECK (envelope_amount >= 0),
    committed_amount numeric(28,8) NOT NULL DEFAULT 0 CHECK (committed_amount >= 0),
    actual_amount numeric(28,8) NOT NULL DEFAULT 0 CHECK (actual_amount >= 0),
    status text NOT NULL CHECK (status IN ('draft', 'submitted', 'approved', 'frozen')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, budget_code, version_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- CST-01..06
CREATE TABLE costing.cost_ledger (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    entry_kind text NOT NULL CHECK (entry_kind IN ('cost_center', 'pool_driver', 'std_rollup', 'job_actual', 'allocation_sim', 'variance')),
    code text NOT NULL CHECK (length(code) BETWEEN 1 AND 64),
    period_ym text NOT NULL CHECK (period_ym ~ '^[0-9]{4}-[0-9]{2}$'),
    standard_cost numeric(28,8) NOT NULL DEFAULT 0 CHECK (standard_cost >= 0),
    actual_cost numeric(28,8) NOT NULL DEFAULT 0 CHECK (actual_cost >= 0),
    variance_amount numeric(28,8) NOT NULL DEFAULT 0,
    driver_qty numeric(28,8) NOT NULL DEFAULT 1 CHECK (driver_qty > 0),
    is_simulation boolean NOT NULL DEFAULT false,
    status text NOT NULL CHECK (status IN ('draft', 'simulated', 'posted')),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, entry_kind, code, period_ym),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- HRM-01..07
CREATE TABLE hrm.employee (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    employee_code text NOT NULL CHECK (length(employee_code) BETWEEN 1 AND 64),
    person_id uuid NOT NULL,
    full_name text NOT NULL CHECK (length(full_name) BETWEEN 1 AND 200),
    position_code text NOT NULL CHECK (length(position_code) BETWEEN 1 AND 64),
    manager_employee_id uuid NULL,
    contract_status text NOT NULL CHECK (contract_status IN ('onboarding', 'active', 'offboarding', 'terminated')),
    leave_balance_days numeric(28,8) NOT NULL DEFAULT 12 CHECK (leave_balance_days >= 0),
    base_salary_vnd numeric(28,8) NOT NULL DEFAULT 0 CHECK (base_salary_vnd >= 0),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, employee_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE hrm.leave_timesheet (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    record_kind text NOT NULL CHECK (record_kind IN ('leave', 'attendance', 'timesheet', 'ess_request')),
    employee_id uuid NOT NULL,
    period_ym text NOT NULL CHECK (period_ym ~ '^[0-9]{4}-[0-9]{2}$'),
    quantity numeric(28,8) NOT NULL CHECK (quantity >= 0),
    timezone text NOT NULL DEFAULT 'Asia/Ho_Chi_Minh',
    status text NOT NULL CHECK (status IN ('draft', 'submitted', 'approved', 'rejected')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- PAY-01..06
CREATE TABLE payroll.payroll_run (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    run_code text NOT NULL CHECK (length(run_code) BETWEEN 1 AND 64),
    period_ym text NOT NULL CHECK (period_ym ~ '^[0-9]{4}-[0-9]{2}$'),
    gross_total numeric(28,8) NOT NULL CHECK (gross_total >= 0),
    pit_total numeric(28,8) NOT NULL CHECK (pit_total >= 0),
    insurance_employee_total numeric(28,8) NOT NULL CHECK (insurance_employee_total >= 0),
    insurance_employer_total numeric(28,8) NOT NULL CHECK (insurance_employer_total >= 0),
    net_pay_total numeric(28,8) NOT NULL CHECK (net_pay_total >= 0),
    status text NOT NULL CHECK (status IN ('draft', 'reviewed', 'approved', 'locked', 'payout_proposed')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, run_code),
    CHECK (net_pay_total = gross_total - pit_total - insurance_employee_total),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- Explicit ENABLE + FORCE RLS & Policies
ALTER TABLE budget.budget_envelope ENABLE ROW LEVEL SECURITY;
ALTER TABLE budget.budget_envelope FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON budget.budget_envelope FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE costing.cost_ledger ENABLE ROW LEVEL SECURITY;
ALTER TABLE costing.cost_ledger FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON costing.cost_ledger FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE hrm.employee ENABLE ROW LEVEL SECURITY;
ALTER TABLE hrm.employee FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON hrm.employee FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE hrm.leave_timesheet ENABLE ROW LEVEL SECURITY;
ALTER TABLE hrm.leave_timesheet FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON hrm.leave_timesheet FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE payroll.payroll_run ENABLE ROW LEVEL SECURITY;
ALTER TABLE payroll.payroll_run FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON payroll.payroll_run FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

GRANT SELECT, INSERT, UPDATE ON ALL TABLES IN SCHEMA budget, costing, hrm TO erp_app;
GRANT SELECT, INSERT, UPDATE ON payroll.payroll_run TO erp_app;
GRANT SELECT ON ALL TABLES IN SCHEMA budget, costing, hrm TO erp_report;
