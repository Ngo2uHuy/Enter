-- capability: IAM-01
-- scope: control-plane (cell-bound BFF identity session, không chứa token/cookie/raw UA/IP).
-- adr: ADR-016
-- Initial release: cookie cũ không có registry bắt đăng nhập lại. Không tạo session/user/grant trong migration.
CREATE TABLE identity.auth_session (
  id uuid PRIMARY KEY,
  user_id uuid NOT NULL REFERENCES identity.user_account (id),
  cell_id text NOT NULL,
  secret_hash text NOT NULL,
  created_at timestamptz NOT NULL,
  last_seen_at timestamptz NOT NULL,
  idle_minutes bigint NOT NULL,
  idle_expires_at timestamptz NOT NULL,
  absolute_expires_at timestamptz NOT NULL,
  revoked_at timestamptz,
  CONSTRAINT auth_session_owner_uq UNIQUE (id, user_id, cell_id),
  CONSTRAINT auth_session_secret_ck CHECK (secret_hash ~ '^[0-9a-f]{64}$'),
  CONSTRAINT auth_session_lifetime_ck CHECK (idle_minutes BETWEEN 5 AND 240 AND
    absolute_expires_at > created_at AND absolute_expires_at <= created_at + interval '24 hours' AND
    last_seen_at >= created_at AND idle_expires_at > last_seen_at AND idle_expires_at <= absolute_expires_at)
);
CREATE INDEX auth_session_owner_ix ON identity.auth_session (user_id, cell_id, id);

-- Tenant activity is separate: traffic in tenant B cannot refresh/expose tenant A last_seen/idle deadline.
CREATE TABLE identity.session_tenant (
  tenant_id uuid NOT NULL REFERENCES platform.tenant (id),
  id uuid NOT NULL,
  session_id uuid NOT NULL,
  user_id uuid NOT NULL,
  membership_id uuid NOT NULL,
  cell_id text NOT NULL,
  created_at timestamptz NOT NULL,
  last_seen_at timestamptz NOT NULL,
  idle_minutes bigint NOT NULL,
  idle_expires_at timestamptz NOT NULL,
  absolute_expires_at timestamptz NOT NULL,
  row_version bigint NOT NULL DEFAULT 1,
  revoked_at timestamptz,
  revoked_by uuid REFERENCES identity.user_account (id),
  revoked_reason text,
  CONSTRAINT session_tenant_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT session_tenant_binding_uq UNIQUE (tenant_id, session_id),
  CONSTRAINT session_tenant_session_fk FOREIGN KEY (session_id, user_id, cell_id) REFERENCES identity.auth_session (id, user_id, cell_id),
  CONSTRAINT session_tenant_membership_fk FOREIGN KEY (tenant_id, membership_id) REFERENCES identity.membership (tenant_id, id),
  CONSTRAINT session_tenant_lifetime_ck CHECK (idle_minutes BETWEEN 5 AND 240 AND absolute_expires_at > created_at AND
    last_seen_at >= created_at AND idle_expires_at > last_seen_at AND idle_expires_at <= absolute_expires_at),
  CONSTRAINT session_tenant_revocation_ck CHECK ((revoked_at IS NULL AND revoked_by IS NULL AND revoked_reason IS NULL) OR
    (revoked_at IS NOT NULL AND revoked_by IS NOT NULL AND revoked_reason IS NOT NULL AND length(btrim(revoked_reason)) BETWEEN 1 AND 500))
);
CREATE INDEX session_tenant_owner_page_ix ON identity.session_tenant (tenant_id, user_id, id);
CREATE INDEX session_tenant_session_ix ON identity.session_tenant (session_id, tenant_id);
-- scope: control-plane append-only events for global issue/logout; tenant audit/outbox stays tenant-scoped.
CREATE TABLE identity.session_security_event (
  id uuid PRIMARY KEY,
  session_id uuid NOT NULL,
  user_id uuid NOT NULL,
  cell_id text NOT NULL,
  event_type text NOT NULL CHECK (event_type IN ('issued', 'logout')),
  created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
  CONSTRAINT session_security_event_session_fk FOREIGN KEY (session_id, user_id, cell_id) REFERENCES identity.auth_session (id, user_id, cell_id)
);

ALTER TABLE identity.auth_session ENABLE ROW LEVEL SECURITY;
ALTER TABLE identity.auth_session FORCE ROW LEVEL SECURITY;
ALTER TABLE identity.session_tenant ENABLE ROW LEVEL SECURITY;
ALTER TABLE identity.session_tenant FORCE ROW LEVEL SECURITY;
ALTER TABLE identity.session_security_event ENABLE ROW LEVEL SECURITY;
ALTER TABLE identity.session_security_event FORCE ROW LEVEL SECURITY;

CREATE POLICY session_tenant_read ON identity.session_tenant FOR SELECT USING (platform.tenant_visible(tenant_id));
CREATE POLICY session_tenant_insert ON identity.session_tenant FOR INSERT
  WITH CHECK (platform.tenant_visible(tenant_id) AND user_id::text = platform.current_principal());
CREATE POLICY session_tenant_update ON identity.session_tenant FOR UPDATE USING (platform.tenant_visible(tenant_id))
  WITH CHECK (platform.tenant_visible(tenant_id) AND (user_id::text = platform.current_principal() OR cardinality(platform.current_company_ids()) = 0));

CREATE POLICY auth_session_read ON identity.auth_session FOR SELECT USING (
  (platform.current_tenant_id() IS NULL AND platform.current_principal() = 'bff' AND cell_id = nullif(current_setting('erp.cell_id', true), '')) OR
  user_id::text = platform.current_principal() OR EXISTS (SELECT 1 FROM identity.session_tenant b WHERE b.session_id = auth_session.id AND platform.tenant_visible(b.tenant_id)));
CREATE POLICY auth_session_insert ON identity.auth_session FOR INSERT WITH CHECK (
  platform.current_tenant_id() IS NULL AND platform.current_principal() = 'bff' AND cell_id = nullif(current_setting('erp.cell_id', true), ''));
CREATE POLICY auth_session_update ON identity.auth_session FOR UPDATE USING (
  platform.current_tenant_id() IS NULL AND platform.current_principal() = 'bff' AND cell_id = nullif(current_setting('erp.cell_id', true), ''))
  WITH CHECK (platform.current_tenant_id() IS NULL AND platform.current_principal() = 'bff' AND cell_id = nullif(current_setting('erp.cell_id', true), ''));
CREATE POLICY session_security_event_read ON identity.session_security_event FOR SELECT USING (
  platform.current_tenant_id() IS NULL AND platform.current_principal() = 'bff' AND cell_id = nullif(current_setting('erp.cell_id', true), ''));
CREATE POLICY session_security_event_insert ON identity.session_security_event FOR INSERT WITH CHECK (
  platform.current_tenant_id() IS NULL AND platform.current_principal() = 'bff' AND cell_id = nullif(current_setting('erp.cell_id', true), ''));

CREATE FUNCTION identity.guard_auth_session() RETURNS trigger LANGUAGE plpgsql SET search_path = pg_catalog AS $$
BEGIN
  IF ROW(NEW.id, NEW.user_id, NEW.cell_id, NEW.secret_hash, NEW.created_at, NEW.idle_minutes, NEW.absolute_expires_at)
    IS DISTINCT FROM ROW(OLD.id, OLD.user_id, OLD.cell_id, OLD.secret_hash, OLD.created_at, OLD.idle_minutes, OLD.absolute_expires_at) OR
    OLD.revoked_at IS NOT NULL OR NEW.last_seen_at < OLD.last_seen_at OR NEW.idle_expires_at < OLD.idle_expires_at THEN
    RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'iam.session.immutable';
  END IF;
  IF NEW.revoked_at IS NULL AND (OLD.idle_expires_at <= clock_timestamp() OR OLD.absolute_expires_at <= clock_timestamp()) THEN
    RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'iam.session.expired';
  END IF;
  RETURN NEW;
END $$;
REVOKE ALL ON FUNCTION identity.guard_auth_session() FROM PUBLIC;
CREATE TRIGGER auth_session_guard BEFORE UPDATE ON identity.auth_session FOR EACH ROW EXECUTE FUNCTION identity.guard_auth_session();

CREATE FUNCTION identity.guard_session_tenant() RETURNS trigger LANGUAGE plpgsql SET search_path = pg_catalog AS $$
BEGIN
  IF TG_OP = 'INSERT' THEN
    IF NEW.row_version <> 1 OR NEW.revoked_at IS NOT NULL OR NOT EXISTS (
      SELECT 1 FROM identity.membership m JOIN identity.auth_session s ON s.id = NEW.session_id AND s.user_id = m.user_id
      JOIN platform.tenant_placement p ON p.tenant_id = m.tenant_id AND p.cell_id = s.cell_id AND p.state = 'active'
      WHERE m.tenant_id = NEW.tenant_id AND m.id = NEW.membership_id AND m.user_id = NEW.user_id AND m.state = 'active'
        AND m.effective_from <= clock_timestamp() AND (m.effective_to IS NULL OR m.effective_to > clock_timestamp())
        AND s.revoked_at IS NULL AND s.idle_expires_at > clock_timestamp() AND s.absolute_expires_at = NEW.absolute_expires_at
        AND s.idle_minutes = NEW.idle_minutes AND s.cell_id = NEW.cell_id) THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.session.binding_invalid';
    END IF;
  ELSE
    IF ROW(NEW.tenant_id, NEW.id, NEW.session_id, NEW.user_id, NEW.membership_id, NEW.cell_id, NEW.created_at, NEW.idle_minutes, NEW.absolute_expires_at)
      IS DISTINCT FROM ROW(OLD.tenant_id, OLD.id, OLD.session_id, OLD.user_id, OLD.membership_id, OLD.cell_id, OLD.created_at, OLD.idle_minutes, OLD.absolute_expires_at) OR
      OLD.revoked_at IS NOT NULL OR NEW.last_seen_at < OLD.last_seen_at OR NEW.idle_expires_at < OLD.idle_expires_at THEN
      RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'iam.session.binding_immutable';
    END IF;
    IF NEW.revoked_at IS NOT NULL THEN
      IF cardinality(platform.current_company_ids()) <> 0 OR NEW.revoked_by::text IS DISTINCT FROM platform.current_principal() THEN
        RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'iam.session.revocation_actor_invalid';
      END IF;
      NEW.row_version := OLD.row_version + 1;
    ELSE
      IF NEW.user_id::text IS DISTINCT FROM platform.current_principal() OR NEW.row_version <> OLD.row_version OR
        OLD.idle_expires_at <= clock_timestamp() OR OLD.absolute_expires_at <= clock_timestamp() THEN
        RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'iam.session.binding_expired';
      END IF;
    END IF;
  END IF;
  RETURN NEW;
END $$;
REVOKE ALL ON FUNCTION identity.guard_session_tenant() FROM PUBLIC;
CREATE TRIGGER session_tenant_guard BEFORE INSERT OR UPDATE ON identity.session_tenant FOR EACH ROW EXECUTE FUNCTION identity.guard_session_tenant();

GRANT SELECT, INSERT, UPDATE ON identity.auth_session, identity.session_tenant TO erp_app;
GRANT SELECT, INSERT ON identity.session_security_event TO erp_app;
