-- capability: IAM-01, CFG-01, CFG-07
-- adr: ADR-015, ADR-016
-- V0012: tenant auth policy (MFA/step-up/session lifetimes + maker/checker cho nới lỏng),
-- trạng thái MFA/step-up trên auth_session và chống replay IdP backchannel logout.

ALTER TABLE identity.auth_session
  ADD COLUMN idp_sid text,
  ADD COLUMN auth_time timestamptz,
  ADD COLUMN mfa_verified boolean NOT NULL DEFAULT false,
  ADD COLUMN mfa_verified_at timestamptz,
  ADD COLUMN revoked_reason text;
ALTER TABLE identity.auth_session
  ADD CONSTRAINT auth_session_mfa_ck CHECK ((NOT mfa_verified AND mfa_verified_at IS NULL) OR (mfa_verified AND mfa_verified_at IS NOT NULL));
CREATE INDEX auth_session_idp_sid_ix ON identity.auth_session (cell_id, idp_sid) WHERE idp_sid IS NOT NULL AND revoked_at IS NULL;

-- Tenant-shared auth policy: 1 dòng/tenant; guardrail cố định bắt buộc MFA cho admin/finance.
CREATE TABLE identity.auth_policy (
  tenant_id uuid PRIMARY KEY REFERENCES platform.tenant (id),
  require_mfa_admin_finance boolean NOT NULL DEFAULT true,
  require_mfa_all_users boolean NOT NULL DEFAULT false,
  step_up_max_age_minutes bigint NOT NULL DEFAULT 15,
  session_idle_minutes bigint NOT NULL DEFAULT 30,
  session_absolute_hours bigint NOT NULL DEFAULT 10,
  policy_version bigint NOT NULL DEFAULT 0,
  last_revision bigint NOT NULL DEFAULT 0,
  updated_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT auth_policy_guardrail_ck CHECK (require_mfa_admin_finance = true),
  CONSTRAINT auth_policy_bounds_ck CHECK (
    step_up_max_age_minutes BETWEEN 1 AND 30 AND
    session_idle_minutes BETWEEN 5 AND 240 AND
    session_absolute_hours BETWEEN 1 AND 24 AND
    session_idle_minutes <= session_absolute_hours * 60)
);

CREATE TABLE identity.auth_policy_revision (
  tenant_id uuid NOT NULL REFERENCES platform.tenant (id),
  id uuid NOT NULL,
  revision bigint NOT NULL,
  base_policy_version bigint NOT NULL,
  require_mfa_admin_finance boolean NOT NULL DEFAULT true,
  require_mfa_all_users boolean NOT NULL,
  step_up_max_age_minutes bigint NOT NULL,
  session_idle_minutes bigint NOT NULL,
  session_absolute_hours bigint NOT NULL,
  requires_approval boolean NOT NULL,
  status text NOT NULL,
  proposed_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  approved_at timestamptz,
  checksum text NOT NULL,
  reason text NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  CONSTRAINT auth_policy_revision_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT auth_policy_revision_num_uq UNIQUE (tenant_id, revision),
  CONSTRAINT auth_policy_revision_guardrail_ck CHECK (require_mfa_admin_finance = true),
  CONSTRAINT auth_policy_revision_bounds_ck CHECK (
    revision > base_policy_version AND base_policy_version >= 0 AND
    step_up_max_age_minutes BETWEEN 1 AND 30 AND
    session_idle_minutes BETWEEN 5 AND 240 AND
    session_absolute_hours BETWEEN 1 AND 24 AND
    session_idle_minutes <= session_absolute_hours * 60),
  CONSTRAINT auth_policy_revision_status_ck CHECK (status IN ('pending_approval', 'active', 'superseded')),
  CONSTRAINT auth_policy_revision_reason_ck CHECK (length(btrim(reason)) BETWEEN 1 AND 500),
  CONSTRAINT auth_policy_revision_approval_ck CHECK (NOT requires_approval OR status <> 'active' OR
    (approved_by IS NOT NULL AND approved_at IS NOT NULL AND approved_by <> proposed_by))
);
-- scope: control-plane (chống replay JTI OIDC Back-Channel Logout 1.0 trong cell; không lưu JWT/PII).
CREATE TABLE identity.backchannel_logout_jti (
  issuer text NOT NULL,
  jti text NOT NULL,
  cell_id text NOT NULL,
  expires_at timestamptz NOT NULL,
  received_at timestamptz NOT NULL DEFAULT clock_timestamp(),
  CONSTRAINT backchannel_logout_jti_pk PRIMARY KEY (issuer, jti),
  CONSTRAINT backchannel_logout_jti_ck CHECK (length(btrim(issuer)) BETWEEN 1 AND 500 AND length(btrim(jti)) BETWEEN 1 AND 256)
);
-- scope: control-plane (nhật ký bảo mật cho step-up và IdP backchannel logout trong cell; không chứa JWT/secret).
CREATE TABLE identity.auth_security_event (
  id uuid PRIMARY KEY,
  cell_id text NOT NULL,
  session_id uuid,
  user_id uuid REFERENCES identity.user_account (id),
  event_type text NOT NULL CHECK (event_type IN ('step_up_verified', 'idp_backchannel_logout', 'idp_user_disabled')),
  affected_sessions bigint NOT NULL DEFAULT 1,
  created_at timestamptz NOT NULL DEFAULT clock_timestamp()
);

ALTER TABLE identity.auth_policy ENABLE ROW LEVEL SECURITY;
ALTER TABLE identity.auth_policy FORCE ROW LEVEL SECURITY;
CREATE POLICY auth_policy_read ON identity.auth_policy FOR SELECT USING (platform.tenant_visible(tenant_id));
CREATE POLICY auth_policy_insert ON identity.auth_policy FOR INSERT
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);
CREATE POLICY auth_policy_update ON identity.auth_policy FOR UPDATE
  USING (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0)
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);

ALTER TABLE identity.auth_policy_revision ENABLE ROW LEVEL SECURITY;
ALTER TABLE identity.auth_policy_revision FORCE ROW LEVEL SECURITY;
CREATE POLICY auth_policy_rev_read ON identity.auth_policy_revision FOR SELECT USING (platform.tenant_visible(tenant_id));
CREATE POLICY auth_policy_rev_insert ON identity.auth_policy_revision FOR INSERT
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);
CREATE POLICY auth_policy_rev_update ON identity.auth_policy_revision FOR UPDATE
  USING (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0)
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);

ALTER TABLE identity.backchannel_logout_jti ENABLE ROW LEVEL SECURITY;
ALTER TABLE identity.backchannel_logout_jti FORCE ROW LEVEL SECURITY;
CREATE POLICY backchannel_jti_bff ON identity.backchannel_logout_jti FOR ALL USING (
  platform.current_tenant_id() IS NULL AND platform.current_principal() = 'bff' AND cell_id = nullif(current_setting('erp.cell_id', true), ''))
  WITH CHECK (platform.current_tenant_id() IS NULL AND platform.current_principal() = 'bff' AND cell_id = nullif(current_setting('erp.cell_id', true), ''));

ALTER TABLE identity.auth_security_event ENABLE ROW LEVEL SECURITY;
ALTER TABLE identity.auth_security_event FORCE ROW LEVEL SECURITY;
CREATE POLICY auth_security_event_read ON identity.auth_security_event FOR SELECT USING (
  platform.current_tenant_id() IS NULL AND platform.current_principal() = 'bff' AND cell_id = nullif(current_setting('erp.cell_id', true), ''));
CREATE POLICY auth_security_event_insert ON identity.auth_security_event FOR INSERT WITH CHECK (
  platform.current_tenant_id() IS NULL AND platform.current_principal() = 'bff' AND cell_id = nullif(current_setting('erp.cell_id', true), ''));

CREATE OR REPLACE FUNCTION identity.guard_auth_session() RETURNS trigger LANGUAGE plpgsql SET search_path = pg_catalog AS $$
BEGIN
  IF ROW(NEW.id, NEW.user_id, NEW.cell_id, NEW.secret_hash, NEW.created_at, NEW.idle_minutes, NEW.absolute_expires_at, NEW.idp_sid)
    IS DISTINCT FROM ROW(OLD.id, OLD.user_id, OLD.cell_id, OLD.secret_hash, OLD.created_at, OLD.idle_minutes, OLD.absolute_expires_at, OLD.idp_sid) OR
    OLD.revoked_at IS NOT NULL OR NEW.last_seen_at < OLD.last_seen_at OR NEW.idle_expires_at < OLD.idle_expires_at OR
    (OLD.mfa_verified AND NOT NEW.mfa_verified) OR
    (OLD.mfa_verified_at IS NOT NULL AND (NEW.mfa_verified_at IS NULL OR NEW.mfa_verified_at < OLD.mfa_verified_at)) OR
    (OLD.auth_time IS NOT NULL AND (NEW.auth_time IS NULL OR NEW.auth_time < OLD.auth_time)) THEN
    RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'iam.session.immutable';
  END IF;
  IF NEW.revoked_at IS NULL AND (OLD.idle_expires_at <= clock_timestamp() OR OLD.absolute_expires_at <= clock_timestamp()) THEN
    RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'iam.session.expired';
  END IF;
  RETURN NEW;
END $$;

CREATE FUNCTION identity.guard_auth_policy_revision() RETURNS trigger LANGUAGE plpgsql SET search_path = pg_catalog AS $$
BEGIN
  IF TG_OP = 'INSERT' THEN
    IF NEW.approved_by IS NOT NULL OR NEW.approved_at IS NOT NULL OR
       (NEW.requires_approval AND NEW.status <> 'pending_approval') OR
       (NOT NEW.requires_approval AND NEW.status <> 'active') OR
       NEW.proposed_by::text IS DISTINCT FROM platform.current_principal() THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.auth_policy.initial_state_invalid';
    END IF;
    RETURN NEW;
  END IF;
  IF ROW(NEW.tenant_id, NEW.id, NEW.revision, NEW.base_policy_version, NEW.require_mfa_admin_finance, NEW.require_mfa_all_users,
      NEW.step_up_max_age_minutes, NEW.session_idle_minutes, NEW.session_absolute_hours, NEW.requires_approval,
      NEW.proposed_by, NEW.checksum, NEW.reason, NEW.created_at)
    IS DISTINCT FROM ROW(OLD.tenant_id, OLD.id, OLD.revision, OLD.base_policy_version, OLD.require_mfa_admin_finance, OLD.require_mfa_all_users,
      OLD.step_up_max_age_minutes, OLD.session_idle_minutes, OLD.session_absolute_hours, OLD.requires_approval,
      OLD.proposed_by, OLD.checksum, OLD.reason, OLD.created_at) THEN
    RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.auth_policy.revision_immutable';
  END IF;
  IF OLD.status = 'pending_approval' AND NEW.status = 'active' THEN
    IF NEW.approved_by IS NULL OR NEW.approved_at IS NULL OR NEW.approved_by = NEW.proposed_by OR
       NEW.approved_by::text IS DISTINCT FROM platform.current_principal() THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.approval.independent_required';
    END IF;
  ELSIF OLD.status IN ('active', 'pending_approval') AND NEW.status = 'superseded' THEN
    IF ROW(NEW.approved_by, NEW.approved_at) IS DISTINCT FROM ROW(OLD.approved_by, OLD.approved_at) THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.auth_policy.approval_immutable';
    END IF;
  ELSE
    RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'iam.auth_policy.state_conflict';
  END IF;
  RETURN NEW;
END $$;
REVOKE ALL ON FUNCTION identity.guard_auth_policy_revision() FROM PUBLIC;
CREATE TRIGGER iam_auth_policy_revision_guard BEFORE INSERT OR UPDATE ON identity.auth_policy_revision
  FOR EACH ROW EXECUTE FUNCTION identity.guard_auth_policy_revision();

GRANT SELECT, INSERT, UPDATE ON identity.auth_policy, identity.auth_policy_revision, identity.backchannel_logout_jti TO erp_app;
GRANT SELECT, INSERT ON identity.auth_security_event TO erp_app;
