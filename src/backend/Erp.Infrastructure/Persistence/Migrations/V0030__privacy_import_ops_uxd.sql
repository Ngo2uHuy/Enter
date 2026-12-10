-- capability: GRC-09, INT-01, INT-04, OPS-01, OPS-02, OPS-03, OPS-04, OPS-05, OPS-06, OPS-08, UXD-03, UXD-12
-- adr: ADR-003, ADR-005, ADR-006, ADR-011, ADR-013
-- V0030: bảo vệ dữ liệu cá nhân (GRC-09 Luật 91/2025), import/export dry-run (INT-01),
-- vận hành nền tảng (OPS-02/03/04/06/08) và workspace/onboarding theo quyền (UXD-03/12).

CREATE SCHEMA IF NOT EXISTS governance AUTHORIZATION erp_owner;
GRANT USAGE ON SCHEMA governance TO erp_app, erp_report;

CREATE TABLE governance.privacy_consent (
  tenant_id uuid NOT NULL,
  id uuid NOT NULL,
  subject_ref text NOT NULL,
  purpose_code text NOT NULL,
  consent_version text NOT NULL,
  granted boolean NOT NULL DEFAULT true,
  proof_hash text NOT NULL,
  recorded_by uuid NOT NULL REFERENCES identity.user_account (id),
  recorded_at timestamptz NOT NULL DEFAULT now(),
  withdrawn_at timestamptz,
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT grc_con_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT grc_con_tenant_fk FOREIGN KEY (tenant_id) REFERENCES platform.tenant (id)
);

CREATE TABLE governance.privacy_dsr (
  tenant_id uuid NOT NULL,
  id uuid NOT NULL,
  request_no text NOT NULL,
  subject_ref text NOT NULL,
  request_kind text NOT NULL,
  preserves_statutory_finance boolean NOT NULL DEFAULT true,
  sla_due_at timestamptz NOT NULL,
  status text NOT NULL DEFAULT 'open',
  resolution_note text,
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT grc_dsr_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT grc_dsr_tenant_fk FOREIGN KEY (tenant_id) REFERENCES platform.tenant (id),
  CONSTRAINT grc_dsr_no_uq UNIQUE (tenant_id, request_no),
  CONSTRAINT grc_dsr_kind_ck CHECK (request_kind IN ('access', 'rectify', 'erase', 'export')),
  CONSTRAINT grc_dsr_status_ck CHECK (status IN ('open', 'verified', 'approved', 'completed', 'rejected')),
  CONSTRAINT grc_dsr_stat_ck CHECK (preserves_statutory_finance = true),
  CONSTRAINT grc_dsr_sod_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);

CREATE TABLE governance.privacy_breach (
  tenant_id uuid NOT NULL,
  id uuid NOT NULL,
  incident_no text NOT NULL,
  severity text NOT NULL,
  affected_summary text NOT NULL,
  discovered_at timestamptz NOT NULL,
  notify_deadline_at timestamptz NOT NULL,
  status text NOT NULL DEFAULT 'recorded',
  recorded_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  notified_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT grc_br_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT grc_br_tenant_fk FOREIGN KEY (tenant_id) REFERENCES platform.tenant (id),
  CONSTRAINT grc_br_no_uq UNIQUE (tenant_id, incident_no),
  CONSTRAINT grc_br_sev_ck CHECK (severity IN ('low', 'medium', 'high', 'critical')),
  CONSTRAINT grc_br_status_ck CHECK (status IN ('recorded', 'approved', 'notified')),
  CONSTRAINT grc_br_sod_ck CHECK (approved_by IS NULL OR approved_by <> recorded_by)
);

CREATE TABLE governance.privacy_dpa (
  tenant_id uuid NOT NULL,
  id uuid NOT NULL,
  processor_name text NOT NULL,
  role_kind text NOT NULL,
  scope_summary text NOT NULL,
  signed_date date NOT NULL,
  status text NOT NULL DEFAULT 'active',
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT grc_dpa_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT grc_dpa_tenant_fk FOREIGN KEY (tenant_id) REFERENCES platform.tenant (id),
  CONSTRAINT grc_dpa_role_ck CHECK (role_kind IN ('controller', 'processor', 'sub_processor')),
  CONSTRAINT grc_dpa_status_ck CHECK (status IN ('active', 'retired'))
);

CREATE TABLE integration.import_job (
  tenant_id uuid NOT NULL,
  id uuid NOT NULL,
  entity_type text NOT NULL,
  template_code text NOT NULL,
  source_filename text NOT NULL,
  source_sha256 text NOT NULL,
  mode text NOT NULL DEFAULT 'dry_run',
  total_rows bigint NOT NULL DEFAULT 0,
  error_rows bigint NOT NULL DEFAULT 0,
  errors_json jsonb NOT NULL DEFAULT '[]'::jsonb,
  status text NOT NULL DEFAULT 'dry_run_ok',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  committed_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT int_imp_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT int_imp_tenant_fk FOREIGN KEY (tenant_id) REFERENCES platform.tenant (id),
  CONSTRAINT int_imp_mode_ck CHECK (mode IN ('dry_run', 'commit')),
  CONSTRAINT int_imp_cnt_ck CHECK (total_rows >= 0 AND error_rows >= 0 AND error_rows <= total_rows),
  CONSTRAINT int_imp_status_ck CHECK (status IN ('dry_run_ok', 'dry_run_failed', 'committed'))
);


CREATE TABLE platform.ops_alert_rule (
  tenant_id uuid NOT NULL,
  id uuid NOT NULL,
  metric_key text NOT NULL,
  threshold_text text NOT NULL,
  owner_team text NOT NULL,
  status text NOT NULL DEFAULT 'active',
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT ops_alert_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT ops_alert_tenant_fk FOREIGN KEY (tenant_id) REFERENCES platform.tenant (id),
  CONSTRAINT ops_alert_status_ck CHECK (status IN ('active', 'muted'))
);

CREATE TABLE platform.ops_backup_restore (
  tenant_id uuid NOT NULL,
  id uuid NOT NULL,
  backup_ref text NOT NULL,
  pitr_target_at timestamptz NOT NULL,
  checksum_sha256 text NOT NULL,
  status text NOT NULL DEFAULT 'requested',
  requested_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  executed_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT ops_br_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT ops_br_tenant_fk FOREIGN KEY (tenant_id) REFERENCES platform.tenant (id),
  CONSTRAINT ops_br_status_ck CHECK (status IN ('requested', 'approved', 'verified')),
  CONSTRAINT ops_br_sod_app_ck CHECK (approved_by IS NULL OR approved_by <> requested_by),
  CONSTRAINT ops_br_sod_exec_ck CHECK (executed_by IS NULL OR executed_by <> requested_by)
);

CREATE TABLE platform.ops_quota_policy (
  tenant_id uuid NOT NULL,
  id uuid NOT NULL,
  rpm_limit bigint NOT NULL DEFAULT 600,
  burst_limit bigint NOT NULL DEFAULT 100,
  concurrency_limit bigint NOT NULL DEFAULT 32,
  updated_by uuid NOT NULL REFERENCES identity.user_account (id),
  updated_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT ops_quota_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT ops_quota_tenant_fk FOREIGN KEY (tenant_id) REFERENCES platform.tenant (id),
  CONSTRAINT ops_quota_tenant_uq UNIQUE (tenant_id),
  CONSTRAINT ops_quota_pos_ck CHECK (rpm_limit > 0 AND burst_limit > 0 AND concurrency_limit > 0)
);

CREATE TABLE platform.ops_failover_drill (
  tenant_id uuid NOT NULL,
  id uuid NOT NULL,
  cell_id text NOT NULL,
  target_region text NOT NULL,
  mode text NOT NULL DEFAULT 'ha_sync_az',
  rpo_target_sec bigint NOT NULL DEFAULT 0,
  rto_target_sec bigint NOT NULL DEFAULT 300,
  fencing_token text NOT NULL,
  status text NOT NULL DEFAULT 'requested',
  requested_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT ops_fo_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT ops_fo_tenant_fk FOREIGN KEY (tenant_id) REFERENCES platform.tenant (id),
  CONSTRAINT ops_fo_mode_ck CHECK (mode IN ('ha_sync_az', 'dr_region')),
  CONSTRAINT ops_fo_status_ck CHECK (status IN ('requested', 'approved', 'executed')),
  CONSTRAINT ops_fo_sod_ck CHECK (approved_by IS NULL OR approved_by <> requested_by)
);

CREATE TABLE platform.ops_security_evidence (
  tenant_id uuid NOT NULL,
  id uuid NOT NULL,
  artifact_kind text NOT NULL,
  artifact_ref text NOT NULL,
  blocker_count bigint NOT NULL DEFAULT 0,
  exception_reason text,
  exception_expires_at timestamptz,
  status text NOT NULL DEFAULT 'clean',
  recorded_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT ops_sec_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT ops_sec_tenant_fk FOREIGN KEY (tenant_id) REFERENCES platform.tenant (id),
  CONSTRAINT ops_sec_kind_ck CHECK (artifact_kind IN ('sast', 'sca', 'secret_scan', 'sbom', 'license')),
  CONSTRAINT ops_sec_status_ck CHECK (status IN ('clean', 'blocked', 'exception_approved')),
  CONSTRAINT ops_sec_sod_ck CHECK (approved_by IS NULL OR approved_by <> recorded_by)
);

CREATE TABLE platform.ux_workspace_preference (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  user_id uuid NOT NULL REFERENCES identity.user_account (id),
  density text NOT NULL DEFAULT 'comfortable',
  pinned_routes_json jsonb NOT NULL DEFAULT '[]'::jsonb,
  onboarding_steps_json jsonb NOT NULL DEFAULT '[]'::jsonb,
  updated_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT ux_pref_pk PRIMARY KEY (tenant_id, company_id, user_id),
  CONSTRAINT ux_pref_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT ux_pref_density_ck CHECK (density IN ('comfortable', 'compact'))
);


ALTER TABLE governance.privacy_consent ENABLE ROW LEVEL SECURITY;
ALTER TABLE governance.privacy_consent FORCE ROW LEVEL SECURITY;
CREATE POLICY grc_con_tenant_iso ON governance.privacy_consent USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE governance.privacy_dsr ENABLE ROW LEVEL SECURITY;
ALTER TABLE governance.privacy_dsr FORCE ROW LEVEL SECURITY;
CREATE POLICY grc_dsr_tenant_iso ON governance.privacy_dsr USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE governance.privacy_breach ENABLE ROW LEVEL SECURITY;
ALTER TABLE governance.privacy_breach FORCE ROW LEVEL SECURITY;
CREATE POLICY grc_br_tenant_iso ON governance.privacy_breach USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE governance.privacy_dpa ENABLE ROW LEVEL SECURITY;
ALTER TABLE governance.privacy_dpa FORCE ROW LEVEL SECURITY;
CREATE POLICY grc_dpa_tenant_iso ON governance.privacy_dpa USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE integration.import_job ENABLE ROW LEVEL SECURITY;
ALTER TABLE integration.import_job FORCE ROW LEVEL SECURITY;
CREATE POLICY int_imp_tenant_iso ON integration.import_job USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE platform.ops_alert_rule ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.ops_alert_rule FORCE ROW LEVEL SECURITY;
CREATE POLICY ops_alert_tenant_iso ON platform.ops_alert_rule USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE platform.ops_backup_restore ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.ops_backup_restore FORCE ROW LEVEL SECURITY;
CREATE POLICY ops_br_tenant_iso ON platform.ops_backup_restore USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE platform.ops_quota_policy ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.ops_quota_policy FORCE ROW LEVEL SECURITY;
CREATE POLICY ops_quota_tenant_iso ON platform.ops_quota_policy USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE platform.ops_failover_drill ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.ops_failover_drill FORCE ROW LEVEL SECURITY;
CREATE POLICY ops_fo_tenant_iso ON platform.ops_failover_drill USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE platform.ops_security_evidence ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.ops_security_evidence FORCE ROW LEVEL SECURITY;
CREATE POLICY ops_sec_tenant_iso ON platform.ops_security_evidence USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE platform.ux_workspace_preference ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.ux_workspace_preference FORCE ROW LEVEL SECURITY;
CREATE POLICY ux_pref_company_iso ON platform.ux_workspace_preference USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

GRANT SELECT, INSERT, UPDATE ON governance.privacy_consent, governance.privacy_dsr, governance.privacy_breach, governance.privacy_dpa,
  integration.import_job, platform.ops_alert_rule, platform.ops_backup_restore, platform.ops_quota_policy,
  platform.ops_failover_drill, platform.ops_security_evidence, platform.ux_workspace_preference TO erp_app;
GRANT SELECT ON governance.privacy_consent, governance.privacy_dsr, governance.privacy_breach, governance.privacy_dpa,
  integration.import_job, platform.ops_alert_rule, platform.ops_backup_restore, platform.ops_quota_policy,
  platform.ops_failover_drill, platform.ops_security_evidence, platform.ux_workspace_preference TO erp_report;
