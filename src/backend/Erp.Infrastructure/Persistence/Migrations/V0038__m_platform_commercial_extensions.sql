-- capability: FND-07, IAM-04, IAM-05, MDM-07, MDM-08, WFL-02, WFL-03, WFL-04, WFL-05, DOC-05, CRM-05, CRM-06, CRM-07, SAL-08, PUR-02, PUR-07, PUR-08, PUR-09, INV-07, INV-08, INV-09, INV-10, FIN-10, FIN-11, FIN-12, AR-05, AR-06, AR-07, AP-06, AP-07, CAS-06, CAS-07, AST-05, INT-02, INT-03, INT-04, INT-05, BIA-03, BIA-04, OPS-05, EXT-01, EXT-02, EXT-05, UXD-06, UXD-07, CFG-04, CFG-05, CFG-06, CFG-09, CFG-10, CFG-12, WEB-07
-- Release M Batch 1: Platform, Governance, Commercial & Finance Extensions.

CREATE SCHEMA IF NOT EXISTS extensions AUTHORIZATION erp_owner;
GRANT USAGE ON SCHEMA extensions TO erp_app, erp_worker, erp_report;

-- FND-07 / CFG-04..06/09/10/12 / EXT-01/02/05 / UXD-06/07 / INT-02..05 / WFL-02..05 / DOC-05 / BIA-03..04 / WEB-07
CREATE TABLE extensions.config_override (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    scope_level text NOT NULL CHECK (scope_level IN ('group', 'company', 'site')),
    scope_ref_id uuid NOT NULL,
    config_key text NOT NULL CHECK (length(config_key) BETWEEN 1 AND 128),
    value_json jsonb NOT NULL,
    source_version int NOT NULL DEFAULT 1 CHECK (source_version >= 1),
    effective_from date NOT NULL,
    status text NOT NULL CHECK (status IN ('draft', 'active', 'superseded')),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, scope_level, scope_ref_id, config_key, source_version),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE extensions.custom_field_def (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    entity_type text NOT NULL CHECK (length(entity_type) BETWEEN 1 AND 64),
    stable_field_id text NOT NULL CHECK (length(stable_field_id) BETWEEN 1 AND 64),
    data_type text NOT NULL CHECK (data_type IN ('text', 'decimal', 'date', 'boolean', 'enum')),
    is_indexed boolean NOT NULL DEFAULT false,
    is_pii boolean NOT NULL DEFAULT false,
    is_required boolean NOT NULL DEFAULT false,
    rule_expression text NULL,
    status text NOT NULL CHECK (status IN ('active', 'deprecated')),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, entity_type, stable_field_id),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE extensions.feature_flag (
    tenant_id uuid NOT NULL,
    id uuid NOT NULL,
    flag_key text NOT NULL CHECK (length(flag_key) BETWEEN 1 AND 64),
    rollout_percent int NOT NULL CHECK (rollout_percent BETWEEN 0 AND 100),
    kill_switch boolean NOT NULL DEFAULT false,
    cohort_seed text NOT NULL CHECK (length(cohort_seed) BETWEEN 1 AND 64),
    cache_version bigint NOT NULL DEFAULT 1,
    updated_by uuid NOT NULL,
    updated_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, id),
    UNIQUE (tenant_id, flag_key),
    FOREIGN KEY (tenant_id) REFERENCES platform.tenant (id)
);

CREATE TABLE extensions.webhook_endpoint (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    endpoint_code text NOT NULL CHECK (length(endpoint_code) BETWEEN 1 AND 64),
    target_url text NOT NULL CHECK (target_url LIKE 'https://%'),
    event_topics text NOT NULL CHECK (length(event_topics) BETWEEN 1 AND 500),
    signing_secret_ref text NOT NULL CHECK (length(signing_secret_ref) BETWEEN 1 AND 128),
    replay_window_seconds int NOT NULL DEFAULT 300 CHECK (replay_window_seconds BETWEEN 30 AND 3600),
    status text NOT NULL CHECK (status IN ('active', 'paused', 'revoked')),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, endpoint_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE extensions.ocr_draft (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    source_document_id uuid NOT NULL,
    document_kind text NOT NULL CHECK (document_kind IN ('supplier_invoice', 'receipt', 'expense')),
    extracted_amount numeric(28,8) NOT NULL CHECK (extracted_amount >= 0),
    extracted_tax numeric(28,8) NOT NULL CHECK (extracted_tax >= 0),
    currency_code text NOT NULL CHECK (length(currency_code) = 3),
    provenance_hash text NOT NULL CHECK (length(provenance_hash) >= 16),
    status text NOT NULL CHECK (status IN ('draft_unverified', 'verified', 'rejected')),
    verified_by uuid NULL,
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE extensions.saved_view (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    view_code text NOT NULL CHECK (length(view_code) BETWEEN 1 AND 64),
    route_path text NOT NULL CHECK (length(route_path) BETWEEN 1 AND 200),
    owner_user_id uuid NOT NULL,
    is_shared boolean NOT NULL DEFAULT false,
    required_permission text NOT NULL CHECK (length(required_permission) BETWEEN 1 AND 128),
    layout_json jsonb NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, view_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- CRM-05..07 / SAL-08 / PUR-02/07..09 / INV-07..10 / FIN-10..12 / AR-05..07 / AP-06..07 / CAS-06..07 / AST-05
CREATE TABLE crm.territory_forecast (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    record_kind text NOT NULL CHECK (record_kind IN ('territory', 'campaign', 'forecast')),
    code text NOT NULL CHECK (length(code) BETWEEN 1 AND 64),
    name text NOT NULL CHECK (length(name) BETWEEN 1 AND 200),
    owner_user_id uuid NOT NULL,
    period_ym text NULL,
    quota_amount numeric(28,8) NOT NULL DEFAULT 0 CHECK (quota_amount >= 0),
    forecast_amount numeric(28,8) NOT NULL DEFAULT 0 CHECK (forecast_amount >= 0),
    currency_code text NOT NULL DEFAULT 'VND' CHECK (length(currency_code) = 3),
    status text NOT NULL CHECK (status IN ('active', 'locked', 'archived')),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, record_kind, code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE sales.blanket_contract (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    contract_no text NOT NULL CHECK (length(contract_no) BETWEEN 1 AND 64),
    direction text NOT NULL CHECK (direction IN ('sales', 'purchase')),
    party_id uuid NOT NULL,
    currency_code text NOT NULL CHECK (length(currency_code) = 3),
    committed_amount numeric(28,8) NOT NULL CHECK (committed_amount > 0),
    released_amount numeric(28,8) NOT NULL DEFAULT 0 CHECK (released_amount >= 0 AND released_amount <= committed_amount),
    valid_from date NOT NULL,
    valid_to date NOT NULL,
    status text NOT NULL CHECK (status IN ('draft', 'active', 'closed')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, direction, contract_no),
    CHECK (valid_to >= valid_from),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE purchasing.rfq_landed_cost (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    record_kind text NOT NULL CHECK (record_kind IN ('rfq_bid', 'landed_cost', 'supplier_onboarding')),
    reference_no text NOT NULL CHECK (length(reference_no) BETWEEN 1 AND 64),
    party_id uuid NOT NULL,
    currency_code text NOT NULL CHECK (length(currency_code) = 3),
    source_amount numeric(28,8) NOT NULL CHECK (source_amount >= 0),
    allocated_amount numeric(28,8) NOT NULL DEFAULT 0 CHECK (allocated_amount >= 0),
    allocation_basis text NOT NULL CHECK (allocation_basis IN ('value', 'weight', 'quantity', 'none')),
    status text NOT NULL CHECK (status IN ('draft', 'approved', 'posted')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, record_kind, reference_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE inventory.lot_serial_control (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    item_id uuid NOT NULL,
    lot_or_serial_no text NOT NULL CHECK (length(lot_or_serial_no) BETWEEN 1 AND 64),
    tracking_kind text NOT NULL CHECK (tracking_kind IN ('lot', 'serial')),
    ownership_type text NOT NULL CHECK (ownership_type IN ('company', 'supplier_consignment', 'customer_owned')),
    quality_status text NOT NULL CHECK (quality_status IN ('released', 'quarantine', 'blocked')),
    standard_cost numeric(28,8) NOT NULL DEFAULT 0 CHECK (standard_cost >= 0),
    expiry_date date NULL,
    source_receipt_id uuid NULL,
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, item_id, lot_or_serial_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE finance.close_allocation_control (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    record_kind text NOT NULL CHECK (record_kind IN ('allocation_rule', 'close_checklist', 'payment_proposal', 'dunning_dispute', 'asset_impairment')),
    code text NOT NULL CHECK (length(code) BETWEEN 1 AND 64),
    period_ym text NOT NULL CHECK (period_ym ~ '^[0-9]{4}-[0-9]{2}$'),
    source_amount numeric(28,8) NOT NULL DEFAULT 0 CHECK (source_amount >= 0),
    allocated_amount numeric(28,8) NOT NULL DEFAULT 0 CHECK (allocated_amount >= 0),
    status text NOT NULL CHECK (status IN ('open', 'disputed', 'approved', 'completed')),
    owner_user_id uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, record_kind, code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- Explicit ENABLE + FORCE RLS & Policies
ALTER TABLE extensions.config_override ENABLE ROW LEVEL SECURITY;
ALTER TABLE extensions.config_override FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON extensions.config_override FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE extensions.custom_field_def ENABLE ROW LEVEL SECURITY;
ALTER TABLE extensions.custom_field_def FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON extensions.custom_field_def FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE extensions.feature_flag ENABLE ROW LEVEL SECURITY;
ALTER TABLE extensions.feature_flag FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant ON extensions.feature_flag FOR ALL USING (tenant_id = platform.current_tenant_id()) WITH CHECK (tenant_id = platform.current_tenant_id());

ALTER TABLE extensions.webhook_endpoint ENABLE ROW LEVEL SECURITY;
ALTER TABLE extensions.webhook_endpoint FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON extensions.webhook_endpoint FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE extensions.ocr_draft ENABLE ROW LEVEL SECURITY;
ALTER TABLE extensions.ocr_draft FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON extensions.ocr_draft FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE extensions.saved_view ENABLE ROW LEVEL SECURITY;
ALTER TABLE extensions.saved_view FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON extensions.saved_view FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE crm.territory_forecast ENABLE ROW LEVEL SECURITY;
ALTER TABLE crm.territory_forecast FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON crm.territory_forecast FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE sales.blanket_contract ENABLE ROW LEVEL SECURITY;
ALTER TABLE sales.blanket_contract FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON sales.blanket_contract FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE purchasing.rfq_landed_cost ENABLE ROW LEVEL SECURITY;
ALTER TABLE purchasing.rfq_landed_cost FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON purchasing.rfq_landed_cost FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE inventory.lot_serial_control ENABLE ROW LEVEL SECURITY;
ALTER TABLE inventory.lot_serial_control FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON inventory.lot_serial_control FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE finance.close_allocation_control ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.close_allocation_control FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON finance.close_allocation_control FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

GRANT SELECT, INSERT, UPDATE ON ALL TABLES IN SCHEMA extensions TO erp_app;
GRANT SELECT, INSERT, UPDATE ON crm.territory_forecast, sales.blanket_contract, purchasing.rfq_landed_cost, inventory.lot_serial_control, finance.close_allocation_control TO erp_app;
GRANT SELECT ON ALL TABLES IN SCHEMA extensions TO erp_report;
