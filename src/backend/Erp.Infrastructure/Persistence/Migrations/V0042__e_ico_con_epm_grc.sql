-- capability: ICO-01, ICO-02, ICO-03, ICO-04, ICO-05, ICO-06, ICO-07, CON-01, CON-02, CON-03, CON-04, CON-05, CON-06, CON-07, CON-08, EPM-01, EPM-02, EPM-03, EPM-04, EPM-05, EPM-06, EPM-07, GRC-01, GRC-02, GRC-03, GRC-04, GRC-05, GRC-06
-- Release E Batch 1: Intercompany (ICO), Consolidation (CON), Enterprise Performance Management (EPM) & GRC.

CREATE SCHEMA IF NOT EXISTS intercompany AUTHORIZATION erp_owner;
CREATE SCHEMA IF NOT EXISTS consolidation AUTHORIZATION erp_owner;
CREATE SCHEMA IF NOT EXISTS epm AUTHORIZATION erp_owner;
CREATE SCHEMA IF NOT EXISTS grc_ent AUTHORIZATION erp_owner;

GRANT USAGE ON SCHEMA intercompany, consolidation, epm, grc_ent TO erp_app, erp_worker, erp_report;

-- ICO-01..07
CREATE TABLE intercompany.ic_transaction (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    ic_ref_no text NOT NULL CHECK (length(ic_ref_no) BETWEEN 1 AND 64),
    tx_kind text NOT NULL CHECK (tx_kind IN ('mirrored_order', 'stock_transfer', 'service_recharge', 'netting_settlement')),
    counterparty_company_id uuid NOT NULL,
    currency_code text NOT NULL CHECK (length(currency_code) = 3),
    due_to_amount numeric(28,8) NOT NULL DEFAULT 0 CHECK (due_to_amount >= 0),
    due_from_amount numeric(28,8) NOT NULL DEFAULT 0 CHECK (due_from_amount >= 0),
    status text NOT NULL CHECK (status IN ('draft', 'matched', 'disputed', 'settled')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, ic_ref_no),
    CHECK (counterparty_company_id <> company_id),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- CON-01..08
CREATE TABLE consolidation.con_package (
    tenant_id uuid NOT NULL,
    id uuid NOT NULL,
    group_code text NOT NULL CHECK (length(group_code) BETWEEN 1 AND 64),
    period_ym text NOT NULL CHECK (period_ym ~ '^[0-9]{4}-[0-9]{2}$'),
    entity_company_id uuid NOT NULL,
    ownership_pct numeric(28,8) NOT NULL CHECK (ownership_pct BETWEEN 0 AND 100),
    local_currency text NOT NULL CHECK (length(local_currency) = 3),
    group_currency text NOT NULL CHECK (length(group_currency) = 3),
    cta_adjustment numeric(28,8) NOT NULL DEFAULT 0,
    ic_elimination_debit numeric(28,8) NOT NULL DEFAULT 0 CHECK (ic_elimination_debit >= 0),
    ic_elimination_credit numeric(28,8) NOT NULL DEFAULT 0 CHECK (ic_elimination_credit >= 0),
    nci_amount numeric(28,8) NOT NULL DEFAULT 0,
    status text NOT NULL CHECK (status IN ('collecting', 'validated', 'eliminated', 'approved')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, id),
    UNIQUE (tenant_id, group_code, period_ym, entity_company_id),
    CHECK (ic_elimination_debit = ic_elimination_credit),
    FOREIGN KEY (tenant_id) REFERENCES platform.tenant (id)
);

-- EPM-01..07
CREATE TABLE epm.plan_scenario (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    scenario_code text NOT NULL CHECK (length(scenario_code) BETWEEN 1 AND 64),
    plan_kind text NOT NULL CHECK (plan_kind IN ('driver_plan', 'integrated_forecast', 'workforce_capex', 'what_if', 'kpi_scorecard')),
    fiscal_year int NOT NULL CHECK (fiscal_year BETWEEN 2000 AND 2100),
    revenue_target numeric(28,8) NOT NULL DEFAULT 0 CHECK (revenue_target >= 0),
    ebitda_target numeric(28,8) NOT NULL DEFAULT 0,
    capex_limit numeric(28,8) NOT NULL DEFAULT 0 CHECK (capex_limit >= 0),
    status text NOT NULL CHECK (status IN ('draft', 'submitted', 'locked')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, scenario_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- GRC-01..06
CREATE TABLE grc_ent.risk_control (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    record_kind text NOT NULL CHECK (record_kind IN ('risk_register', 'sod_review', 'control_test', 'audit_finding', 'policy_attestation', 'legal_hold')),
    code text NOT NULL CHECK (length(code) BETWEEN 1 AND 64),
    title text NOT NULL CHECK (length(title) BETWEEN 1 AND 200),
    severity text NOT NULL CHECK (severity IN ('low', 'medium', 'high', 'critical')),
    legal_hold_active boolean NOT NULL DEFAULT false,
    status text NOT NULL CHECK (status IN ('open', 'remediating', 'verified', 'closed')),
    owner_user_id uuid NOT NULL,
    verified_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, record_kind, code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

ALTER TABLE intercompany.ic_transaction ENABLE ROW LEVEL SECURITY;
ALTER TABLE intercompany.ic_transaction FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON intercompany.ic_transaction FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE consolidation.con_package ENABLE ROW LEVEL SECURITY;
ALTER TABLE consolidation.con_package FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant ON consolidation.con_package FOR ALL USING (tenant_id = platform.current_tenant_id()) WITH CHECK (tenant_id = platform.current_tenant_id());

ALTER TABLE epm.plan_scenario ENABLE ROW LEVEL SECURITY;
ALTER TABLE epm.plan_scenario FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON epm.plan_scenario FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE grc_ent.risk_control ENABLE ROW LEVEL SECURITY;
ALTER TABLE grc_ent.risk_control FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON grc_ent.risk_control FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

GRANT SELECT, INSERT, UPDATE ON ALL TABLES IN SCHEMA intercompany, consolidation, epm, grc_ent TO erp_app;
GRANT SELECT ON ALL TABLES IN SCHEMA intercompany, consolidation, epm, grc_ent TO erp_report;
