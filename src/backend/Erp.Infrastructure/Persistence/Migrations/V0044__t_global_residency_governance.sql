-- capability: FND-10, IAM-10, MDM-10, WFL-08, DOC-08, WMS-08, FIN-16, CAS-10, TAX-08, PLN-08, MFG-10, QMS-08, MNT-08, HRM-10, PAY-08, SVC-08, RET-08, SCM-08, ICO-08, CON-09, CON-10, EPM-08, GRC-07, GRC-08, INT-10, BIA-08, OPS-09, OPS-10, EXT-08
-- Release T: Global Residency, Cross-Cell Orchestration, Group Restatement, Discovery Custody & AI Governance.

CREATE SCHEMA IF NOT EXISTS global_tier AUTHORIZATION erp_owner;
GRANT USAGE ON SCHEMA global_tier TO erp_app, erp_worker, erp_report;

CREATE TABLE global_tier.data_residency_policy (
    tenant_id uuid NOT NULL,
    id uuid NOT NULL,
    policy_code text NOT NULL CHECK (length(policy_code) BETWEEN 1 AND 64),
    allowed_regions text NOT NULL CHECK (length(allowed_regions) BETWEEN 2 AND 256),
    release_ring text NOT NULL CHECK (release_ring IN ('canary', 'early', 'general', 'pinned')),
    privileged_ticket_required boolean NOT NULL DEFAULT true,
    status text NOT NULL CHECK (status IN ('active', 'superseded')),
    updated_by uuid NOT NULL,
    updated_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, id),
    UNIQUE (tenant_id, policy_code),
    FOREIGN KEY (tenant_id) REFERENCES platform.tenant (id)
);

CREATE TABLE global_tier.group_restatement_pack (
    tenant_id uuid NOT NULL,
    id uuid NOT NULL,
    pack_code text NOT NULL CHECK (length(pack_code) BETWEEN 1 AND 64),
    period_ym text NOT NULL CHECK (period_ym ~ '^[0-9]{4}-[0-9]{2}$'),
    restatement_no int NOT NULL DEFAULT 0 CHECK (restatement_no >= 0),
    as_published_hash text NOT NULL CHECK (length(as_published_hash) >= 16),
    restatement_reason text NULL,
    equity_adjustment numeric(28,8) NOT NULL DEFAULT 0,
    status text NOT NULL CHECK (status IN ('draft', 'published', 'restated', 'locked')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, id),
    UNIQUE (tenant_id, pack_code, restatement_no),
    FOREIGN KEY (tenant_id) REFERENCES platform.tenant (id)
);

CREATE TABLE global_tier.ai_governance_policy (
    tenant_id uuid NOT NULL,
    id uuid NOT NULL,
    provider_region text NOT NULL CHECK (length(provider_region) BETWEEN 2 AND 64),
    consent_required boolean NOT NULL DEFAULT true,
    external_transfer_allowed boolean NOT NULL DEFAULT false,
    monthly_budget_vnd numeric(28,8) NOT NULL DEFAULT 0 CHECK (monthly_budget_vnd >= 0),
    kill_switch_enabled boolean NOT NULL DEFAULT false,
    assessment_kind text NOT NULL CHECK (assessment_kind IN ('self_assessment', 'independent_certification')),
    updated_by uuid NOT NULL,
    updated_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, id),
    FOREIGN KEY (tenant_id) REFERENCES platform.tenant (id)
);

CREATE TABLE global_tier.cross_cell_event (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    capability_id text NOT NULL CHECK (length(capability_id) BETWEEN 5 AND 16),
    correlation_key text NOT NULL CHECK (length(correlation_key) BETWEEN 1 AND 128),
    sequence_no bigint NOT NULL CHECK (sequence_no >= 1),
    manifest_hash text NOT NULL CHECK (length(manifest_hash) >= 16),
    target_region text NOT NULL CHECK (length(target_region) BETWEEN 2 AND 64),
    status text NOT NULL CHECK (status IN ('pending', 'reconciled', 'pending_compensation', 'aborted')),
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, correlation_key, sequence_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

ALTER TABLE global_tier.data_residency_policy ENABLE ROW LEVEL SECURITY;
ALTER TABLE global_tier.data_residency_policy FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant ON global_tier.data_residency_policy FOR ALL USING (tenant_id = platform.current_tenant_id()) WITH CHECK (tenant_id = platform.current_tenant_id());

ALTER TABLE global_tier.group_restatement_pack ENABLE ROW LEVEL SECURITY;
ALTER TABLE global_tier.group_restatement_pack FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant ON global_tier.group_restatement_pack FOR ALL USING (tenant_id = platform.current_tenant_id()) WITH CHECK (tenant_id = platform.current_tenant_id());

ALTER TABLE global_tier.ai_governance_policy ENABLE ROW LEVEL SECURITY;
ALTER TABLE global_tier.ai_governance_policy FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant ON global_tier.ai_governance_policy FOR ALL USING (tenant_id = platform.current_tenant_id()) WITH CHECK (tenant_id = platform.current_tenant_id());

ALTER TABLE global_tier.cross_cell_event ENABLE ROW LEVEL SECURITY;
ALTER TABLE global_tier.cross_cell_event FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON global_tier.cross_cell_event FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

GRANT SELECT, INSERT, UPDATE ON ALL TABLES IN SCHEMA global_tier TO erp_app;
GRANT SELECT ON ALL TABLES IN SCHEMA global_tier TO erp_report;
