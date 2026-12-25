-- capability: FIN-10, CST-04, TAX-03, CFG-01, BIA-01, INT-01
-- Wave 6 (VErp Finance P&L, Overhead Allocation, E-Invoice Provider Config, GenCode, Work Calendar, Saved Reports, Import Mapping).

CREATE TABLE finance.order_pnl_calc (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    pnl_no text NOT NULL CHECK (length(pnl_no) BETWEEN 1 AND 64),
    period_ym text NOT NULL CHECK (period_ym ~ '^[0-9]{4}-[0-9]{2}$'),
    sales_order_no text NOT NULL CHECK (length(sales_order_no) BETWEEN 1 AND 64),
    revenue_vnd numeric(28,8) NOT NULL DEFAULT 0 CHECK (revenue_vnd >= 0),
    cogs_vnd numeric(28,8) NOT NULL DEFAULT 0 CHECK (cogs_vnd >= 0),
    direct_expense_vnd numeric(28,8) NOT NULL DEFAULT 0 CHECK (direct_expense_vnd >= 0),
    net_profit_vnd numeric(28,8) NOT NULL DEFAULT 0,
    pnl_closed boolean NOT NULL DEFAULT false,
    created_by uuid NOT NULL,
    closed_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, pnl_no),
    CHECK (net_profit_vnd = revenue_vnd - cogs_vnd - direct_expense_vnd),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE finance.overhead_allocation (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    alloc_no text NOT NULL CHECK (length(alloc_no) BETWEEN 1 AND 64),
    period_ym text NOT NULL CHECK (period_ym ~ '^[0-9]{4}-[0-9]{2}$'),
    basis text NOT NULL CHECK (basis IN ('labor_hours', 'output_qty', 'material_cost')),
    pool_amount_vnd numeric(28,8) NOT NULL CHECK (pool_amount_vnd > 0),
    target_cost_center text NOT NULL CHECK (length(target_cost_center) BETWEEN 1 AND 64),
    allocated_amount_vnd numeric(28,8) NOT NULL CHECK (allocated_amount_vnd >= 0 AND allocated_amount_vnd <= pool_amount_vnd),
    status text NOT NULL CHECK (status IN ('draft', 'posted')),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, alloc_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE tax.einvoice_provider_config (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    provider_code text NOT NULL CHECK (provider_code IN ('VNPT', 'VIETTEL', 'MISA', 'EASYINVOICE')),
    endpoint_url text NOT NULL CHECK (endpoint_url ~ '^https://'),
    vault_secret_ref text NOT NULL CHECK (vault_secret_ref ~ '^vault://'),
    invoice_series text NOT NULL CHECK (length(invoice_series) BETWEEN 1 AND 32),
    is_active boolean NOT NULL DEFAULT true,
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, provider_code, invoice_series),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE platform.gencode_rule (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    object_type text NOT NULL CHECK (length(object_type) BETWEEN 1 AND 64),
    prefix text NOT NULL CHECK (length(prefix) BETWEEN 1 AND 16),
    date_format text NOT NULL DEFAULT 'YYYYMM',
    seq_digits int NOT NULL DEFAULT 4 CHECK (seq_digits BETWEEN 3 AND 10),
    next_seq bigint NOT NULL DEFAULT 1 CHECK (next_seq >= 1),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, object_type),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE platform.work_calendar (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    holiday_date date NOT NULL,
    holiday_name text NOT NULL CHECK (length(holiday_name) BETWEEN 1 AND 200),
    is_paid_holiday boolean NOT NULL DEFAULT true,
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, holiday_date),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE analytics.saved_report_snapshot (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    snapshot_no text NOT NULL CHECK (length(snapshot_no) BETWEEN 1 AND 64),
    report_code text NOT NULL CHECK (length(report_code) BETWEEN 1 AND 64),
    period_ym text NOT NULL CHECK (period_ym ~ '^[0-9]{4}-[0-9]{2}$'),
    summary_json jsonb NOT NULL DEFAULT '{}'::jsonb,
    checksum_sha256 text NOT NULL CHECK (length(checksum_sha256) = 64),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, snapshot_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE integration.import_mapping_profile (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    profile_code text NOT NULL CHECK (length(profile_code) BETWEEN 1 AND 64),
    target_entity text NOT NULL CHECK (length(target_entity) BETWEEN 1 AND 64),
    source_format text NOT NULL CHECK (source_format IN ('xlsx', 'csv', 'json')),
    column_map_json jsonb NOT NULL DEFAULT '{}'::jsonb,
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, profile_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- Explicit ENABLE + FORCE ROW LEVEL SECURITY & Policies
ALTER TABLE finance.order_pnl_calc ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.order_pnl_calc FORCE ROW LEVEL SECURITY;
CREATE POLICY fin_order_pnl_calc_iso ON finance.order_pnl_calc
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE finance.overhead_allocation ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.overhead_allocation FORCE ROW LEVEL SECURITY;
CREATE POLICY fin_overhead_allocation_iso ON finance.overhead_allocation
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE tax.einvoice_provider_config ENABLE ROW LEVEL SECURITY;
ALTER TABLE tax.einvoice_provider_config FORCE ROW LEVEL SECURITY;
CREATE POLICY tax_einvoice_provider_config_iso ON tax.einvoice_provider_config
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE platform.gencode_rule ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.gencode_rule FORCE ROW LEVEL SECURITY;
CREATE POLICY platform_gencode_rule_iso ON platform.gencode_rule
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE platform.work_calendar ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.work_calendar FORCE ROW LEVEL SECURITY;
CREATE POLICY platform_work_calendar_iso ON platform.work_calendar
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE analytics.saved_report_snapshot ENABLE ROW LEVEL SECURITY;
ALTER TABLE analytics.saved_report_snapshot FORCE ROW LEVEL SECURITY;
CREATE POLICY bia_saved_report_snapshot_iso ON analytics.saved_report_snapshot
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE integration.import_mapping_profile ENABLE ROW LEVEL SECURITY;
ALTER TABLE integration.import_mapping_profile FORCE ROW LEVEL SECURITY;
CREATE POLICY int_import_mapping_profile_iso ON integration.import_mapping_profile
    USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()))
    WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

GRANT SELECT, INSERT, UPDATE ON
    finance.order_pnl_calc,
    finance.overhead_allocation,
    tax.einvoice_provider_config,
    platform.gencode_rule,
    platform.work_calendar,
    analytics.saved_report_snapshot,
    integration.import_mapping_profile
TO erp_app;
