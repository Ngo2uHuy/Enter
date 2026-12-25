-- capability: PUR-01, PUR-02, PUR-03, INV-02, INV-05, WMS-01, WMS-05, MFG-02, MFG-05, FIN-10, CST-04, AR-02, AP-03, HRM-04, HRM-05, HRM-06, PAY-01, PAY-02, PAY-05
-- VErp Per-Module Business Practices (All 10 Modules: PUR, INV/WMS, MFG, FIN/CST, HRM, PAY-3P)
-- Additive migration with explicit ENABLE + FORCE RLS, NUMERIC(28,8), least-privilege erp_app grants.

-- 1. Purchasing: Buyer Assignment & 2-Step Vendor Quote (PUR-01/02/03)
CREATE TABLE purchasing.po_assignment (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    assignment_no text NOT NULL CHECK (length(assignment_no) BETWEEN 1 AND 64),
    suggest_ref_no text NOT NULL CHECK (length(suggest_ref_no) BETWEEN 1 AND 64),
    supplier_code text NOT NULL CHECK (length(supplier_code) BETWEEN 1 AND 64),
    assignee_user_id uuid NOT NULL,
    currency_code text NOT NULL DEFAULT 'VND' CHECK (length(currency_code) = 3),
    quoted_price numeric(28,8) NOT NULL CHECK (quoted_price >= 0),
    delivery_fee numeric(28,8) NOT NULL DEFAULT 0 CHECK (delivery_fee >= 0),
    other_fee numeric(28,8) NOT NULL DEFAULT 0 CHECK (other_fee >= 0),
    tax_amount numeric(28,8) NOT NULL DEFAULT 0 CHECK (tax_amount >= 0),
    total_landed numeric(28,8) NOT NULL CHECK (total_landed >= 0),
    is_confirmed boolean NOT NULL DEFAULT false,
    status text NOT NULL CHECK (status IN ('draft', 'assigned', 'checked', 'approved', 'ordered')),
    created_by uuid NOT NULL,
    checked_by uuid NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, assignment_no),
    CHECK (total_landed = quoted_price + delivery_fee + other_fee + tax_amount),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- 2. Stock: Physical Packages with Split/Merge Conservation (INV-02/05, WMS-01/05)
CREATE TABLE inventory.stock_package (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    package_code text NOT NULL CHECK (length(package_code) BETWEEN 1 AND 64),
    warehouse_code text NOT NULL CHECK (length(warehouse_code) BETWEEN 1 AND 64),
    location_path_code text NOT NULL CHECK (length(location_path_code) BETWEEN 1 AND 64),
    item_code text NOT NULL CHECK (length(item_code) BETWEEN 1 AND 64),
    primary_qty numeric(28,8) NOT NULL CHECK (primary_qty >= 0),
    secondary_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (secondary_qty >= 0),
    parent_package_id uuid NULL,
    expiry_date date NULL,
    status text NOT NULL CHECK (status IN ('active', 'split', 'merged', 'depleted')),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, package_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- 3. Manufacturing: Inter-Step Production Handover (MFG-02/05)
CREATE TABLE mfg.production_handover (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    handover_no text NOT NULL CHECK (length(handover_no) BETWEEN 1 AND 64),
    production_order_no text NOT NULL CHECK (length(production_order_no) BETWEEN 1 AND 64),
    from_step_code text NOT NULL CHECK (length(from_step_code) BETWEEN 1 AND 64),
    to_step_code text NOT NULL CHECK (length(to_step_code) BETWEEN 1 AND 64),
    item_code text NOT NULL CHECK (length(item_code) BETWEEN 1 AND 64),
    handover_qty numeric(28,8) NOT NULL CHECK (handover_qty > 0),
    accepted_qty numeric(28,8) NOT NULL DEFAULT 0 CHECK (accepted_qty >= 0 AND accepted_qty <= handover_qty),
    status text NOT NULL CHECK (status IN ('pending', 'accepted', 'rejected')),
    handed_over_by uuid NOT NULL,
    accepted_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, handover_no),
    CHECK (from_step_code <> to_step_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- 4. Accountancy: Product Costing (Material + Labor + Overhead) & AR/AP Invoice Clearing (FIN-10, CST-04, AR-02, AP-03)
CREATE TABLE finance.product_cost_calc (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    calc_no text NOT NULL CHECK (length(calc_no) BETWEEN 1 AND 64),
    period_ym text NOT NULL CHECK (period_ym ~ '^[0-9]{4}-[0-9]{2}$'),
    item_code text NOT NULL CHECK (length(item_code) BETWEEN 1 AND 64),
    output_qty numeric(28,8) NOT NULL CHECK (output_qty > 0),
    material_cost numeric(28,8) NOT NULL DEFAULT 0 CHECK (material_cost >= 0),
    labor_cost numeric(28,8) NOT NULL DEFAULT 0 CHECK (labor_cost >= 0),
    overhead_cost numeric(28,8) NOT NULL DEFAULT 0 CHECK (overhead_cost >= 0),
    total_cost numeric(28,8) NOT NULL CHECK (total_cost >= 0),
    unit_cost numeric(28,8) NOT NULL CHECK (unit_cost >= 0),
    status text NOT NULL CHECK (status IN ('draft', 'calculated', 'approved', 'posted')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, calc_no),
    CHECK (total_cost = material_cost + labor_cost + overhead_cost),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE finance.invoice_clearing (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    clearing_no text NOT NULL CHECK (length(clearing_no) BETWEEN 1 AND 64),
    party_code text NOT NULL CHECK (length(party_code) BETWEEN 1 AND 64),
    ar_invoice_ref text NOT NULL CHECK (length(ar_invoice_ref) BETWEEN 1 AND 64),
    ap_invoice_ref text NOT NULL CHECK (length(ap_invoice_ref) BETWEEN 1 AND 64),
    currency_code text NOT NULL DEFAULT 'VND' CHECK (length(currency_code) = 3),
    clearing_amount numeric(28,8) NOT NULL CHECK (clearing_amount > 0),
    status text NOT NULL CHECK (status IN ('draft', 'checked', 'approved', 'posted')),
    created_by uuid NOT NULL,
    checked_by uuid NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, clearing_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- 5. Organization/HRM: Attendance Summary & Absence Statistics (HRM-04/05/06)
CREATE TABLE hrm.attendance_summary (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    employee_code text NOT NULL CHECK (length(employee_code) BETWEEN 1 AND 64),
    period_ym text NOT NULL CHECK (period_ym ~ '^[0-9]{4}-[0-9]{2}$'),
    standard_work_days numeric(28,8) NOT NULL CHECK (standard_work_days > 0),
    actual_work_days numeric(28,8) NOT NULL CHECK (actual_work_days >= 0),
    overtime_hours numeric(28,8) NOT NULL DEFAULT 0 CHECK (overtime_hours >= 0),
    paid_leave_days numeric(28,8) NOT NULL DEFAULT 0 CHECK (paid_leave_days >= 0),
    unpaid_leave_days numeric(28,8) NOT NULL DEFAULT 0 CHECK (unpaid_leave_days >= 0),
    sick_leave_days numeric(28,8) NOT NULL DEFAULT 0 CHECK (sick_leave_days >= 0),
    missing_punch_count int NOT NULL DEFAULT 0 CHECK (missing_punch_count >= 0),
    status text NOT NULL CHECK (status IN ('draft', 'verified', 'approved', 'locked')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, employee_code, period_ym),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- 6. Payroll 3P (F3P): P1 + P2 + P3 (Group A Production / Group B Sales Commission / Group C Indirect) (PAY-01/02/05)
CREATE TABLE payroll.f3p_calc_sheet (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    sheet_no text NOT NULL CHECK (length(sheet_no) BETWEEN 1 AND 64),
    period_ym text NOT NULL CHECK (period_ym ~ '^[0-9]{4}-[0-9]{2}$'),
    employee_code text NOT NULL CHECK (length(employee_code) BETWEEN 1 AND 64),
    p3_group text NOT NULL CHECK (p3_group IN ('production_a', 'sales_b', 'indirect_c')),
    p1_position_salary numeric(28,8) NOT NULL CHECK (p1_position_salary >= 0),
    p2_competency_salary numeric(28,8) NOT NULL DEFAULT 0 CHECK (p2_competency_salary >= 0),
    p3_performance_salary numeric(28,8) NOT NULL DEFAULT 0 CHECK (p3_performance_salary >= 0),
    total_3p_salary numeric(28,8) NOT NULL CHECK (total_3p_salary >= 0),
    calc_basis_summary text NOT NULL CHECK (length(calc_basis_summary) BETWEEN 1 AND 500),
    status text NOT NULL CHECK (status IN ('draft', 'calculated', 'pending_approval', 'approved', 'locked')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, sheet_no),
    CHECK (total_3p_salary = p1_position_salary + p2_competency_salary + p3_performance_salary),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- Explicit ENABLE + FORCE RLS & Policies
ALTER TABLE purchasing.po_assignment ENABLE ROW LEVEL SECURITY;
ALTER TABLE purchasing.po_assignment FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON purchasing.po_assignment FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE inventory.stock_package ENABLE ROW LEVEL SECURITY;
ALTER TABLE inventory.stock_package FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON inventory.stock_package FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE mfg.production_handover ENABLE ROW LEVEL SECURITY;
ALTER TABLE mfg.production_handover FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON mfg.production_handover FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE finance.product_cost_calc ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.product_cost_calc FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON finance.product_cost_calc FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE finance.invoice_clearing ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.invoice_clearing FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON finance.invoice_clearing FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE hrm.attendance_summary ENABLE ROW LEVEL SECURITY;
ALTER TABLE hrm.attendance_summary FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON hrm.attendance_summary FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE payroll.f3p_calc_sheet ENABLE ROW LEVEL SECURITY;
ALTER TABLE payroll.f3p_calc_sheet FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON payroll.f3p_calc_sheet FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

GRANT SELECT, INSERT, UPDATE ON purchasing.po_assignment, inventory.stock_package, mfg.production_handover, finance.product_cost_calc, finance.invoice_clearing, hrm.attendance_summary, payroll.f3p_calc_sheet TO erp_app;
GRANT SELECT ON purchasing.po_assignment, inventory.stock_package, mfg.production_handover, finance.product_cost_calc, finance.invoice_clearing, hrm.attendance_summary, payroll.f3p_calc_sheet TO erp_report;
