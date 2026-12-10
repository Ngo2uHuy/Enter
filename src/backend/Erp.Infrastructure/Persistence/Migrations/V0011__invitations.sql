-- capability: IAM-02, IAM-03, IAM-06, FND-05
-- adr: ADR-015, ADR-016
-- V0011: vòng đời lời mời thành viên (expiry, single-use token hash, ràng buộc người nhận, SoD/SOD-15 initial role)
-- và đường khôi phục membership sạch (không làm sống lại grant đã thu hồi). Không tạo user/invitation/grant trong migration.

ALTER TABLE identity.user_account
  ADD COLUMN email text;
ALTER TABLE identity.user_account
  ADD CONSTRAINT user_account_email_ck CHECK (email IS NULL OR (length(email) BETWEEN 3 AND 254 AND email = lower(btrim(email)) AND position('@' IN email) > 1));
CREATE INDEX user_account_email_ix ON identity.user_account (email) WHERE email IS NOT NULL;

ALTER TABLE identity.membership
  ADD COLUMN last_invitation_id uuid;

-- Tenant-shared invitation: chỉ lưu SHA-256 token_hash (không lưu plaintext token).
CREATE TABLE identity.invitation (
  tenant_id uuid NOT NULL REFERENCES platform.tenant (id),
  id uuid NOT NULL,
  token_hash text NOT NULL,
  recipient_email text NOT NULL,
  recipient_display_name text,
  target_user_id uuid REFERENCES identity.user_account (id),
  initial_role_id uuid,
  initial_role_policy_version bigint,
  initial_scope_type text,
  initial_company_id uuid,
  initial_requires_approval boolean NOT NULL DEFAULT false,
  effective_from timestamptz NOT NULL,
  effective_to timestamptz,
  expires_at timestamptz NOT NULL,
  status text NOT NULL DEFAULT 'pending',
  invited_by uuid NOT NULL REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  accepted_by uuid REFERENCES identity.user_account (id),
  accepted_at timestamptz,
  membership_id uuid,
  revoked_by uuid REFERENCES identity.user_account (id),
  revoked_at timestamptz,
  revoked_reason text,
  checksum text NOT NULL,
  reason text NOT NULL,
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT invitation_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT invitation_token_hash_uq UNIQUE (tenant_id, token_hash),
  CONSTRAINT invitation_token_hash_ck CHECK (token_hash ~ '^[0-9a-f]{64}$'),
  CONSTRAINT invitation_email_ck CHECK (length(recipient_email) BETWEEN 3 AND 254 AND recipient_email = lower(btrim(recipient_email)) AND position('@' IN recipient_email) > 1),
  CONSTRAINT invitation_display_name_ck CHECK (recipient_display_name IS NULL OR length(btrim(recipient_display_name)) BETWEEN 1 AND 200),
  CONSTRAINT invitation_initial_role_fk FOREIGN KEY (tenant_id, initial_role_id) REFERENCES identity.role (tenant_id, id),
  CONSTRAINT invitation_initial_company_fk FOREIGN KEY (tenant_id, initial_company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT invitation_membership_fk FOREIGN KEY (tenant_id, membership_id) REFERENCES identity.membership (tenant_id, id),
  CONSTRAINT invitation_initial_role_ck CHECK (
    (initial_role_id IS NULL AND initial_role_policy_version IS NULL AND initial_scope_type IS NULL AND initial_company_id IS NULL AND initial_requires_approval = false) OR
    (initial_role_id IS NOT NULL AND initial_role_policy_version > 0 AND (
      (initial_scope_type = 'tenant' AND initial_company_id IS NULL) OR
      (initial_scope_type = 'company' AND initial_company_id IS NOT NULL)))),
  CONSTRAINT invitation_effective_ck CHECK (effective_to IS NULL OR effective_to > effective_from),
  CONSTRAINT invitation_expiry_ck CHECK (expires_at > created_at AND expires_at <= created_at + interval '7 days'),
  CONSTRAINT invitation_status_ck CHECK (status IN ('pending', 'accepted', 'revoked')),
  CONSTRAINT invitation_accepted_ck CHECK ((status <> 'accepted' AND accepted_by IS NULL AND accepted_at IS NULL AND membership_id IS NULL) OR
    (status = 'accepted' AND accepted_by IS NOT NULL AND accepted_at IS NOT NULL AND membership_id IS NOT NULL AND accepted_by <> invited_by)),
  CONSTRAINT invitation_revoked_ck CHECK ((status <> 'revoked' AND revoked_by IS NULL AND revoked_at IS NULL AND revoked_reason IS NULL) OR
    (status = 'revoked' AND revoked_by IS NOT NULL AND revoked_at IS NOT NULL AND revoked_reason IS NOT NULL AND length(btrim(revoked_reason)) BETWEEN 1 AND 500)),
  CONSTRAINT invitation_reason_ck CHECK (length(btrim(reason)) BETWEEN 1 AND 500)
);
CREATE UNIQUE INDEX invitation_pending_email_uq ON identity.invitation (tenant_id, recipient_email) WHERE status = 'pending';
CREATE INDEX invitation_tenant_page_ix ON identity.invitation (tenant_id, id);

ALTER TABLE identity.membership
  ADD CONSTRAINT membership_last_invitation_fk FOREIGN KEY (tenant_id, last_invitation_id) REFERENCES identity.invitation (tenant_id, id);

-- scope: control-plane (chỉ ánh xạ token_hash -> tenant_id/invitation_id cho bước BFF accept; không lưu email/role/PII).
CREATE TABLE identity.invitation_directory (
  token_hash text PRIMARY KEY,
  tenant_id uuid NOT NULL REFERENCES platform.tenant (id),
  invitation_id uuid NOT NULL,
  cell_id text NOT NULL,
  expires_at timestamptz NOT NULL,
  state text NOT NULL DEFAULT 'pending',
  CONSTRAINT invitation_directory_hash_ck CHECK (token_hash ~ '^[0-9a-f]{64}$'),
  CONSTRAINT invitation_directory_state_ck CHECK (state IN ('pending', 'consumed', 'revoked')),
  CONSTRAINT invitation_directory_invitation_fk FOREIGN KEY (tenant_id, invitation_id) REFERENCES identity.invitation (tenant_id, id)
);
CREATE INDEX invitation_directory_tenant_ix ON identity.invitation_directory (tenant_id, invitation_id);

ALTER TABLE identity.invitation ENABLE ROW LEVEL SECURITY;
ALTER TABLE identity.invitation FORCE ROW LEVEL SECURITY;
CREATE POLICY invitation_read ON identity.invitation FOR SELECT USING (platform.tenant_visible(tenant_id));
CREATE POLICY invitation_insert ON identity.invitation FOR INSERT
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);
CREATE POLICY invitation_update ON identity.invitation FOR UPDATE
  USING (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0)
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);

ALTER TABLE identity.invitation_directory ENABLE ROW LEVEL SECURITY;
ALTER TABLE identity.invitation_directory FORCE ROW LEVEL SECURITY;
CREATE POLICY invitation_directory_read ON identity.invitation_directory FOR SELECT USING (
  (platform.current_tenant_id() IS NULL AND platform.current_principal() = 'bff' AND cell_id = nullif(current_setting('erp.cell_id', true), '')) OR
  platform.tenant_visible(tenant_id));
CREATE POLICY invitation_directory_insert ON identity.invitation_directory FOR INSERT
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);
CREATE POLICY invitation_directory_update ON identity.invitation_directory FOR UPDATE
  USING (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0)
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);

ALTER TABLE identity.membership_directory ENABLE ROW LEVEL SECURITY;
ALTER TABLE identity.membership_directory FORCE ROW LEVEL SECURITY;
CREATE POLICY membership_directory_read ON identity.membership_directory FOR SELECT USING (
  (platform.current_tenant_id() IS NULL AND platform.current_principal() = 'bff') OR
  platform.tenant_visible(tenant_id));
CREATE POLICY membership_directory_insert ON identity.membership_directory FOR INSERT
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);
CREATE POLICY membership_directory_update ON identity.membership_directory FOR UPDATE
  USING (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0)
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);

CREATE FUNCTION identity.guard_invitation() RETURNS trigger
LANGUAGE plpgsql SET search_path = pg_catalog AS $$
BEGIN
  IF TG_OP = 'INSERT' THEN
    IF NEW.row_version <> 1 OR NEW.status <> 'pending' OR NEW.invited_by::text IS DISTINCT FROM platform.current_principal() THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.invitation.initial_state_invalid';
    END IF;
    RETURN NEW;
  END IF;
  IF ROW(NEW.tenant_id, NEW.id, NEW.token_hash, NEW.recipient_email, NEW.recipient_display_name, NEW.target_user_id,
      NEW.initial_role_id, NEW.initial_role_policy_version, NEW.initial_scope_type, NEW.initial_company_id,
      NEW.initial_requires_approval, NEW.effective_from, NEW.effective_to, NEW.expires_at, NEW.invited_by,
      NEW.created_at, NEW.checksum, NEW.reason)
    IS DISTINCT FROM ROW(OLD.tenant_id, OLD.id, OLD.token_hash, OLD.recipient_email, OLD.recipient_display_name, OLD.target_user_id,
      OLD.initial_role_id, OLD.initial_role_policy_version, OLD.initial_scope_type, OLD.initial_company_id,
      OLD.initial_requires_approval, OLD.effective_from, OLD.effective_to, OLD.expires_at, OLD.invited_by,
      OLD.created_at, OLD.checksum, OLD.reason) THEN
    RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.invitation.immutable';
  END IF;
  IF OLD.status <> 'pending' THEN
    RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'iam.invitation.state_conflict';
  END IF;
  IF NEW.status = 'accepted' THEN
    IF OLD.expires_at <= clock_timestamp() THEN
      RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'iam.invitation.expired';
    END IF;
    IF NEW.accepted_by::text IS DISTINCT FROM platform.current_principal() THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.invitation.recipient_mismatch';
    END IF;
    IF OLD.target_user_id IS NOT NULL AND NEW.accepted_by <> OLD.target_user_id THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.invitation.recipient_mismatch';
    END IF;
  ELSIF NEW.status = 'revoked' THEN
    IF NEW.revoked_by::text IS DISTINCT FROM platform.current_principal() THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.invitation.revocation_actor_invalid';
    END IF;
  ELSE
    RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'iam.invitation.state_conflict';
  END IF;
  NEW.row_version := OLD.row_version + 1;
  RETURN NEW;
END $$;
REVOKE ALL ON FUNCTION identity.guard_invitation() FROM PUBLIC;
CREATE TRIGGER iam_invitation_guard BEFORE INSERT OR UPDATE ON identity.invitation
  FOR EACH ROW EXECUTE FUNCTION identity.guard_invitation();

CREATE OR REPLACE FUNCTION identity.guard_membership_state() RETURNS trigger
LANGUAGE plpgsql SET search_path = pg_catalog AS $$
BEGIN
  IF NEW.state IS DISTINCT FROM OLD.state THEN
    IF (OLD.state = 'active' AND NEW.state IN ('locked', 'ended')) OR
       (OLD.state = 'locked' AND NEW.state = 'ended') OR
       (OLD.state = 'invited' AND NEW.state = 'ended') THEN
      NULL;
    ELSIF OLD.state IN ('invited', 'locked', 'ended') AND NEW.state = 'active' THEN
      IF NEW.last_invitation_id IS NULL OR NOT EXISTS (
        SELECT 1 FROM identity.invitation inv
        WHERE inv.tenant_id = NEW.tenant_id AND inv.id = NEW.last_invitation_id
          AND inv.status = 'accepted' AND inv.accepted_by = NEW.user_id AND inv.membership_id = NEW.id) THEN
        RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'iam.membership.recovery_requires_invitation';
      END IF;
    ELSE
      RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'iam.membership.state_conflict';
    END IF;
    IF NEW.state_changed_by IS NULL OR NEW.state_changed_at IS NULL OR
       NEW.state_changed_by::text IS DISTINCT FROM platform.current_principal() OR
       coalesce(length(btrim(NEW.state_reason)), 0) NOT BETWEEN 1 AND 500 THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.membership.state_provenance_required';
    END IF;
    IF NEW.state IN ('locked', 'ended') AND EXISTS (SELECT 1 FROM identity.role_assignment a
      WHERE a.tenant_id = NEW.tenant_id AND a.membership_id = NEW.id AND a.state IN ('active', 'pending_approval')) THEN
      RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'iam.membership.grants_not_revoked';
    END IF;
  ELSIF ROW(NEW.state_changed_by, NEW.state_changed_at, NEW.state_reason, NEW.last_invitation_id)
    IS DISTINCT FROM ROW(OLD.state_changed_by, OLD.state_changed_at, OLD.state_reason, OLD.last_invitation_id) THEN
    RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.membership.state_provenance_immutable';
  END IF;
  RETURN NEW;
END $$;

GRANT SELECT, INSERT, UPDATE ON identity.invitation, identity.invitation_directory TO erp_app;
GRANT INSERT, UPDATE ON identity.membership_directory TO erp_app;
