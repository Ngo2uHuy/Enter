-- capability: IAM-02, IAM-03, IAM-06
-- adr: ADR-015
-- S1 pre-release migration. Không apply trong coding, không tự tạo user/role/grant hoặc bootstrap owner.
CREATE TABLE identity.policy_lock (
  tenant_id uuid NOT NULL REFERENCES platform.tenant (id),
  CONSTRAINT iam_policy_lock_pk PRIMARY KEY (tenant_id)
);
ALTER TABLE identity.policy_lock ENABLE ROW LEVEL SECURITY;
ALTER TABLE identity.policy_lock FORCE ROW LEVEL SECURITY;
CREATE POLICY iam_policy_lock_scope ON identity.policy_lock
  USING (platform.tenant_visible(tenant_id))
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);
GRANT SELECT, INSERT, UPDATE ON identity.policy_lock TO erp_app;

ALTER TABLE identity.role ADD COLUMN last_revision bigint NOT NULL DEFAULT 0;
CREATE TABLE identity.role_revision (
  tenant_id uuid NOT NULL,
  id uuid NOT NULL,
  role_id uuid NOT NULL,
  revision bigint NOT NULL,
  base_policy_version bigint NOT NULL,
  name text NOT NULL,
  permission_keys text[] NOT NULL,
  requires_approval boolean NOT NULL,
  status text NOT NULL,
  proposed_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  approved_at timestamptz,
  checksum text NOT NULL,
  reason text NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  CONSTRAINT role_revision_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT role_revision_role_fk FOREIGN KEY (tenant_id, role_id) REFERENCES identity.role (tenant_id, id),
  CONSTRAINT role_revision_number_uq UNIQUE (tenant_id, role_id, revision),
  CONSTRAINT role_revision_number_ck CHECK (revision > base_policy_version AND base_policy_version >= 0),
  CONSTRAINT role_revision_status_ck CHECK (status IN ('pending_approval', 'active', 'superseded')),
  CONSTRAINT role_revision_reason_ck CHECK (length(btrim(reason)) BETWEEN 1 AND 500),
  CONSTRAINT role_revision_name_ck CHECK (length(btrim(name)) BETWEEN 1 AND 200),
  CONSTRAINT role_revision_keys_ck CHECK (cardinality(permission_keys) <= 1000),
  CONSTRAINT role_revision_approval_ck CHECK (NOT requires_approval OR status <> 'active' OR (approved_by IS NOT NULL AND approved_at IS NOT NULL AND approved_by <> proposed_by))
);
ALTER TABLE identity.role_revision ENABLE ROW LEVEL SECURITY;
ALTER TABLE identity.role_revision FORCE ROW LEVEL SECURITY;
CREATE POLICY role_revision_scope ON identity.role_revision
  USING (platform.tenant_visible(tenant_id))
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);
GRANT SELECT, INSERT, UPDATE ON identity.role_revision TO erp_app;

ALTER TABLE identity.role_assignment
  ADD COLUMN role_policy_version bigint NOT NULL DEFAULT 0,
  ADD COLUMN requires_approval boolean NOT NULL DEFAULT false,
  ADD COLUMN approved_at timestamptz,
  ADD COLUMN checksum text NOT NULL DEFAULT '',
  ADD COLUMN reason text NOT NULL DEFAULT 'Legacy grant before lifecycle migration';
ALTER TABLE identity.role_assignment ADD CONSTRAINT role_assignment_approval_ck
  CHECK (NOT requires_approval OR state <> 'active' OR (approved_by IS NOT NULL AND approved_at IS NOT NULL AND approved_by <> granted_by));
CREATE INDEX role_assignment_role_scope_ix ON identity.role_assignment (tenant_id, role_id, membership_id, state, effective_to);

ALTER POLICY role_tenant_isolation ON identity.role
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);
ALTER POLICY membership_tenant_isolation ON identity.membership
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);
ALTER POLICY role_assignment_tenant_isolation ON identity.role_assignment
  WITH CHECK (platform.tenant_visible(tenant_id) AND (cardinality(platform.current_company_ids()) = 0 OR
    (scope_type = 'company' AND platform.company_visible(tenant_id, scope_company_id))));
-- adr: ADR-015 -- tách read/write để DELETE permission projection cũng chỉ qua tenant admin context.
DROP POLICY role_permission_tenant_isolation ON identity.role_permission;
CREATE POLICY role_permission_read ON identity.role_permission FOR SELECT USING (platform.tenant_visible(tenant_id));
CREATE POLICY role_permission_insert ON identity.role_permission FOR INSERT
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);
CREATE POLICY role_permission_update ON identity.role_permission FOR UPDATE
  USING (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0)
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);
CREATE POLICY role_permission_delete ON identity.role_permission FOR DELETE
  USING (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);

CREATE FUNCTION identity.guard_role_revision() RETURNS trigger
LANGUAGE plpgsql SET search_path = pg_catalog AS $$
DECLARE v_requires boolean;
BEGIN
  IF TG_OP = 'INSERT' THEN
    IF array_position(NEW.permission_keys, NULL) IS NOT NULL OR
      cardinality(NEW.permission_keys) <> (SELECT count(DISTINCT k) FROM unnest(NEW.permission_keys) k) OR
      EXISTS (SELECT 1 FROM unnest(NEW.permission_keys) k WHERE NOT EXISTS (SELECT 1 FROM identity.permission p WHERE p.key = k)) THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.role.permission_invalid';
    END IF;
    SELECT EXISTS (SELECT 1 FROM unnest(NEW.permission_keys) k JOIN identity.permission p ON p.key = k
      WHERE NOT EXISTS (SELECT 1 FROM identity.role_permission rp WHERE rp.tenant_id = NEW.tenant_id AND rp.role_id = NEW.role_id AND rp.permission_key = k)
      AND (p.sensitive OR substring(p.key FROM '[^.]+$') IN ('post', 'approve', 'release', 'pay', 'reveal', 'unlock', 'reopen') OR EXISTS (
        SELECT 1 FROM identity.role_assignment a JOIN identity.membership m ON m.tenant_id = a.tenant_id AND m.id = a.membership_id
        WHERE a.tenant_id = NEW.tenant_id AND a.role_id = NEW.role_id AND a.state = 'active' AND m.state = 'active'
          AND m.user_id = NEW.proposed_by AND (a.effective_to IS NULL OR a.effective_to > now())))) INTO v_requires;
    IF NEW.approved_by IS NOT NULL OR NEW.approved_at IS NOT NULL OR
       NEW.requires_approval IS DISTINCT FROM v_requires OR
       (NEW.requires_approval AND NEW.status <> 'pending_approval') OR
       (NOT NEW.requires_approval AND NEW.status <> 'active') THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.role.initial_state_invalid';
    END IF;
    RETURN NEW;
  END IF;
  IF ROW(NEW.tenant_id, NEW.id, NEW.role_id, NEW.revision, NEW.base_policy_version, NEW.name, NEW.permission_keys,
      NEW.requires_approval, NEW.proposed_by, NEW.checksum, NEW.reason, NEW.created_at)
    IS DISTINCT FROM ROW(OLD.tenant_id, OLD.id, OLD.role_id, OLD.revision, OLD.base_policy_version, OLD.name, OLD.permission_keys,
      OLD.requires_approval, OLD.proposed_by, OLD.checksum, OLD.reason, OLD.created_at) THEN
    RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.role.revision_immutable';
  END IF;
  IF OLD.status = 'pending_approval' AND NEW.status = 'active' THEN
    IF NEW.approved_by IS NULL OR NEW.approved_at IS NULL OR NEW.approved_by = NEW.proposed_by OR EXISTS (
      SELECT 1 FROM identity.role_assignment a JOIN identity.membership m ON m.tenant_id = a.tenant_id AND m.id = a.membership_id
      WHERE a.tenant_id = NEW.tenant_id AND a.role_id = NEW.role_id AND a.state = 'active'
        AND (a.effective_to IS NULL OR a.effective_to > now()) AND m.user_id = NEW.approved_by AND m.state = 'active') THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.approval.independent_required';
    END IF;
  ELSIF OLD.status IN ('active', 'pending_approval') AND NEW.status = 'superseded' THEN
    IF ROW(NEW.approved_by, NEW.approved_at) IS DISTINCT FROM ROW(OLD.approved_by, OLD.approved_at) THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.role.approval_immutable';
    END IF;
  ELSE
    RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'iam.role.state_conflict';
  END IF;
  RETURN NEW;
END $$;
REVOKE ALL ON FUNCTION identity.guard_role_revision() FROM PUBLIC;
CREATE TRIGGER iam_role_revision_guard BEFORE INSERT OR UPDATE ON identity.role_revision
  FOR EACH ROW EXECUTE FUNCTION identity.guard_role_revision();

CREATE FUNCTION identity.guard_role_header() RETURNS trigger
LANGUAGE plpgsql SET search_path = pg_catalog AS $$
BEGIN
  IF ROW(NEW.tenant_id, NEW.id, NEW.code) IS DISTINCT FROM ROW(OLD.tenant_id, OLD.id, OLD.code)
     OR NEW.policy_version < OLD.policy_version OR (OLD.state = 'retired' AND NEW.state <> 'retired') THEN
    RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.role.header_immutable';
  END IF;
  IF NEW.last_revision <> OLD.last_revision AND NEW.last_revision <> greatest(OLD.last_revision, OLD.policy_version) + 1 THEN
    RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'iam.role.head_conflict';
  END IF;
  IF NEW.policy_version <> OLD.policy_version AND NOT EXISTS (
    SELECT 1 FROM identity.role_revision v WHERE v.tenant_id = NEW.tenant_id AND v.role_id = NEW.id
      AND v.revision = NEW.policy_version AND v.revision = NEW.last_revision AND v.status = 'active' AND v.name = NEW.name) THEN
    RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'iam.role.approved_revision_missing';
  END IF;
  IF NEW.name <> OLD.name AND NEW.policy_version = OLD.policy_version THEN
    RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.role.name_requires_revision';
  END IF;
  NEW.row_version := OLD.row_version + 1;
  RETURN NEW;
END $$;
REVOKE ALL ON FUNCTION identity.guard_role_header() FROM PUBLIC;
CREATE TRIGGER iam_role_header_guard BEFORE UPDATE ON identity.role FOR EACH ROW EXECUTE FUNCTION identity.guard_role_header();

CREATE FUNCTION identity.verify_role_projection() RETURNS trigger
LANGUAGE plpgsql SET search_path = pg_catalog AS $$
DECLARE v_tenant uuid; v_role uuid; v_policy bigint; v_actual text[]; v_expected text[];
BEGIN
  IF TG_OP = 'DELETE' THEN v_tenant := OLD.tenant_id; v_role := OLD.role_id;
  ELSE v_tenant := NEW.tenant_id; v_role := NEW.role_id;
  END IF;
  SELECT r.policy_version INTO v_policy FROM identity.role r WHERE r.tenant_id = v_tenant AND r.id = v_role;
  SELECT ARRAY(SELECT p.permission_key FROM identity.role_permission p WHERE p.tenant_id = v_tenant AND p.role_id = v_role ORDER BY p.permission_key COLLATE "C") INTO v_actual;
  IF v_policy = 0 AND cardinality(v_actual) = 0 AND NOT EXISTS (
    SELECT 1 FROM identity.role_revision v WHERE v.tenant_id = v_tenant AND v.role_id = v_role AND v.status = 'active') THEN RETURN NULL; END IF;
  SELECT v.permission_keys INTO v_expected FROM identity.role_revision v
    WHERE v.tenant_id = v_tenant AND v.role_id = v_role AND v.revision = v_policy AND v.status = 'active';
  IF v_expected IS NULL OR v_actual IS DISTINCT FROM v_expected OR EXISTS (
    SELECT 1 FROM identity.role_revision v WHERE v.tenant_id = v_tenant AND v.role_id = v_role AND v.status = 'active' AND v.revision <> v_policy) THEN
    RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.role.projection_not_approved';
  END IF;
  RETURN NULL;
END $$;
REVOKE ALL ON FUNCTION identity.verify_role_projection() FROM PUBLIC;
CREATE CONSTRAINT TRIGGER iam_role_permission_seal AFTER INSERT OR UPDATE OR DELETE ON identity.role_permission
  DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION identity.verify_role_projection();
CREATE CONSTRAINT TRIGGER iam_role_revision_seal AFTER INSERT OR UPDATE ON identity.role_revision
  DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION identity.verify_role_projection();

CREATE FUNCTION identity.guard_grant_change() RETURNS trigger
LANGUAGE plpgsql SET search_path = pg_catalog AS $$
DECLARE v_user uuid; v_sensitive boolean; v_policy bigint;
BEGIN
  IF TG_OP = 'UPDATE' THEN
    IF ROW(NEW.tenant_id, NEW.id, NEW.membership_id, NEW.role_id, NEW.role_policy_version, NEW.scope_type, NEW.scope_company_id,
       NEW.effective_from, NEW.effective_to, NEW.requires_approval, NEW.granted_by, NEW.checksum, NEW.reason, NEW.created_at)
      IS DISTINCT FROM ROW(OLD.tenant_id, OLD.id, OLD.membership_id, OLD.role_id, OLD.role_policy_version, OLD.scope_type, OLD.scope_company_id,
       OLD.effective_from, OLD.effective_to, OLD.requires_approval, OLD.granted_by, OLD.checksum, OLD.reason, OLD.created_at) THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.grant.request_immutable';
    END IF;
    IF NOT ((OLD.state = 'pending_approval' AND NEW.state IN ('active', 'revoked')) OR (OLD.state = 'active' AND NEW.state IN ('revoked', 'expired'))) THEN
      RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'iam.grant.state_conflict';
    END IF;
    IF NEW.state <> 'active' AND ROW(NEW.approved_by, NEW.approved_at) IS DISTINCT FROM ROW(OLD.approved_by, OLD.approved_at) THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.grant.approval_immutable';
    END IF;
    NEW.row_version := OLD.row_version + 1;
  ELSE
    IF NEW.row_version <> 1 OR NEW.approved_by IS NOT NULL OR NEW.approved_at IS NOT NULL OR
      NEW.state NOT IN ('active', 'pending_approval') OR (NEW.requires_approval AND NEW.state <> 'pending_approval') THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.grant.initial_state_invalid';
    END IF;
  END IF;
  IF TG_OP = 'INSERT' OR NEW.state = 'active' THEN
    SELECT m.user_id INTO v_user FROM identity.membership m JOIN identity.user_account u ON u.id = m.user_id
      WHERE m.tenant_id = NEW.tenant_id AND m.id = NEW.membership_id AND m.state = 'active' AND u.state = 'active'
      AND NEW.effective_from >= m.effective_from AND (m.effective_to IS NULL OR (NEW.effective_to IS NOT NULL AND NEW.effective_to <= m.effective_to));
    SELECT r.policy_version INTO v_policy FROM identity.role r WHERE r.tenant_id = NEW.tenant_id AND r.id = NEW.role_id AND r.state = 'active';
    IF v_user IS NULL OR v_policy IS NULL OR v_policy <= 0 OR v_policy <> NEW.role_policy_version OR NEW.granted_by = v_user THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.grant.authority_invalid';
    END IF;
    SELECT EXISTS (SELECT 1 FROM identity.role_permission rp JOIN identity.permission p ON p.key = rp.permission_key
      WHERE rp.tenant_id = NEW.tenant_id AND rp.role_id = NEW.role_id AND
      (p.sensitive OR substring(p.key FROM '[^.]+$') IN ('post', 'approve', 'release', 'pay', 'reveal', 'unlock', 'reopen'))) INTO v_sensitive;
    IF NEW.requires_approval IS DISTINCT FROM v_sensitive THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.grant.sensitivity_invalid';
    END IF;
    IF NEW.state = 'active' AND NEW.requires_approval AND (NEW.approved_by IS NULL OR NEW.approved_at IS NULL OR NEW.approved_by IN (NEW.granted_by, v_user)) THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.approval.independent_required';
    END IF;
    IF EXISTS (SELECT 1 FROM identity.role_assignment a WHERE a.tenant_id = NEW.tenant_id AND a.id <> NEW.id
      AND a.membership_id = NEW.membership_id AND a.role_id = NEW.role_id AND a.scope_company_id IS NOT DISTINCT FROM NEW.scope_company_id
      AND a.state IN ('active', 'pending_approval') AND tstzrange(a.effective_from, a.effective_to, '[)') && tstzrange(NEW.effective_from, NEW.effective_to, '[)')) THEN
      RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'iam.grant.duplicate';
    END IF;
  END IF;
  RETURN NEW;
END $$;
REVOKE ALL ON FUNCTION identity.guard_grant_change() FROM PUBLIC;
CREATE TRIGGER iam_grant_guard BEFORE INSERT OR UPDATE ON identity.role_assignment FOR EACH ROW EXECUTE FUNCTION identity.guard_grant_change();

CREATE FUNCTION identity.guard_membership_identity() RETURNS trigger
LANGUAGE plpgsql SET search_path = pg_catalog AS $$
BEGIN
  IF ROW(NEW.tenant_id, NEW.id, NEW.user_id) IS DISTINCT FROM ROW(OLD.tenant_id, OLD.id, OLD.user_id) THEN
    RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.membership.identity_immutable';
  END IF;
  NEW.row_version := OLD.row_version + 1;
  RETURN NEW;
END $$;
REVOKE ALL ON FUNCTION identity.guard_membership_identity() FROM PUBLIC;
CREATE TRIGGER iam_membership_identity_guard BEFORE UPDATE ON identity.membership FOR EACH ROW EXECUTE FUNCTION identity.guard_membership_identity();
