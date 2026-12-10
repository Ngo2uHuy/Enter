-- capability: CFG-11, CFG-13
-- adr: ADR-011, ADR-015
-- V0015: bản chụp chính sách bất biến cho chứng từ/in-flight (CFG-11) và metadata tham chiếu bí mật (CFG-13).

CREATE TABLE configuration.policy_snapshot (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  document_type text NOT NULL,
  document_id uuid NOT NULL,
  snapshot_hash text NOT NULL,
  payload jsonb NOT NULL,
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  CONSTRAINT policy_snapshot_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT policy_snapshot_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT policy_snapshot_hash_ck CHECK (snapshot_hash ~ '^[0-9a-f]{64}$'),
  CONSTRAINT policy_snapshot_doc_type_ck CHECK (length(btrim(document_type)) BETWEEN 2 AND 80)
);
CREATE INDEX policy_snapshot_doc_ix ON configuration.policy_snapshot (tenant_id, company_id, document_type, document_id, created_at DESC);

CREATE TABLE configuration.inflight_migration (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  document_type text NOT NULL,
  document_id uuid NOT NULL,
  document_state text NOT NULL,
  from_snapshot_id uuid NOT NULL,
  to_snapshot_id uuid NOT NULL,
  migrated_by uuid NOT NULL REFERENCES identity.user_account (id),
  reason text NOT NULL,
  migrated_at timestamptz NOT NULL DEFAULT clock_timestamp(),
  CONSTRAINT inflight_migration_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT inflight_migration_from_fk FOREIGN KEY (tenant_id, company_id, from_snapshot_id) REFERENCES configuration.policy_snapshot (tenant_id, company_id, id),
  CONSTRAINT inflight_migration_to_fk FOREIGN KEY (tenant_id, company_id, to_snapshot_id) REFERENCES configuration.policy_snapshot (tenant_id, company_id, id),
  CONSTRAINT inflight_migration_state_ck CHECK (document_state IN ('draft', 'submitted')),
  CONSTRAINT inflight_migration_diff_ck CHECK (from_snapshot_id <> to_snapshot_id),
  CONSTRAINT inflight_migration_reason_ck CHECK (length(btrim(reason)) BETWEEN 1 AND 500)
);

CREATE TABLE configuration.secret_reference (
  tenant_id uuid NOT NULL REFERENCES platform.tenant (id),
  id uuid NOT NULL,
  code text NOT NULL,
  name text NOT NULL,
  provider text NOT NULL,
  vault_uri text NOT NULL,
  owner_role text NOT NULL,
  key_version bigint NOT NULL DEFAULT 1,
  rotation_days bigint NOT NULL DEFAULT 90,
  last_rotated_at timestamptz NOT NULL DEFAULT now(),
  expires_at timestamptz,
  state text NOT NULL DEFAULT 'active',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  updated_by uuid NOT NULL REFERENCES identity.user_account (id),
  reason text NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT secret_ref_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT secret_ref_code_uq UNIQUE (tenant_id, code),
  CONSTRAINT secret_ref_provider_ck CHECK (provider IN ('vault', 'kms', 'hsm', 'env_ref')),
  CONSTRAINT secret_ref_uri_ck CHECK (vault_uri ~ '^(vault|kms|hsm|env)://[A-Za-z0-9._:/-]+$' AND length(vault_uri) <= 500),
  CONSTRAINT secret_ref_rotation_ck CHECK (rotation_days BETWEEN 1 AND 365 AND key_version >= 1),
  CONSTRAINT secret_ref_state_ck CHECK (state IN ('active', 'revoked')),
  CONSTRAINT secret_ref_reason_ck CHECK (length(btrim(reason)) BETWEEN 1 AND 500)
);

CREATE TABLE configuration.secret_access_event (
  tenant_id uuid NOT NULL REFERENCES platform.tenant (id),
  id uuid NOT NULL,
  secret_id uuid NOT NULL,
  actor_user_id uuid NOT NULL REFERENCES identity.user_account (id),
  ticket_ref text NOT NULL,
  reason text NOT NULL,
  lease_minutes bigint NOT NULL,
  expires_at timestamptz NOT NULL,
  created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
  CONSTRAINT secret_access_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT secret_access_ref_fk FOREIGN KEY (tenant_id, secret_id) REFERENCES configuration.secret_reference (tenant_id, id),
  CONSTRAINT secret_access_lease_ck CHECK (lease_minutes BETWEEN 1 AND 15),
  CONSTRAINT secret_access_text_ck CHECK (length(btrim(ticket_ref)) BETWEEN 3 AND 100 AND length(btrim(reason)) BETWEEN 1 AND 500)
);

ALTER TABLE configuration.policy_snapshot ENABLE ROW LEVEL SECURITY;
ALTER TABLE configuration.policy_snapshot FORCE ROW LEVEL SECURITY;
CREATE POLICY policy_snapshot_company_isolation ON configuration.policy_snapshot
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE configuration.inflight_migration ENABLE ROW LEVEL SECURITY;
ALTER TABLE configuration.inflight_migration FORCE ROW LEVEL SECURITY;
CREATE POLICY inflight_migration_company_isolation ON configuration.inflight_migration
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE configuration.secret_reference ENABLE ROW LEVEL SECURITY;
ALTER TABLE configuration.secret_reference FORCE ROW LEVEL SECURITY;
CREATE POLICY secret_ref_read ON configuration.secret_reference FOR SELECT USING (platform.tenant_visible(tenant_id));
CREATE POLICY secret_ref_write ON configuration.secret_reference FOR INSERT WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);
CREATE POLICY secret_ref_update ON configuration.secret_reference FOR UPDATE USING (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0)
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);

ALTER TABLE configuration.secret_access_event ENABLE ROW LEVEL SECURITY;
ALTER TABLE configuration.secret_access_event FORCE ROW LEVEL SECURITY;
CREATE POLICY secret_access_read ON configuration.secret_access_event FOR SELECT USING (platform.tenant_visible(tenant_id));
CREATE POLICY secret_access_insert ON configuration.secret_access_event FOR INSERT WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);

GRANT SELECT, INSERT ON configuration.policy_snapshot, configuration.inflight_migration, configuration.secret_access_event TO erp_app;
GRANT SELECT, INSERT, UPDATE ON configuration.secret_reference TO erp_app;
