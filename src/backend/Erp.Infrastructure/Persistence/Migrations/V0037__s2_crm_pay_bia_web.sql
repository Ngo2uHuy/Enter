-- capability: CRM-01, CRM-02, CRM-03, CRM-04, PAY-09, BIA-01, BIA-02, WEB-01, WEB-02, WEB-03, WEB-04, WEB-05, WEB-06, WEB-08, WEB-09, WEB-10, WEB-12
-- Release S2: CRM-01..04, PAY-09, BIA-01..02, WEB-01..06/08..10/12.
-- Additive migration with ENABLE + FORCE RLS and least-privilege grants to erp_app.

CREATE SCHEMA IF NOT EXISTS crm AUTHORIZATION erp_owner;
CREATE SCHEMA IF NOT EXISTS payroll AUTHORIZATION erp_owner;
CREATE SCHEMA IF NOT EXISTS analytics AUTHORIZATION erp_owner;
CREATE SCHEMA IF NOT EXISTS web AUTHORIZATION erp_owner;

GRANT USAGE ON SCHEMA crm, payroll, analytics, web TO erp_app, erp_worker, erp_report;

-- CRM-01..04 (company-scoped)
CREATE TABLE crm.lead (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    lead_code text NOT NULL CHECK (length(lead_code) BETWEEN 1 AND 64),
    full_name text NOT NULL CHECK (length(full_name) BETWEEN 1 AND 200),
    company_name text NULL,
    email text NULL,
    phone text NULL,
    source_channel text NOT NULL CHECK (length(source_channel) BETWEEN 1 AND 64),
    owner_user_id uuid NOT NULL,
    status text NOT NULL CHECK (status IN ('new', 'qualified', 'converted', 'disqualified')),
    converted_party_id uuid NULL,
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, lead_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);
CREATE INDEX ix_crm_lead_email ON crm.lead (tenant_id, company_id, lower(email)) WHERE email IS NOT NULL;

CREATE TABLE crm.contact (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    party_id uuid NOT NULL,
    full_name text NOT NULL CHECK (length(full_name) BETWEEN 1 AND 200),
    email text NULL,
    phone text NULL,
    marketing_consent boolean NOT NULL DEFAULT false,
    consent_proof_hash text NULL,
    opt_out boolean NOT NULL DEFAULT false,
    updated_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE crm.opportunity (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    opp_code text NOT NULL CHECK (length(opp_code) BETWEEN 1 AND 64),
    party_id uuid NOT NULL,
    title text NOT NULL CHECK (length(title) BETWEEN 1 AND 250),
    stage text NOT NULL CHECK (stage IN ('qualification', 'proposal', 'negotiation', 'won', 'lost')),
    probability_pct numeric(5,2) NOT NULL CHECK (probability_pct >= 0 AND probability_pct <= 100),
    expected_amount numeric(28,8) NOT NULL CHECK (expected_amount >= 0),
    currency_code char(3) NOT NULL,
    expected_close_date date NOT NULL,
    owner_user_id uuid NOT NULL,
    approved_by uuid NULL,
    close_reason text NULL,
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, opp_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
    CHECK (stage NOT IN ('won', 'lost') OR close_reason IS NOT NULL)
);

CREATE TABLE crm.activity (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    subject_type text NOT NULL CHECK (subject_type IN ('lead', 'party', 'opportunity')),
    subject_id uuid NOT NULL,
    activity_type text NOT NULL CHECK (activity_type IN ('call', 'meeting', 'task', 'email')),
    title text NOT NULL CHECK (length(title) BETWEEN 1 AND 250),
    due_at timestamptz NOT NULL,
    timezone text NOT NULL CHECK (length(timezone) BETWEEN 1 AND 64),
    owner_user_id uuid NOT NULL,
    delegate_user_id uuid NULL,
    status text NOT NULL CHECK (status IN ('open', 'completed', 'cancelled')),
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- PAY-09 VN Social/Health/Unemployment Insurance & KPCĐ (D13: no payroll engine dependency)
CREATE TABLE payroll.insurance_policy_param (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    regime_code text NOT NULL CHECK (regime_code IN ('TT99', 'TT133', 'TT58')),
    effective_from date NOT NULL,
    effective_to date NULL,
    base_salary_cap numeric(28,8) NOT NULL CHECK (base_salary_cap > 0),
    region_min_wage_cap numeric(28,8) NOT NULL CHECK (region_min_wage_cap > 0),
    bhxh_emp_rate numeric(8,6) NOT NULL CHECK (bhxh_emp_rate >= 0 AND bhxh_emp_rate <= 1),
    bhxh_er_rate numeric(8,6) NOT NULL CHECK (bhxh_er_rate >= 0 AND bhxh_er_rate <= 1),
    bhyt_emp_rate numeric(8,6) NOT NULL CHECK (bhyt_emp_rate >= 0 AND bhyt_emp_rate <= 1),
    bhyt_er_rate numeric(8,6) NOT NULL CHECK (bhyt_er_rate >= 0 AND bhyt_er_rate <= 1),
    bhtn_emp_rate numeric(8,6) NOT NULL CHECK (bhtn_emp_rate >= 0 AND bhtn_emp_rate <= 1),
    bhtn_er_rate numeric(8,6) NOT NULL CHECK (bhtn_er_rate >= 0 AND bhtn_er_rate <= 1),
    kpcd_rate numeric(8,6) NOT NULL CHECK (kpcd_rate >= 0 AND kpcd_rate <= 1),
    rule_version text NOT NULL CHECK (length(rule_version) BETWEEN 1 AND 64),
    status text NOT NULL CHECK (status IN ('draft', 'approved', 'superseded')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
    CHECK (effective_to IS NULL OR effective_to >= effective_from),
    CHECK (approved_by IS NULL OR approved_by <> created_by)
);

CREATE TABLE payroll.insurance_declaration (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    period_ym char(7) NOT NULL CHECK (period_ym ~ '^\d{4}-\d{2}$'),
    declaration_type text NOT NULL CHECK (declaration_type IN ('increase', 'decrease', 'monthly')),
    employee_external_ref text NOT NULL CHECK (length(employee_external_ref) BETWEEN 1 AND 64),
    masked_national_id text NOT NULL CHECK (length(masked_national_id) BETWEEN 1 AND 32),
    salary_basis numeric(28,8) NOT NULL CHECK (salary_basis >= 0),
    bhxh_amount numeric(28,8) NOT NULL CHECK (bhxh_amount >= 0),
    bhyt_amount numeric(28,8) NOT NULL CHECK (bhyt_amount >= 0),
    bhtn_amount numeric(28,8) NOT NULL CHECK (bhtn_amount >= 0),
    kpcd_amount numeric(28,8) NOT NULL CHECK (kpcd_amount >= 0),
    currency_code char(3) NOT NULL DEFAULT 'VND',
    policy_revision text NOT NULL CHECK (length(policy_revision) BETWEEN 1 AND 64),
    source_batch_hash text NOT NULL CHECK (length(source_batch_hash) BETWEEN 16 AND 128),
    status text NOT NULL CHECK (status IN ('draft', 'approved', 'exported')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    exported_by uuid NULL,
    journal_id uuid NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
    CHECK (approved_by IS NULL OR approved_by <> created_by)
);

-- BIA-01..02 Operational reports & role dashboards (company-scoped)
CREATE TABLE analytics.saved_report (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    code text NOT NULL CHECK (length(code) BETWEEN 1 AND 64),
    name text NOT NULL CHECK (length(name) BETWEEN 1 AND 200),
    source_module text NOT NULL CHECK (length(source_module) BETWEEN 1 AND 32),
    filter_json jsonb NOT NULL DEFAULT '{}'::jsonb,
    as_of_mode text NOT NULL CHECK (as_of_mode IN ('cutoff_date', 'fiscal_period')),
    schedule_cron text NULL,
    owner_user_id uuid NOT NULL,
    status text NOT NULL CHECK (status IN ('active', 'archived')),
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE analytics.dashboard_config (
    tenant_id uuid NOT NULL,
    company_id uuid NOT NULL,
    id uuid NOT NULL,
    role_code text NOT NULL CHECK (length(role_code) BETWEEN 1 AND 64),
    title text NOT NULL CHECK (length(title) BETWEEN 1 AND 200),
    widgets_json jsonb NOT NULL DEFAULT '[]'::jsonb,
    freshness_sla_seconds integer NOT NULL DEFAULT 300 CHECK (freshness_sla_seconds BETWEEN 10 AND 86400),
    status text NOT NULL CHECK (status IN ('active', 'archived')),
    updated_by uuid NOT NULL,
    updated_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, company_id, id),
    UNIQUE (tenant_id, company_id, role_code),
    FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

-- WEB-01..06/08..10/12 Public CMS & SEO governance (tenant-scoped site projection; isolated from private finance data)
CREATE TABLE web.cms_page (
    tenant_id uuid NOT NULL,
    id uuid NOT NULL,
    slug text NOT NULL CHECK (slug ~ '^/[a-z0-9/_-]*$'),
    locale text NOT NULL CHECK (locale IN ('vi', 'ja', 'zh-TW', 'ko', 'en')),
    page_kind text NOT NULL CHECK (page_kind IN ('product', 'module', 'industry', 'docs', 'release_note', 'trust')),
    title text NOT NULL CHECK (length(title) BETWEEN 1 AND 200),
    meta_description text NOT NULL CHECK (length(meta_description) BETWEEN 1 AND 320),
    canonical_url text NOT NULL CHECK (canonical_url ~ '^https?://'),
    og_image_url text NULL,
    body_markdown text NOT NULL,
    structured_data_json jsonb NULL,
    indexable boolean NOT NULL DEFAULT false,
    revision_no integer NOT NULL DEFAULT 1 CHECK (revision_no >= 1),
    status text NOT NULL CHECK (status IN ('draft', 'in_review', 'published', 'archived')),
    created_by uuid NOT NULL,
    approved_by uuid NULL,
    published_at timestamptz NULL,
    preview_token_hash text NULL,
    preview_expires_at timestamptz NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, id),
    UNIQUE (tenant_id, slug, locale, revision_no),
    FOREIGN KEY (tenant_id) REFERENCES platform.tenant (id),
    CHECK (status <> 'published' OR (approved_by IS NOT NULL AND approved_by <> created_by)),
    CHECK (status = 'published' OR indexable = false)
);

CREATE TABLE web.redirect_rule (
    tenant_id uuid NOT NULL,
    id uuid NOT NULL,
    source_path text NOT NULL CHECK (source_path ~ '^/[a-zA-Z0-9/_-]*$'),
    target_path text NULL CHECK (target_path IS NULL OR target_path ~ '^/[a-zA-Z0-9/_-]*$'),
    status_code integer NOT NULL CHECK (status_code IN (301, 302, 410)),
    is_active boolean NOT NULL DEFAULT true,
    created_by uuid NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, id),
    UNIQUE (tenant_id, source_path),
    FOREIGN KEY (tenant_id) REFERENCES platform.tenant (id),
    CHECK (status_code = 410 OR (target_path IS NOT NULL AND target_path <> source_path))
);

CREATE TABLE web.seo_governance (
    tenant_id uuid NOT NULL,
    id uuid NOT NULL,
    robots_txt text NOT NULL,
    private_route_prefixes text[] NOT NULL DEFAULT ARRAY['/t/', '/api/', '/bff/', '/login'],
    allowed_query_params text[] NOT NULL DEFAULT ARRAY['page', 'lang'],
    analytics_consent_required boolean NOT NULL DEFAULT true,
    cache_purged_at timestamptz NULL,
    updated_by uuid NOT NULL,
    updated_at timestamptz NOT NULL DEFAULT now(),
    row_version bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (tenant_id, id),
    UNIQUE (tenant_id),
    FOREIGN KEY (tenant_id) REFERENCES platform.tenant (id)
);

-- Enable + FORCE RLS explicitly on every S2 table (H1-06 static + PG17/18 runtime verified)
ALTER TABLE crm.lead ENABLE ROW LEVEL SECURITY;
ALTER TABLE crm.lead FORCE ROW LEVEL SECURITY;
CREATE POLICY p_company_scope ON crm.lead USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE crm.contact ENABLE ROW LEVEL SECURITY;
ALTER TABLE crm.contact FORCE ROW LEVEL SECURITY;
CREATE POLICY p_company_scope ON crm.contact USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE crm.opportunity ENABLE ROW LEVEL SECURITY;
ALTER TABLE crm.opportunity FORCE ROW LEVEL SECURITY;
CREATE POLICY p_company_scope ON crm.opportunity USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE crm.activity ENABLE ROW LEVEL SECURITY;
ALTER TABLE crm.activity FORCE ROW LEVEL SECURITY;
CREATE POLICY p_company_scope ON crm.activity USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE payroll.insurance_policy_param ENABLE ROW LEVEL SECURITY;
ALTER TABLE payroll.insurance_policy_param FORCE ROW LEVEL SECURITY;
CREATE POLICY p_company_scope ON payroll.insurance_policy_param USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE payroll.insurance_declaration ENABLE ROW LEVEL SECURITY;
ALTER TABLE payroll.insurance_declaration FORCE ROW LEVEL SECURITY;
CREATE POLICY p_company_scope ON payroll.insurance_declaration USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE analytics.saved_report ENABLE ROW LEVEL SECURITY;
ALTER TABLE analytics.saved_report FORCE ROW LEVEL SECURITY;
CREATE POLICY p_company_scope ON analytics.saved_report USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE analytics.dashboard_config ENABLE ROW LEVEL SECURITY;
ALTER TABLE analytics.dashboard_config FORCE ROW LEVEL SECURITY;
CREATE POLICY p_company_scope ON analytics.dashboard_config USING (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())) WITH CHECK (tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids()));

ALTER TABLE web.cms_page ENABLE ROW LEVEL SECURITY;
ALTER TABLE web.cms_page FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_scope ON web.cms_page USING (tenant_id = platform.current_tenant_id()) WITH CHECK (tenant_id = platform.current_tenant_id());

ALTER TABLE web.redirect_rule ENABLE ROW LEVEL SECURITY;
ALTER TABLE web.redirect_rule FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_scope ON web.redirect_rule USING (tenant_id = platform.current_tenant_id()) WITH CHECK (tenant_id = platform.current_tenant_id());

ALTER TABLE web.seo_governance ENABLE ROW LEVEL SECURITY;
ALTER TABLE web.seo_governance FORCE ROW LEVEL SECURITY;
CREATE POLICY p_tenant_scope ON web.seo_governance USING (tenant_id = platform.current_tenant_id()) WITH CHECK (tenant_id = platform.current_tenant_id());

GRANT SELECT, INSERT, UPDATE ON
    crm.lead, crm.contact, crm.opportunity, crm.activity,
    payroll.insurance_policy_param, payroll.insurance_declaration,
    analytics.saved_report, analytics.dashboard_config,
    web.cms_page, web.redirect_rule, web.seo_governance
TO erp_app, erp_worker;

GRANT SELECT ON
    crm.lead, crm.contact, crm.opportunity, crm.activity,
    payroll.insurance_policy_param, payroll.insurance_declaration,
    analytics.saved_report, analytics.dashboard_config,
    web.cms_page, web.redirect_rule, web.seo_governance
TO erp_report;
