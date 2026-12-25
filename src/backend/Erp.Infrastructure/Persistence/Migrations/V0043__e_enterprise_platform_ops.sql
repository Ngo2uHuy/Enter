-- capability: FND-08, FND-09, IAM-06, IAM-07, IAM-08, IAM-09, MDM-09, WFL-06, WFL-07, DOC-07, CRM-08, SAL-09, SAL-10, PUR-10, INV-11, INV-12, WMS-07, FIN-13, FIN-14, FIN-15, AR-08, AP-08, CAS-08, CAS-09, TAX-07, TAX-13, AST-07, AST-08, BUD-07, BUD-08, CST-07, CST-08, PLN-06, PLN-07, MFG-08, MFG-09, QMS-05, QMS-06, QMS-07, MNT-06, MNT-07, HRM-08, HRM-09, PAY-07, PRJ-06, PRJ-07, PRJ-08, SVC-07, RET-06, RET-07, SCM-05, SCM-06, SCM-07, INT-06, INT-07, INT-08, INT-09, BIA-05, BIA-06, BIA-07, OPS-06, OPS-07, EXT-03, EXT-04, EXT-06, EXT-07, CFG-14, WEB-11
-- Release E Batch 2: Enterprise Cell Placement, Retention/Legal Hold, Break-Glass IAM, Multi-Book Finance/Tax/Lease, CAPA, Omnichannel, CDC/Migration & Certified BI.

CREATE SCHEMA IF NOT EXISTS enterprise AUTHORIZATION erp_owner;
GRANT USAGE ON SCHEMA enterprise TO erp_app, erp_worker, erp_report;

CREATE TABLE enterprise.tenant_cell_placement (
    tenant_id uuid NOT NULL,
    id uuid NOT NULL,
    cell_code text NOT NULL CHECK (length(cell_code) BETWEEN 1 AND 64),
    region_code text NOT NULL CHECK (length(region_code) BETWEEN 1 AND 32),
    routing_version bigint NOT NULL DEFAULT 1 CHECK (routing_version >= 1),
    retention_months int NOT NULL DEFAULT 120 CHECK (retention_months >= 120),
    legal_hold_active boolean NOT NULL DEFAULT false,
    status text NOT NULL CHECK (status IN ('active', 'draining', 'suspended', 'offboarding')),
    updated_by uuid NOT NULL,
    updated_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, id),
    UNIQUE (tenant_id, cell_code),
    FOREIGN KEY (tenant_id) REFERENCES platform.tenant (id)
);

CREATE TABLE enterprise.break_glass_grant (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    grantee_user_id uuid NOT NULL,
    permission_key text NOT NULL CHECK (length(permission_key) BETWEEN 1 AND 128),
    reason text NOT NULL CHECK (length(reason) BETWEEN 5 AND 500),
    duration_minutes int NOT NULL CHECK (duration_minutes BETWEEN 1 AND 240),
    status text NOT NULL CHECK (status IN ('requested', 'active', 'revoked', 'expired')),
    requested_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE enterprise.enterprise_ledger_item (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    capability_id text NOT NULL CHECK (length(capability_id) BETWEEN 5 AND 16),
    domain_kind text NOT NULL CHECK (domain_kind IN ('parallel_book', 'lease_rou', 'transfer_pricing', 'deferred_revenue', 'ecl_provision', 'treasury_hedge', 'capa_record', 'voucher_liability', 'migration_cutover', 'certified_dataset')),
    reference_no text NOT NULL CHECK (length(reference_no) BETWEEN 1 AND 64),
    currency_code text NOT NULL DEFAULT 'VND' CHECK (length(currency_code) = 3),
    principal_amount numeric(28,8) NOT NULL DEFAULT 0 CHECK (principal_amount >= 0),
    adjustment_amount numeric(28,8) NOT NULL DEFAULT 0,
    status text NOT NULL CHECK (status IN ('draft', 'pending_legal_binding', 'verified', 'posted', 'closed')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, domain_kind, reference_no),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

ALTER TABLE enterprise.tenant_cell_placement ENABLE ROW LEVEL SECURITY;
ALTER TABLE enterprise.tenant_cell_placement FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant ON enterprise.tenant_cell_placement FOR ALL USING (tenant_id = platform.current_tenant_id()) WITH CHECK (tenant_id = platform.current_tenant_id());

ALTER TABLE enterprise.break_glass_grant ENABLE ROW LEVEL SECURITY;
ALTER TABLE enterprise.break_glass_grant FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON enterprise.break_glass_grant FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE enterprise.enterprise_ledger_item ENABLE ROW LEVEL SECURITY;
ALTER TABLE enterprise.enterprise_ledger_item FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_company ON enterprise.enterprise_ledger_item FOR ALL USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

GRANT SELECT, INSERT, UPDATE ON ALL TABLES IN SCHEMA enterprise TO erp_app;
GRANT SELECT ON ALL TABLES IN SCHEMA enterprise TO erp_report;
