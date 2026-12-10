-- capability: IAM-02, IAM-03
-- adr: ADR-015
-- Chỉ thêm provenance và guard; không thực thi lock/end hoặc bootstrap user/grant trong migration.
ALTER TABLE identity.membership
  ADD COLUMN state_changed_by uuid REFERENCES identity.user_account (id),
  ADD COLUMN state_changed_at timestamptz,
  ADD COLUMN state_reason text;
ALTER TABLE identity.role_assignment
  ADD COLUMN revoked_by uuid REFERENCES identity.user_account (id),
  ADD COLUMN revoked_at timestamptz,
  ADD COLUMN revoked_reason text;

CREATE FUNCTION identity.guard_membership_state() RETURNS trigger
LANGUAGE plpgsql SET search_path = pg_catalog AS $$
BEGIN
  IF NEW.state IS DISTINCT FROM OLD.state THEN
    IF NOT ((OLD.state = 'active' AND NEW.state IN ('locked', 'ended')) OR
            (OLD.state = 'locked' AND NEW.state = 'ended') OR
            (OLD.state = 'invited' AND NEW.state IN ('active', 'ended'))) THEN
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
  ELSIF ROW(NEW.state_changed_by, NEW.state_changed_at, NEW.state_reason)
    IS DISTINCT FROM ROW(OLD.state_changed_by, OLD.state_changed_at, OLD.state_reason) THEN
    RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.membership.state_provenance_immutable';
  END IF;
  RETURN NEW;
END $$;
REVOKE ALL ON FUNCTION identity.guard_membership_state() FROM PUBLIC;
CREATE TRIGGER iam_membership_state_guard BEFORE UPDATE ON identity.membership
  FOR EACH ROW EXECUTE FUNCTION identity.guard_membership_state();

CREATE FUNCTION identity.guard_grant_revocation() RETURNS trigger
LANGUAGE plpgsql SET search_path = pg_catalog AS $$
BEGIN
  IF TG_OP = 'UPDATE' AND NEW.state = 'revoked' AND OLD.state IN ('active', 'pending_approval') THEN
    IF NEW.revoked_by IS NULL OR NEW.revoked_at IS NULL OR
       NEW.revoked_by::text IS DISTINCT FROM platform.current_principal() OR
       coalesce(length(btrim(NEW.revoked_reason)), 0) NOT BETWEEN 1 AND 500 THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.grant.revocation_provenance_required';
    END IF;
  ELSIF TG_OP = 'INSERT' THEN
    IF NEW.revoked_by IS NOT NULL OR NEW.revoked_at IS NOT NULL OR NEW.revoked_reason IS NOT NULL THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.grant.initial_revocation_invalid';
    END IF;
  ELSIF ROW(NEW.revoked_by, NEW.revoked_at, NEW.revoked_reason)
    IS DISTINCT FROM ROW(OLD.revoked_by, OLD.revoked_at, OLD.revoked_reason) THEN
    RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.grant.revocation_immutable';
  END IF;
  RETURN NEW;
END $$;
REVOKE ALL ON FUNCTION identity.guard_grant_revocation() FROM PUBLIC;
CREATE TRIGGER iam_grant_revocation_guard BEFORE INSERT OR UPDATE ON identity.role_assignment
  FOR EACH ROW EXECUTE FUNCTION identity.guard_grant_revocation();
