-- capability: FND-01, FND-02, FND-03, FND-05, IAM-01, IAM-02, IAM-03, MDM-04
-- V0003: control plane (tenant, placement, user, permission catalog, currency) + tenant-shared tenancy/IAM.
-- Phân loại scope: control-plane (không tenant_id, không chứa dữ liệu nghiệp vụ tenant) | tenant-shared (tenant_id, RLS tenant)
-- | company-scoped (tenant_id + company_id NOT NULL, RLS company). FK giữ tenant/company trong khóa tham chiếu.

CREATE TABLE platform.tenant (
  id uuid PRIMARY KEY,
  code text NOT NULL,
  name text NOT NULL,
  state text NOT NULL DEFAULT 'provisioning',
  plan_id text NOT NULL,
  home_region text NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT tenant_code_uq UNIQUE (code),
  CONSTRAINT tenant_state_ck CHECK (state IN ('provisioning', 'active', 'suspended', 'offboarding', 'closed')),
  CONSTRAINT tenant_code_len_ck CHECK (char_length(code) BETWEEN 2 AND 64)
);

-- Placement: tenant → cell (một writer/home cell, ADR-003). Worker lấy tenant cần phục vụ từ bảng này.
CREATE TABLE platform.tenant_placement (
  tenant_id uuid PRIMARY KEY REFERENCES platform.tenant (id),
  cell_id text NOT NULL,
  home_region text NOT NULL,
  routing_version bigint NOT NULL DEFAULT 1,
  schema_version text NOT NULL,
  state text NOT NULL DEFAULT 'active',
  updated_at timestamptz NOT NULL DEFAULT now(),
  CONSTRAINT tenant_placement_state_ck CHECK (state IN ('active', 'fenced', 'moving'))
);
CREATE INDEX tenant_placement_cell_ix ON platform.tenant_placement (cell_id, state);
-- scope: control-plane (ISO 4217, minor unit theo chuẩn; không phải dữ liệu tenant)
CREATE TABLE platform.currency (
  code text PRIMARY KEY,
  minor_unit bigint NOT NULL,
  name text NOT NULL,
  active boolean NOT NULL DEFAULT true,
  CONSTRAINT currency_code_ck CHECK (code ~ '^[A-Z]{3}$'),
  CONSTRAINT currency_minor_unit_ck CHECK (minor_unit BETWEEN 0 AND 8)
);
INSERT INTO platform.currency (code, minor_unit, name) VALUES
  ('VND', 0, 'Đồng Việt Nam'),
  ('USD', 2, 'US Dollar'),
  ('EUR', 2, 'Euro'),
  ('JPY', 0, 'Yen'),
  ('CNY', 2, 'Yuan Renminbi'),
  ('KRW', 0, 'Won'),
  ('SGD', 2, 'Singapore Dollar')
ON CONFLICT (code) DO NOTHING;

-- Tenant-shared: danh sách pháp nhân của tenant. Bản thân company không có company_id (id là khóa company).
CREATE TABLE platform.company (
  tenant_id uuid NOT NULL REFERENCES platform.tenant (id),
  id uuid NOT NULL,
  code text NOT NULL,
  legal_name text NOT NULL,
  tax_registration text,
  country_code text NOT NULL,
  functional_currency text NOT NULL REFERENCES platform.currency (code),
  timezone text NOT NULL DEFAULT 'Asia/Ho_Chi_Minh',
  state text NOT NULL DEFAULT 'active',
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT company_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT company_code_uq UNIQUE (tenant_id, code),
  CONSTRAINT company_state_ck CHECK (state IN ('active', 'restricted', 'closed')),
  CONSTRAINT company_country_ck CHECK (country_code ~ '^[A-Z]{2}$')
);

CREATE TABLE platform.branch (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  code text NOT NULL,
  name text NOT NULL,
  tax_registration text,
  state text NOT NULL DEFAULT 'active',
  effective_from date NOT NULL,
  effective_to date,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT branch_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT branch_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT branch_code_uq UNIQUE (tenant_id, company_id, code),
  CONSTRAINT branch_state_ck CHECK (state IN ('active', 'inactive')),
  CONSTRAINT branch_effective_ck CHECK (effective_to IS NULL OR effective_to >= effective_from)
);
-- scope: control-plane (danh tính IdP; membership/quyền nằm trong tenant). Không lưu password/token.
CREATE TABLE identity.user_account (
  id uuid PRIMARY KEY,
  issuer text NOT NULL,
  subject text NOT NULL,
  display_name text NOT NULL,
  state text NOT NULL DEFAULT 'active',
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  CONSTRAINT user_account_subject_uq UNIQUE (issuer, subject),
  CONSTRAINT user_account_state_ck CHECK (state IN ('active', 'locked', 'deleted'))
);
-- scope: control-plane (global directory user → tenant để liệt kê context; quyền vẫn kiểm trong tenant)
CREATE TABLE identity.membership_directory (
  user_id uuid NOT NULL REFERENCES identity.user_account (id),
  tenant_id uuid NOT NULL REFERENCES platform.tenant (id),
  state text NOT NULL DEFAULT 'active',
  updated_at timestamptz NOT NULL DEFAULT now(),
  CONSTRAINT membership_directory_pk PRIMARY KEY (user_id, tenant_id),
  CONSTRAINT membership_directory_state_ck CHECK (state IN ('active', 'ended'))
);
-- scope: control-plane (registry permission key do code đăng ký; deny-by-default với key không có ở đây)
CREATE TABLE identity.permission (
  key text PRIMARY KEY,
  module text NOT NULL,
  capability_id text NOT NULL,
  description text NOT NULL,
  sensitive boolean NOT NULL DEFAULT false,
  CONSTRAINT permission_key_ck CHECK (key ~ '^[a-z0-9_]+(\.[a-z0-9_]+){2,}$'),
  CONSTRAINT permission_capability_ck CHECK (capability_id ~ '^[A-Z]{2,5}-[0-9]{2}$')
);

CREATE TABLE identity.membership (
  tenant_id uuid NOT NULL REFERENCES platform.tenant (id),
  id uuid NOT NULL,
  user_id uuid NOT NULL REFERENCES identity.user_account (id),
  state text NOT NULL DEFAULT 'invited',
  effective_from timestamptz NOT NULL,
  effective_to timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT membership_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT membership_user_uq UNIQUE (tenant_id, user_id),
  CONSTRAINT membership_state_ck CHECK (state IN ('invited', 'active', 'locked', 'ended')),
  CONSTRAINT membership_effective_ck CHECK (effective_to IS NULL OR effective_to > effective_from)
);

CREATE TABLE identity.role (
  tenant_id uuid NOT NULL REFERENCES platform.tenant (id),
  id uuid NOT NULL,
  code text NOT NULL,
  name text NOT NULL,
  policy_version bigint NOT NULL DEFAULT 1,
  state text NOT NULL DEFAULT 'active',
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT role_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT role_code_uq UNIQUE (tenant_id, code),
  CONSTRAINT role_state_ck CHECK (state IN ('active', 'retired'))
);

-- Grant tường minh theo key (không wildcard runtime).
CREATE TABLE identity.role_permission (
  tenant_id uuid NOT NULL,
  role_id uuid NOT NULL,
  permission_key text NOT NULL REFERENCES identity.permission (key),
  created_at timestamptz NOT NULL DEFAULT now(),
  CONSTRAINT role_permission_pk PRIMARY KEY (tenant_id, role_id, permission_key),
  CONSTRAINT role_permission_role_fk FOREIGN KEY (tenant_id, role_id) REFERENCES identity.role (tenant_id, id)
);

-- Tenant-shared IAM: scope_company_id là tham chiếu phạm vi grant (NULL khi scope_type = tenant), không phải cột phân loại.
CREATE TABLE identity.role_assignment (
  tenant_id uuid NOT NULL,
  id uuid NOT NULL,
  membership_id uuid NOT NULL,
  role_id uuid NOT NULL,
  scope_type text NOT NULL,
  scope_company_id uuid,
  state text NOT NULL DEFAULT 'active',
  effective_from timestamptz NOT NULL,
  effective_to timestamptz,
  granted_by uuid NOT NULL,
  approved_by uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT role_assignment_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT role_assignment_membership_fk FOREIGN KEY (tenant_id, membership_id) REFERENCES identity.membership (tenant_id, id),
  CONSTRAINT role_assignment_role_fk FOREIGN KEY (tenant_id, role_id) REFERENCES identity.role (tenant_id, id),
  CONSTRAINT role_assignment_company_fk FOREIGN KEY (tenant_id, scope_company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT role_assignment_scope_ck CHECK (
    (scope_type = 'tenant' AND scope_company_id IS NULL) OR (scope_type = 'company' AND scope_company_id IS NOT NULL)),
  CONSTRAINT role_assignment_state_ck CHECK (state IN ('pending_approval', 'active', 'revoked', 'expired')),
  CONSTRAINT role_assignment_effective_ck CHECK (effective_to IS NULL OR effective_to > effective_from)
);
CREATE INDEX role_assignment_membership_ix ON identity.role_assignment (tenant_id, membership_id, state);

ALTER TABLE platform.company ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.company FORCE ROW LEVEL SECURITY;
CREATE POLICY company_tenant_isolation ON platform.company
  USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE platform.branch ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.branch FORCE ROW LEVEL SECURITY;
CREATE POLICY branch_company_isolation ON platform.branch
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE identity.membership ENABLE ROW LEVEL SECURITY;
ALTER TABLE identity.membership FORCE ROW LEVEL SECURITY;
CREATE POLICY membership_tenant_isolation ON identity.membership
  USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE identity.role ENABLE ROW LEVEL SECURITY;
ALTER TABLE identity.role FORCE ROW LEVEL SECURITY;
CREATE POLICY role_tenant_isolation ON identity.role
  USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE identity.role_permission ENABLE ROW LEVEL SECURITY;
ALTER TABLE identity.role_permission FORCE ROW LEVEL SECURITY;
CREATE POLICY role_permission_tenant_isolation ON identity.role_permission
  USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE identity.role_assignment ENABLE ROW LEVEL SECURITY;
ALTER TABLE identity.role_assignment FORCE ROW LEVEL SECURITY;
CREATE POLICY role_assignment_tenant_isolation ON identity.role_assignment
  USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

-- Control-plane: app chỉ đọc; ghi qua provisioning/IAM service (WP-01) bằng role riêng.
GRANT SELECT ON platform.tenant, platform.tenant_placement, platform.currency, identity.user_account,
  identity.membership_directory, identity.permission TO erp_app;
GRANT INSERT, UPDATE ON identity.user_account TO erp_app;
GRANT SELECT, INSERT, UPDATE ON platform.company, platform.branch, identity.membership, identity.role,
  identity.role_assignment TO erp_app;
GRANT SELECT, INSERT, DELETE ON identity.role_permission TO erp_app;
GRANT SELECT ON platform.company, platform.branch, platform.currency TO erp_report;
