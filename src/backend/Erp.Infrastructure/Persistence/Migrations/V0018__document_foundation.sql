-- capability: DOC-01, DOC-02, DOC-03, DOC-04, DOC-06
-- adr: ADR-003, ADR-009, ADR-013
-- V0018: nền tảng tài liệu (tệp đính kèm có version/quarantine/chặn xóa chứng từ posted, mẫu & snapshot in phát hành,
-- trao đổi/tác vụ gắn chứng từ theo ACL, tìm kiếm ACL-filtered, chứng thư tham chiếu Vault & ký số).

CREATE SCHEMA IF NOT EXISTS document AUTHORIZATION erp_owner;
GRANT USAGE ON SCHEMA document TO erp_app, erp_report;

CREATE TABLE document.file_asset (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  entity_type text NOT NULL,
  entity_id uuid NOT NULL,
  entity_posted boolean NOT NULL DEFAULT false,
  file_name text NOT NULL,
  content_type text NOT NULL,
  size_bytes bigint NOT NULL,
  sha256_hash text NOT NULL,
  storage_uri text NOT NULL,
  version_no bigint NOT NULL DEFAULT 1,
  classification text NOT NULL DEFAULT 'normal',
  scan_status text NOT NULL DEFAULT 'clean',
  status text NOT NULL DEFAULT 'active',
  uploaded_by uuid NOT NULL REFERENCES identity.user_account (id),
  uploaded_at timestamptz NOT NULL DEFAULT now(),
  deleted_by uuid REFERENCES identity.user_account (id),
  deleted_at timestamptz,
  delete_reason text,
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT file_asset_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT file_asset_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT file_asset_size_ck CHECK (size_bytes >= 0 AND size_bytes <= 26214400),
  CONSTRAINT file_asset_version_ck CHECK (version_no >= 1),
  CONSTRAINT file_asset_class_ck CHECK (classification IN ('normal', 'confidential', 'restricted')),
  CONSTRAINT file_asset_scan_ck CHECK (scan_status IN ('pending_scan', 'clean', 'quarantined')),
  CONSTRAINT file_asset_status_ck CHECK (status IN ('active', 'soft_deleted'))
);
CREATE INDEX file_asset_entity_ix ON document.file_asset (tenant_id, company_id, entity_type, entity_id, version_no DESC);
CREATE INDEX file_asset_search_ix ON document.file_asset (tenant_id, company_id, status, classification, uploaded_at DESC);

CREATE FUNCTION document.guard_posted_file_asset() RETURNS trigger
LANGUAGE plpgsql
SET search_path = pg_catalog
AS $$
BEGIN
  IF TG_OP = 'DELETE' THEN
    RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'doc.file.hard_delete_forbidden';
  END IF;
  IF OLD.entity_posted AND NEW.status = 'soft_deleted' THEN
    RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'doc.file.posted_delete_forbidden';
  END IF;
  RETURN NEW;
END
$$;
REVOKE ALL ON FUNCTION document.guard_posted_file_asset() FROM PUBLIC;
CREATE TRIGGER document_file_posted_guard BEFORE UPDATE OR DELETE ON document.file_asset
  FOR EACH ROW EXECUTE FUNCTION document.guard_posted_file_asset();

CREATE TABLE document.template (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  code text NOT NULL,
  name text NOT NULL,
  document_type text NOT NULL,
  version_no bigint NOT NULL DEFAULT 1,
  locale text NOT NULL DEFAULT 'vi-VN',
  template_body text NOT NULL,
  checksum text NOT NULL,
  status text NOT NULL DEFAULT 'draft',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  approved_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT doc_template_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT doc_template_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT doc_template_ver_uq UNIQUE (tenant_id, company_id, code, version_no),
  CONSTRAINT doc_template_status_ck CHECK (status IN ('draft', 'active', 'superseded')),
  CONSTRAINT doc_template_approval_ck CHECK (status <> 'active' OR (approved_by IS NOT NULL AND approved_at IS NOT NULL))
);

CREATE TABLE document.rendered_snapshot (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  entity_type text NOT NULL,
  entity_id uuid NOT NULL,
  template_id uuid NOT NULL,
  template_version bigint NOT NULL,
  rendered_sha256 text NOT NULL,
  storage_uri text NOT NULL,
  copy_count bigint NOT NULL DEFAULT 0,
  issued_by uuid NOT NULL REFERENCES identity.user_account (id),
  issued_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT doc_snapshot_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT doc_snapshot_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT doc_snapshot_template_fk FOREIGN KEY (tenant_id, company_id, template_id) REFERENCES document.template (tenant_id, company_id, id),
  CONSTRAINT doc_snapshot_copy_ck CHECK (copy_count >= 0)
);
CREATE INDEX doc_snapshot_entity_ix ON document.rendered_snapshot (tenant_id, company_id, entity_type, entity_id, issued_at DESC);

CREATE TABLE document.comment (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  entity_type text NOT NULL,
  entity_id uuid NOT NULL,
  body text NOT NULL,
  mentioned_user_ids uuid[] NOT NULL DEFAULT '{}'::uuid[],
  restricted boolean NOT NULL DEFAULT false,
  author_user_id uuid NOT NULL REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  CONSTRAINT doc_comment_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT doc_comment_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT doc_comment_body_ck CHECK (length(btrim(body)) BETWEEN 1 AND 4000)
);
CREATE INDEX doc_comment_entity_ix ON document.comment (tenant_id, company_id, entity_type, entity_id, created_at DESC);

CREATE TABLE document.task (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  entity_type text NOT NULL,
  entity_id uuid NOT NULL,
  title text NOT NULL,
  assigned_to uuid NOT NULL REFERENCES identity.user_account (id),
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  due_at timestamptz,
  status text NOT NULL DEFAULT 'open',
  completed_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT doc_task_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT doc_task_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT doc_task_status_ck CHECK (status IN ('open', 'in_progress', 'completed', 'cancelled'))
);
CREATE INDEX doc_task_assignee_ix ON document.task (tenant_id, company_id, assigned_to, status, due_at);

CREATE TABLE document.signing_certificate (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  provider_code text NOT NULL,
  certificate_serial text NOT NULL,
  subject_name text NOT NULL,
  issuer_name text NOT NULL,
  vault_key_ref text NOT NULL,
  signer_user_id uuid NOT NULL REFERENCES identity.user_account (id),
  valid_from timestamptz NOT NULL,
  valid_to timestamptz NOT NULL,
  status text NOT NULL DEFAULT 'pending_approval',
  configured_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  approved_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT doc_cert_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT doc_cert_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT doc_cert_serial_uq UNIQUE (tenant_id, company_id, provider_code, certificate_serial),
  CONSTRAINT doc_cert_valid_ck CHECK (valid_to > valid_from),
  CONSTRAINT doc_cert_status_ck CHECK (status IN ('pending_approval', 'active', 'revoked', 'expired')),
  CONSTRAINT doc_cert_approval_ck CHECK (status <> 'active' OR (approved_by IS NOT NULL AND approved_at IS NOT NULL AND approved_by <> configured_by)),
  CONSTRAINT doc_cert_ref_ck CHECK (vault_key_ref ~ '^(vault|hsm|kms)://')
);

CREATE TABLE document.signature_request (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  entity_type text NOT NULL,
  entity_id uuid NOT NULL,
  document_sha256 text NOT NULL,
  certificate_id uuid NOT NULL,
  provider_code text NOT NULL,
  provider_request_id text,
  status text NOT NULL DEFAULT 'pending',
  requested_by uuid NOT NULL REFERENCES identity.user_account (id),
  signed_by uuid REFERENCES identity.user_account (id),
  signed_at timestamptz,
  evidence_hash text,
  callback_dedup_key text,
  last_error_code text,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT doc_sig_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT doc_sig_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT doc_sig_cert_fk FOREIGN KEY (tenant_id, company_id, certificate_id) REFERENCES document.signing_certificate (tenant_id, company_id, id),
  CONSTRAINT doc_sig_status_ck CHECK (status IN ('pending', 'signed', 'failed', 'unknown'))
);
CREATE UNIQUE INDEX doc_sig_callback_uq ON document.signature_request (tenant_id, company_id, callback_dedup_key) WHERE callback_dedup_key IS NOT NULL;
CREATE INDEX doc_sig_entity_ix ON document.signature_request (tenant_id, company_id, entity_type, entity_id, created_at DESC);

ALTER TABLE document.file_asset ENABLE ROW LEVEL SECURITY;
ALTER TABLE document.file_asset FORCE ROW LEVEL SECURITY;
CREATE POLICY file_asset_company_iso ON document.file_asset
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE document.template ENABLE ROW LEVEL SECURITY;
ALTER TABLE document.template FORCE ROW LEVEL SECURITY;
CREATE POLICY doc_template_company_iso ON document.template
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE document.rendered_snapshot ENABLE ROW LEVEL SECURITY;
ALTER TABLE document.rendered_snapshot FORCE ROW LEVEL SECURITY;
CREATE POLICY doc_snapshot_company_iso ON document.rendered_snapshot
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE document.comment ENABLE ROW LEVEL SECURITY;
ALTER TABLE document.comment FORCE ROW LEVEL SECURITY;
CREATE POLICY doc_comment_company_iso ON document.comment
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE document.task ENABLE ROW LEVEL SECURITY;
ALTER TABLE document.task FORCE ROW LEVEL SECURITY;
CREATE POLICY doc_task_company_iso ON document.task
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE document.signing_certificate ENABLE ROW LEVEL SECURITY;
ALTER TABLE document.signing_certificate FORCE ROW LEVEL SECURITY;
CREATE POLICY doc_cert_company_iso ON document.signing_certificate
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE document.signature_request ENABLE ROW LEVEL SECURITY;
ALTER TABLE document.signature_request FORCE ROW LEVEL SECURITY;
CREATE POLICY doc_sig_company_iso ON document.signature_request
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

GRANT SELECT, INSERT, UPDATE ON document.file_asset, document.template, document.rendered_snapshot,
  document.task, document.signing_certificate, document.signature_request TO erp_app;
GRANT SELECT, INSERT ON document.comment TO erp_app;
GRANT SELECT ON document.file_asset, document.template, document.rendered_snapshot, document.comment,
  document.task, document.signing_certificate, document.signature_request TO erp_report;
