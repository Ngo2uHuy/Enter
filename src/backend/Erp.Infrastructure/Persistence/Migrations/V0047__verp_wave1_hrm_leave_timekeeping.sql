-- capability: HRM-02, HRM-03, HRM-04, HRM-05, PAY-02, PAY-05
-- Wave 1 (VErp HRM & Payroll): Leave Quota Rules, Leave Balance Ledger, Leave Requests, Overtime Requests, Shift Config, Daily Timesheet, Payroll Period Additions.

CREATE TABLE hrm.leave_quota_rule (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    rule_code text NOT NULL CHECK (length(rule_code) BETWEEN 1 AND 64),
    rule_name text NOT NULL CHECK (length(rule_name) BETWEEN 1 AND 200),
    base_annual_days numeric(28,8) NOT NULL DEFAULT 12 CHECK (base_annual_days >= 0),
    seniority_step_years int NOT NULL DEFAULT 5 CHECK (seniority_step_years >= 1),
    seniority_bonus_days numeric(28,8) NOT NULL DEFAULT 1 CHECK (seniority_bonus_days >= 0),
    max_carryover_days numeric(28,8) NOT NULL DEFAULT 5 CHECK (max_carryover_days >= 0),
    is_active boolean NOT NULL DEFAULT true,
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, rule_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE hrm.leave_balance_ledger (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    employee_code text NOT NULL CHECK (length(employee_code) BETWEEN 1 AND 64),
    leave_year int NOT NULL CHECK (leave_year BETWEEN 2000 AND 2100),
    entry_kind text NOT NULL CHECK (entry_kind IN ('opening', 'accrual', 'deduction', 'refund', 'carryover')),
    delta_days numeric(28,8) NOT NULL,
    balance_after numeric(28,8) NOT NULL CHECK (balance_after >= 0),
    reference_no text NULL,
    note text NULL,
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE hrm.leave_request (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    request_no text NOT NULL CHECK (length(request_no) BETWEEN 1 AND 64),
    employee_code text NOT NULL CHECK (length(employee_code) BETWEEN 1 AND 64),
    leave_type text NOT NULL CHECK (leave_type IN ('P', 'Ro', 'Om', 'TS', 'CH')),
    from_date date NOT NULL,
    to_date date NOT NULL,
    session_mode text NOT NULL DEFAULT 'full' CHECK (session_mode IN ('full', 'am', 'pm')),
    leave_days numeric(28,8) NOT NULL CHECK (leave_days > 0),
    handover_to text NULL,
    reason text NOT NULL CHECK (length(reason) BETWEEN 1 AND 500),
    status text NOT NULL CHECK (status IN ('draft', 'submitted', 'approved', 'rejected', 'cancelled')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, request_no),
    CHECK (to_date >= from_date),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE hrm.overtime_request (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    request_no text NOT NULL CHECK (length(request_no) BETWEEN 1 AND 64),
    employee_code text NOT NULL CHECK (length(employee_code) BETWEEN 1 AND 64),
    work_date date NOT NULL,
    ot_hours numeric(28,8) NOT NULL CHECK (ot_hours > 0 AND ot_hours <= 16),
    rate_multiplier numeric(28,8) NOT NULL CHECK (rate_multiplier IN (1.5, 2.0, 3.0)),
    weighted_hours numeric(28,8) NOT NULL CHECK (weighted_hours > 0),
    reason text NOT NULL CHECK (length(reason) BETWEEN 1 AND 500),
    status text NOT NULL CHECK (status IN ('draft', 'submitted', 'approved', 'rejected')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, request_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE hrm.shift_config (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    shift_code text NOT NULL CHECK (length(shift_code) BETWEEN 1 AND 32),
    shift_name text NOT NULL CHECK (length(shift_name) BETWEEN 1 AND 128),
    start_time text NOT NULL CHECK (start_time ~ '^[0-2][0-9]:[0-5][0-9]$'),
    end_time text NOT NULL CHECK (end_time ~ '^[0-2][0-9]:[0-5][0-9]$'),
    break_minutes int NOT NULL DEFAULT 60 CHECK (break_minutes >= 0 AND break_minutes <= 240),
    late_grace_minutes int NOT NULL DEFAULT 10 CHECK (late_grace_minutes >= 0 AND late_grace_minutes <= 60),
    is_active boolean NOT NULL DEFAULT true,
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, shift_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE hrm.daily_timesheet (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    employee_code text NOT NULL CHECK (length(employee_code) BETWEEN 1 AND 64),
    work_date date NOT NULL,
    shift_code text NOT NULL CHECK (length(shift_code) BETWEEN 1 AND 32),
    check_in text NULL,
    check_out text NULL,
    work_units numeric(28,8) NOT NULL DEFAULT 1 CHECK (work_units >= 0 AND work_units <= 2),
    missing_punch boolean NOT NULL DEFAULT false,
    absence_code text NULL CHECK (absence_code IS NULL OR absence_code IN ('P', 'Ro', 'Om', 'TS', 'CH')),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, employee_code, work_date),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE payroll.period_addition_bill (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    bill_no text NOT NULL CHECK (length(bill_no) BETWEEN 1 AND 64),
    period_ym text NOT NULL CHECK (period_ym ~ '^[0-9]{4}-[0-9]{2}$'),
    employee_code text NOT NULL CHECK (length(employee_code) BETWEEN 1 AND 64),
    bill_kind text NOT NULL CHECK (bill_kind IN ('bonus', 'allowance', 'deduction', 'advance')),
    amount_vnd numeric(28,8) NOT NULL CHECK (amount_vnd > 0),
    note text NULL,
    status text NOT NULL CHECK (status IN ('draft', 'approved', 'posted')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, bill_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- Explicit ENABLE + FORCE ROW LEVEL SECURITY & Policies
ALTER TABLE hrm.leave_quota_rule ENABLE ROW LEVEL SECURITY;
ALTER TABLE hrm.leave_quota_rule FORCE ROW LEVEL SECURITY;
CREATE POLICY hrm_leave_quota_rule_iso ON hrm.leave_quota_rule
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE hrm.leave_balance_ledger ENABLE ROW LEVEL SECURITY;
ALTER TABLE hrm.leave_balance_ledger FORCE ROW LEVEL SECURITY;
CREATE POLICY hrm_leave_balance_ledger_iso ON hrm.leave_balance_ledger
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE hrm.leave_request ENABLE ROW LEVEL SECURITY;
ALTER TABLE hrm.leave_request FORCE ROW LEVEL SECURITY;
CREATE POLICY hrm_leave_request_iso ON hrm.leave_request
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE hrm.overtime_request ENABLE ROW LEVEL SECURITY;
ALTER TABLE hrm.overtime_request FORCE ROW LEVEL SECURITY;
CREATE POLICY hrm_overtime_request_iso ON hrm.overtime_request
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE hrm.shift_config ENABLE ROW LEVEL SECURITY;
ALTER TABLE hrm.shift_config FORCE ROW LEVEL SECURITY;
CREATE POLICY hrm_shift_config_iso ON hrm.shift_config
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE hrm.daily_timesheet ENABLE ROW LEVEL SECURITY;
ALTER TABLE hrm.daily_timesheet FORCE ROW LEVEL SECURITY;
CREATE POLICY hrm_daily_timesheet_iso ON hrm.daily_timesheet
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE payroll.period_addition_bill ENABLE ROW LEVEL SECURITY;
ALTER TABLE payroll.period_addition_bill FORCE ROW LEVEL SECURITY;
CREATE POLICY payroll_period_addition_bill_iso ON payroll.period_addition_bill
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

GRANT SELECT, INSERT, UPDATE ON
    hrm.leave_quota_rule,
    hrm.leave_balance_ledger,
    hrm.leave_request,
    hrm.overtime_request,
    hrm.shift_config,
    hrm.daily_timesheet,
    payroll.period_addition_bill
TO erp_app;
