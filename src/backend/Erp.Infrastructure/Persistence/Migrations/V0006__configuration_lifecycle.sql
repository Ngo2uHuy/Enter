-- capability: CFG-01, CFG-02, CFG-03, CFG-07, CFG-08
-- adr: ADR-011
-- Expand lifecycle trước phát hành S1; không apply trong coding. Head serialize CAS, payload/approval immutable.
CREATE TABLE configuration.config_head (
  tenant_id uuid NOT NULL,
  id uuid NOT NULL,
  config_key text NOT NULL,
  scope_type text NOT NULL,
  scope_ref uuid NOT NULL,
  last_revision bigint NOT NULL DEFAULT 0,
  CONSTRAINT config_head_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT config_head_key_uq UNIQUE (tenant_id, config_key, scope_type, scope_ref),
  CONSTRAINT config_head_scope_ck CHECK ((scope_type = 'tenant' AND scope_ref = tenant_id) OR scope_type = 'company'),
  CONSTRAINT config_head_revision_ck CHECK (last_revision >= 0)
);
ALTER TABLE configuration.config_head ENABLE ROW LEVEL SECURITY;
ALTER TABLE configuration.config_head FORCE ROW LEVEL SECURITY;
CREATE POLICY config_head_isolation ON configuration.config_head
  USING (platform.tenant_visible(tenant_id) AND
    ((scope_type = 'tenant' AND scope_ref = tenant_id) OR
     (scope_type = 'company' AND platform.company_visible(tenant_id, scope_ref))))
  WITH CHECK (platform.tenant_visible(tenant_id) AND
    ((scope_type = 'tenant' AND scope_ref = tenant_id AND cardinality(platform.current_company_ids()) = 0) OR
     (scope_type = 'company' AND platform.company_visible(tenant_id, scope_ref))));
GRANT SELECT, INSERT, UPDATE ON configuration.config_head TO erp_app;

CREATE FUNCTION configuration.guard_config_target() RETURNS trigger
LANGUAGE plpgsql SET search_path = pg_catalog AS $$
BEGIN
  IF NEW.scope_type = 'tenant' THEN
    IF NEW.scope_ref <> NEW.tenant_id THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'configuration.scope_invalid';
    END IF;
  ELSIF NEW.scope_type = 'company' THEN
    IF NOT EXISTS (SELECT 1 FROM platform.company c WHERE c.tenant_id = NEW.tenant_id AND c.id = NEW.scope_ref) THEN
      RAISE EXCEPTION USING ERRCODE = 'ERN01', MESSAGE = 'configuration.company_not_found';
    END IF;
  ELSE
    RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'configuration.scope_invalid';
  END IF;
  RETURN NEW;
END $$;
REVOKE ALL ON FUNCTION configuration.guard_config_target() FROM PUBLIC;
CREATE TRIGGER config_head_target BEFORE INSERT ON configuration.config_head
  FOR EACH ROW EXECUTE FUNCTION configuration.guard_config_target();
CREATE TRIGGER config_revision_target BEFORE INSERT ON configuration.config_revision
  FOR EACH ROW EXECUTE FUNCTION configuration.guard_config_target();

CREATE FUNCTION configuration.guard_config_head() RETURNS trigger
LANGUAGE plpgsql SET search_path = pg_catalog AS $$
BEGIN
  IF ROW(NEW.tenant_id, NEW.id, NEW.config_key, NEW.scope_type, NEW.scope_ref)
       IS DISTINCT FROM ROW(OLD.tenant_id, OLD.id, OLD.config_key, OLD.scope_type, OLD.scope_ref)
     OR NEW.last_revision <> OLD.last_revision + 1 THEN
    RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'configuration.head_conflict';
  END IF;
  RETURN NEW;
END $$;
REVOKE ALL ON FUNCTION configuration.guard_config_head() FROM PUBLIC;
CREATE TRIGGER config_head_guard BEFORE UPDATE ON configuration.config_head
  FOR EACH ROW EXECUTE FUNCTION configuration.guard_config_head();

ALTER TABLE configuration.config_revision
  ADD COLUMN row_version bigint NOT NULL DEFAULT 1,
  ADD COLUMN requires_approval boolean NOT NULL DEFAULT false,
  ADD COLUMN reason text NOT NULL DEFAULT 'Legacy revision before lifecycle migration';
-- adr: ADR-011 -- chỉ mở rộng state vocabulary; trigger siết transition và immutable payload.
ALTER TABLE configuration.config_revision DROP CONSTRAINT config_revision_status_ck;
ALTER TABLE configuration.config_revision ADD CONSTRAINT config_revision_status_ck
  CHECK (status IN ('pending_approval', 'approved', 'scheduled', 'active', 'superseded', 'rejected', 'cancelled'));
ALTER TABLE configuration.config_revision ADD CONSTRAINT config_revision_version_ck CHECK (row_version > 0);
ALTER TABLE configuration.config_revision ADD CONSTRAINT config_revision_positive_ck CHECK (base_revision >= 0 AND revision > 0);
ALTER TABLE configuration.config_revision ADD CONSTRAINT config_revision_reason_ck CHECK (length(btrim(reason)) BETWEEN 1 AND 500);
ALTER TABLE configuration.config_revision ADD CONSTRAINT config_revision_approved_state_ck
  CHECK (NOT requires_approval OR status NOT IN ('approved', 'scheduled', 'active')
    OR (approved_by IS NOT NULL AND approved_at IS NOT NULL AND approved_by <> created_by));
ALTER POLICY config_revision_tenant_isolation ON configuration.config_revision
  USING (platform.tenant_visible(tenant_id) AND
    ((scope_type = 'tenant' AND scope_ref = tenant_id) OR
     (scope_type = 'company' AND platform.company_visible(tenant_id, scope_ref))))
  WITH CHECK (platform.tenant_visible(tenant_id) AND
    ((scope_type = 'tenant' AND scope_ref = tenant_id AND cardinality(platform.current_company_ids()) = 0) OR
     (scope_type = 'company' AND platform.company_visible(tenant_id, scope_ref))));

CREATE FUNCTION configuration.guard_revision_change() RETURNS trigger
LANGUAGE plpgsql SET search_path = pg_catalog AS $$
BEGIN
  IF TG_OP = 'INSERT' THEN
    IF NEW.row_version <> 1 OR NEW.status NOT IN ('pending_approval', 'approved') OR
       NEW.approved_by IS NOT NULL OR NEW.approved_at IS NOT NULL OR
       (NEW.requires_approval AND NEW.status <> 'pending_approval') THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'configuration.initial_state_invalid';
    END IF;
    RETURN NEW;
  END IF;
  IF ROW(NEW.tenant_id, NEW.id, NEW.config_key, NEW.scope_type, NEW.scope_ref, NEW.revision, NEW.base_revision,
         NEW.schema_version, NEW.value, NEW.secret_ref, NEW.effective_from, NEW.checksum, NEW.created_by,
         NEW.created_at, NEW.requires_approval, NEW.reason)
     IS DISTINCT FROM
     ROW(OLD.tenant_id, OLD.id, OLD.config_key, OLD.scope_type, OLD.scope_ref, OLD.revision, OLD.base_revision,
         OLD.schema_version, OLD.value, OLD.secret_ref, OLD.effective_from, OLD.checksum, OLD.created_by,
         OLD.created_at, OLD.requires_approval, OLD.reason) THEN
    RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'configuration.revision_immutable';
  END IF;
  IF NOT ((OLD.status = 'pending_approval' AND NEW.status IN ('approved', 'cancelled', 'superseded')) OR
          (OLD.status = 'approved' AND NEW.status IN ('scheduled', 'active', 'cancelled', 'superseded')) OR
          (OLD.status = 'scheduled' AND NEW.status IN ('active', 'cancelled', 'superseded')) OR
          (OLD.status = 'active' AND NEW.status = 'superseded')) THEN
    RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'configuration.state_conflict';
  END IF;
  IF OLD.status = 'pending_approval' AND NEW.status = 'approved' THEN
    IF NEW.approved_by IS NULL OR NEW.approved_at IS NULL OR NEW.approved_by = NEW.created_by THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'configuration.independent_approval_required';
    END IF;
  ELSIF ROW(NEW.approved_by, NEW.approved_at) IS DISTINCT FROM ROW(OLD.approved_by, OLD.approved_at) THEN
    RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'configuration.approval_immutable';
  END IF;
  IF NEW.status = 'active' AND NEW.effective_from > clock_timestamp() THEN
    RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'configuration.not_due';
  END IF;
  NEW.row_version := OLD.row_version + 1;
  RETURN NEW;
END $$;
REVOKE ALL ON FUNCTION configuration.guard_revision_change() FROM PUBLIC;
CREATE TRIGGER config_revision_guard BEFORE INSERT OR UPDATE ON configuration.config_revision
  FOR EACH ROW EXECUTE FUNCTION configuration.guard_revision_change();
CREATE UNIQUE INDEX config_revision_one_active_uq
  ON configuration.config_revision (tenant_id, config_key, scope_type, scope_ref) WHERE status = 'active';
