-- capability: IAM-04, IAM-05, IAM-06, GRC-02
-- adr: ADR-015
-- V0014: lát S1 ABAC data scope (branch/warehouse/own), field masking policy, cấu hình SoD SOD-01..16 và ngoại lệ CB (GRC-02).

CREATE TABLE identity.data_scope_grant (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  membership_id uuid NOT NULL,
  scope_kind text NOT NULL,
  org_unit_id uuid,
  warehouse_id uuid,
  state text NOT NULL DEFAULT 'active',
  granted_by uuid NOT NULL REFERENCES identity.user_account (id),
  reason text NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  revoked_by uuid REFERENCES identity.user_account (id),
  revoked_at timestamptz,
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT data_scope_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT data_scope_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT data_scope_membership_fk FOREIGN KEY (tenant_id, membership_id) REFERENCES identity.membership (tenant_id, id),
  CONSTRAINT data_scope_org_fk FOREIGN KEY (tenant_id, company_id, org_unit_id) REFERENCES platform.org_unit (tenant_id, company_id, id),
  CONSTRAINT data_scope_wh_fk FOREIGN KEY (tenant_id, company_id, warehouse_id) REFERENCES platform.warehouse (tenant_id, company_id, id),
  CONSTRAINT data_scope_kind_ck CHECK (scope_kind IN ('branch', 'warehouse', 'own')),
  CONSTRAINT data_scope_target_ck CHECK (
    (scope_kind = 'branch' AND org_unit_id IS NOT NULL AND warehouse_id IS NULL) OR
    (scope_kind = 'warehouse' AND warehouse_id IS NOT NULL AND org_unit_id IS NULL) OR
    (scope_kind = 'own' AND org_unit_id IS NULL AND warehouse_id IS NULL)),
  CONSTRAINT data_scope_state_ck CHECK (state IN ('active', 'revoked')),
  CONSTRAINT data_scope_reason_ck CHECK (length(btrim(reason)) BETWEEN 1 AND 500)
);
CREATE UNIQUE INDEX data_scope_branch_uq ON identity.data_scope_grant (tenant_id, company_id, membership_id, org_unit_id) WHERE state = 'active' AND scope_kind = 'branch';
CREATE UNIQUE INDEX data_scope_wh_uq ON identity.data_scope_grant (tenant_id, company_id, membership_id, warehouse_id) WHERE state = 'active' AND scope_kind = 'warehouse';
CREATE UNIQUE INDEX data_scope_own_uq ON identity.data_scope_grant (tenant_id, company_id, membership_id) WHERE state = 'active' AND scope_kind = 'own';

CREATE TABLE identity.field_masking_policy (
  tenant_id uuid NOT NULL REFERENCES platform.tenant (id),
  field_key text NOT NULL,
  classification text NOT NULL,
  mask_strategy text NOT NULL,
  unmask_permission_key text NOT NULL,
  mandatory boolean NOT NULL DEFAULT true,
  updated_by uuid NOT NULL REFERENCES identity.user_account (id),
  reason text NOT NULL,
  updated_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT field_masking_pk PRIMARY KEY (tenant_id, field_key),
  CONSTRAINT field_masking_class_ck CHECK (classification IN ('salary', 'bank_account', 'national_id', 'tax_id', 'pii_contact')),
  CONSTRAINT field_masking_strat_ck CHECK (mask_strategy IN ('full', 'last4', 'email_partial')),
  CONSTRAINT field_masking_perm_ck CHECK (unmask_permission_key ~ '^[a-z0-9_]+(\.[a-z0-9_]+){2,}$'),
  CONSTRAINT field_masking_reason_ck CHECK (length(btrim(reason)) BETWEEN 1 AND 500)
);

CREATE TABLE identity.sod_rule_config (
  tenant_id uuid NOT NULL REFERENCES platform.tenant (id),
  rule_id text NOT NULL,
  enforcement text NOT NULL,
  enabled boolean NOT NULL DEFAULT true,
  updated_by uuid NOT NULL REFERENCES identity.user_account (id),
  reason text NOT NULL,
  updated_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT sod_rule_config_pk PRIMARY KEY (tenant_id, rule_id),
  CONSTRAINT sod_rule_id_ck CHECK (rule_id ~ '^SOD-(0[1-9]|1[0-6])$'),
  CONSTRAINT sod_rule_enf_ck CHECK (enforcement IN ('block', 'warn')),
  CONSTRAINT sod_rule_cc_guard_ck CHECK (
    rule_id IN ('SOD-02', 'SOD-11', 'SOD-14', 'SOD-16') OR (enabled = true AND enforcement = 'block')),
  CONSTRAINT sod_rule_reason_ck CHECK (length(btrim(reason)) BETWEEN 1 AND 500)
);

CREATE TABLE identity.sod_exception (
  tenant_id uuid NOT NULL REFERENCES platform.tenant (id),
  id uuid NOT NULL,
  rule_id text NOT NULL,
  membership_id uuid NOT NULL,
  scope_company_id uuid,
  compensating_control text NOT NULL,
  reason text NOT NULL,
  effective_from timestamptz NOT NULL,
  expires_at timestamptz NOT NULL,
  status text NOT NULL DEFAULT 'pending_approval',
  requested_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  approved_at timestamptz,
  revoked_by uuid REFERENCES identity.user_account (id),
  revoked_at timestamptz,
  revoked_reason text,
  checksum text NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT sod_exception_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT sod_exception_membership_fk FOREIGN KEY (tenant_id, membership_id) REFERENCES identity.membership (tenant_id, id),
  CONSTRAINT sod_exception_company_fk FOREIGN KEY (tenant_id, scope_company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT sod_exception_cb_only_ck CHECK (rule_id IN ('SOD-02', 'SOD-11', 'SOD-14', 'SOD-16')),
  CONSTRAINT sod_exception_window_ck CHECK (expires_at > effective_from AND expires_at <= effective_from + interval '90 days'),
  CONSTRAINT sod_exception_status_ck CHECK (status IN ('pending_approval', 'approved', 'revoked')),
  CONSTRAINT sod_exception_approval_ck CHECK (status <> 'approved' OR (approved_by IS NOT NULL AND approved_at IS NOT NULL AND approved_by <> requested_by)),
  CONSTRAINT sod_exception_text_ck CHECK (length(btrim(compensating_control)) BETWEEN 1 AND 500 AND length(btrim(reason)) BETWEEN 1 AND 500)
);
CREATE INDEX sod_exception_tenant_page_ix ON identity.sod_exception (tenant_id, id);

ALTER TABLE identity.data_scope_grant ENABLE ROW LEVEL SECURITY;
ALTER TABLE identity.data_scope_grant FORCE ROW LEVEL SECURITY;
CREATE POLICY data_scope_company_isolation ON identity.data_scope_grant
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE identity.field_masking_policy ENABLE ROW LEVEL SECURITY;
ALTER TABLE identity.field_masking_policy FORCE ROW LEVEL SECURITY;
CREATE POLICY field_masking_read ON identity.field_masking_policy FOR SELECT USING (platform.tenant_visible(tenant_id));
CREATE POLICY field_masking_insert ON identity.field_masking_policy FOR INSERT
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);
CREATE POLICY field_masking_update ON identity.field_masking_policy FOR UPDATE
  USING (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0)
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);

ALTER TABLE identity.sod_rule_config ENABLE ROW LEVEL SECURITY;
ALTER TABLE identity.sod_rule_config FORCE ROW LEVEL SECURITY;
CREATE POLICY sod_rule_read ON identity.sod_rule_config FOR SELECT USING (platform.tenant_visible(tenant_id));
CREATE POLICY sod_rule_insert ON identity.sod_rule_config FOR INSERT
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);
CREATE POLICY sod_rule_update ON identity.sod_rule_config FOR UPDATE
  USING (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0)
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);

ALTER TABLE identity.sod_exception ENABLE ROW LEVEL SECURITY;
ALTER TABLE identity.sod_exception FORCE ROW LEVEL SECURITY;
CREATE POLICY sod_exception_read ON identity.sod_exception FOR SELECT USING (platform.tenant_visible(tenant_id));
CREATE POLICY sod_exception_insert ON identity.sod_exception FOR INSERT
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);
CREATE POLICY sod_exception_update ON identity.sod_exception FOR UPDATE
  USING (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0)
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);

CREATE FUNCTION identity.guard_sod_exception() RETURNS trigger LANGUAGE plpgsql SET search_path = pg_catalog AS $$
BEGIN
  IF TG_OP = 'INSERT' THEN
    IF NEW.status <> 'pending_approval' OR NEW.approved_by IS NOT NULL OR NEW.approved_at IS NOT NULL OR
       NEW.requested_by::text IS DISTINCT FROM platform.current_principal() THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'grc.sod_exception.initial_state_invalid';
    END IF;
    RETURN NEW;
  END IF;
  IF ROW(NEW.tenant_id, NEW.id, NEW.rule_id, NEW.membership_id, NEW.scope_company_id, NEW.compensating_control,
      NEW.reason, NEW.effective_from, NEW.expires_at, NEW.requested_by, NEW.checksum, NEW.created_at)
    IS DISTINCT FROM ROW(OLD.tenant_id, OLD.id, OLD.rule_id, OLD.membership_id, OLD.scope_company_id, OLD.compensating_control,
      OLD.reason, OLD.effective_from, OLD.expires_at, OLD.requested_by, OLD.checksum, OLD.created_at) THEN
    RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'grc.sod_exception.immutable';
  END IF;
  IF OLD.status = 'pending_approval' AND NEW.status = 'approved' THEN
    IF NEW.approved_by IS NULL OR NEW.approved_at IS NULL OR NEW.approved_by = NEW.requested_by OR
       NEW.approved_by::text IS DISTINCT FROM platform.current_principal() THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'grc.sod_exception.independent_required';
    END IF;
  ELSIF OLD.status IN ('pending_approval', 'approved') AND NEW.status = 'revoked' THEN
    IF NEW.revoked_by IS NULL OR NEW.revoked_at IS NULL OR NEW.revoked_by::text IS DISTINCT FROM platform.current_principal() THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'grc.sod_exception.revocation_invalid';
    END IF;
  ELSE
    RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'grc.sod_exception.state_conflict';
  END IF;
  NEW.row_version := OLD.row_version + 1;
  RETURN NEW;
END $$;
REVOKE ALL ON FUNCTION identity.guard_sod_exception() FROM PUBLIC;
CREATE TRIGGER iam_sod_exception_guard BEFORE INSERT OR UPDATE ON identity.sod_exception
  FOR EACH ROW EXECUTE FUNCTION identity.guard_sod_exception();

GRANT SELECT, INSERT, UPDATE ON identity.data_scope_grant, identity.field_masking_policy,
  identity.sod_rule_config, identity.sod_exception TO erp_app;
