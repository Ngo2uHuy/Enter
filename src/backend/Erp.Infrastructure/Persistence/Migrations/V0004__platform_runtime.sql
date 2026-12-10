-- capability: INT-04, OPS-05, CFG-01, CFG-08, FIN-03
-- V0004: idempotency (ARCH-TXN-06), outbox/stream/inbox (ARCH §5.1), audit append-only, numbering counter (BLUEPRINT §3),
-- durable job (OPS-05 lát S1), config_revision typed/CAS (CFG-01/08). Partition outbox/audit theo created_at từ migration đầu.
-- Bảng tenant-level dùng scope_key/subject_company_id để ghi company liên quan; phân loại tenant-shared vì worker xử lý theo tenant.

CREATE TABLE platform.idempotency_record (
  tenant_id uuid NOT NULL,
  scope_key text NOT NULL,
  principal text NOT NULL,
  operation text NOT NULL,
  idem_key text NOT NULL,
  request_hash text NOT NULL,
  status text NOT NULL,
  owner_token uuid NOT NULL,
  lease_until timestamptz NOT NULL,
  result jsonb,
  created_at timestamptz NOT NULL DEFAULT now(),
  completed_at timestamptz,
  expires_at timestamptz NOT NULL,
  -- scope_key = 'company:<uuid>' hoặc 'tenant': không có NULL trong khóa nên unique không bị hở (ARCH-TXN-06).
  CONSTRAINT idempotency_record_pk PRIMARY KEY (tenant_id, scope_key, principal, operation, idem_key),
  CONSTRAINT idempotency_record_status_ck CHECK (status IN ('in_progress', 'completed', 'failed')),
  CONSTRAINT idempotency_record_scope_ck CHECK (scope_key = 'tenant' OR scope_key ~ '^company:[0-9a-f-]{36}$'),
  CONSTRAINT idempotency_record_key_ck CHECK (char_length(idem_key) BETWEEN 8 AND 128),
  CONSTRAINT idempotency_record_terminal_ck CHECK (status = 'in_progress' OR (result IS NOT NULL AND completed_at IS NOT NULL))
);
CREATE INDEX idempotency_record_expiry_ix ON platform.idempotency_record (tenant_id, expires_at) WHERE status <> 'in_progress';

-- Producer sequence + lease theo (tenant, stream). stream_seq cấp trong transaction nguồn dưới row lock này.
CREATE TABLE platform.outbox_dispatch_stream (
  tenant_id uuid NOT NULL,
  stream_id text NOT NULL,
  subject_company_id uuid,
  last_produced_seq bigint NOT NULL DEFAULT 0,
  last_confirmed_seq bigint NOT NULL DEFAULT 0,
  lease_token uuid,
  lease_until timestamptz,
  attempts bigint NOT NULL DEFAULT 0,
  next_attempt_at timestamptz NOT NULL DEFAULT now(),
  last_error_code text,
  dead_lettered_at timestamptz,
  updated_at timestamptz NOT NULL DEFAULT now(),
  CONSTRAINT outbox_dispatch_stream_pk PRIMARY KEY (tenant_id, stream_id),
  CONSTRAINT outbox_dispatch_stream_seq_ck CHECK (last_confirmed_seq >= 0 AND last_confirmed_seq <= last_produced_seq)
);
-- Pending discovery theo stream (không theo created_at lookback), nên commit muộn vẫn được phát (ARCH §5.1).
CREATE INDEX outbox_dispatch_stream_pending_ix ON platform.outbox_dispatch_stream (tenant_id, next_attempt_at)
  WHERE last_confirmed_seq < last_produced_seq AND dead_lettered_at IS NULL;

CREATE TABLE platform.outbox (
  tenant_id uuid NOT NULL,
  created_at timestamptz NOT NULL,
  event_id uuid NOT NULL,
  subject_company_id uuid,
  event_type text NOT NULL,
  schema_version bigint NOT NULL,
  stream_id text NOT NULL,
  stream_seq bigint NOT NULL,
  aggregate_type text NOT NULL,
  aggregate_id uuid NOT NULL,
  aggregate_version bigint NOT NULL,
  occurred_at timestamptz NOT NULL,
  correlation_id text NOT NULL,
  causation_id uuid,
  payload jsonb NOT NULL,
  published_at timestamptz,
  CONSTRAINT outbox_pk PRIMARY KEY (tenant_id, created_at, event_id),
  CONSTRAINT outbox_seq_ck CHECK (stream_seq > 0)
) PARTITION BY RANGE (created_at);
-- Uniqueness (tenant, stream, seq) do counter của outbox_dispatch_stream đảm bảo (partition key không thể nằm trong khóa này).
CREATE INDEX outbox_stream_seq_ix ON platform.outbox (tenant_id, stream_id, stream_seq);
SELECT platform.ensure_monthly_timestamptz_partitions('platform.outbox', DATE '2026-01-01', 36);

CREATE TABLE platform.inbox (
  tenant_id uuid NOT NULL,
  consumer text NOT NULL,
  event_id uuid NOT NULL,
  stream_id text NOT NULL,
  stream_seq bigint NOT NULL,
  processed_at timestamptz NOT NULL DEFAULT now(),
  CONSTRAINT inbox_pk PRIMARY KEY (tenant_id, consumer, event_id)
);

CREATE TABLE platform.inbox_checkpoint (
  tenant_id uuid NOT NULL,
  consumer text NOT NULL,
  stream_id text NOT NULL,
  last_seq bigint NOT NULL DEFAULT 0,
  updated_at timestamptz NOT NULL DEFAULT now(),
  CONSTRAINT inbox_checkpoint_pk PRIMARY KEY (tenant_id, consumer, stream_id)
);

-- Audit append-only; content_hash là bằng chứng chỉnh sửa tối thiểu (hash chain/WORM export thuộc GRC/OPS về sau).
CREATE TABLE platform.audit_event (
  tenant_id uuid NOT NULL,
  created_at timestamptz NOT NULL,
  id uuid NOT NULL,
  subject_company_id uuid,
  actor_user_id uuid,
  actor_client_id text,
  action text NOT NULL,
  resource_type text NOT NULL,
  resource_id uuid NOT NULL,
  capability_id text,
  reason text,
  correlation_id text NOT NULL,
  before_data jsonb,
  after_data jsonb,
  content_hash text NOT NULL,
  CONSTRAINT audit_event_pk PRIMARY KEY (tenant_id, created_at, id),
  CONSTRAINT audit_event_actor_ck CHECK (actor_user_id IS NOT NULL OR actor_client_id IS NOT NULL)
) PARTITION BY RANGE (created_at);
CREATE INDEX audit_event_resource_ix ON platform.audit_event (tenant_id, resource_type, resource_id, created_at);
SELECT platform.ensure_monthly_timestamptz_partitions('platform.audit_event', DATE '2026-01-01', 36);

-- Counter số chứng từ liên tục (không SEQUENCE). Khóa FOR UPDATE cuối cùng trong transaction posting.
CREATE TABLE platform.numbering_counter (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  doc_type text NOT NULL,
  series text NOT NULL,
  period_key text NOT NULL,
  next_number bigint NOT NULL DEFAULT 1,
  row_version bigint NOT NULL DEFAULT 1,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  CONSTRAINT numbering_counter_pk PRIMARY KEY (tenant_id, company_id, doc_type, series, period_key),
  CONSTRAINT numbering_counter_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT numbering_counter_next_ck CHECK (next_number > 0)
);

CREATE TABLE platform.job (
  tenant_id uuid NOT NULL,
  id uuid NOT NULL,
  job_type text NOT NULL,
  subject_company_id uuid,
  initiated_by uuid,
  payload jsonb NOT NULL,
  status text NOT NULL DEFAULT 'queued',
  run_after timestamptz NOT NULL DEFAULT now(),
  attempts bigint NOT NULL DEFAULT 0,
  max_attempts bigint NOT NULL DEFAULT 5,
  lease_token uuid,
  lease_until timestamptz,
  last_error_code text,
  dedup_key text,
  correlation_id text NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  completed_at timestamptz,
  CONSTRAINT job_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT job_status_ck CHECK (status IN ('queued', 'running', 'succeeded', 'failed', 'dead', 'cancelled')),
  CONSTRAINT job_attempts_ck CHECK (attempts >= 0 AND max_attempts BETWEEN 1 AND 100)
);
CREATE UNIQUE INDEX job_dedup_uq ON platform.job (tenant_id, job_type, dedup_key) WHERE dedup_key IS NOT NULL;
CREATE INDEX job_due_ix ON platform.job (tenant_id, run_after) WHERE status IN ('queued', 'running');

-- Config registry typed (ADR-011): value hoặc secret_ref (không lưu secret), CAS theo base_revision, checksum bind approval.
CREATE TABLE configuration.config_revision (
  tenant_id uuid NOT NULL,
  id uuid NOT NULL,
  config_key text NOT NULL,
  scope_type text NOT NULL,
  scope_ref uuid NOT NULL,
  revision bigint NOT NULL,
  base_revision bigint NOT NULL,
  schema_version bigint NOT NULL,
  value jsonb,
  secret_ref text,
  status text NOT NULL,
  effective_from timestamptz NOT NULL,
  checksum text NOT NULL,
  created_by uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  approved_by uuid,
  approved_at timestamptz,
  CONSTRAINT config_revision_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT config_revision_uq UNIQUE (tenant_id, config_key, scope_type, scope_ref, revision),
  CONSTRAINT config_revision_scope_ck CHECK (scope_type IN ('tenant', 'company')),
  CONSTRAINT config_revision_cas_ck CHECK (revision = base_revision + 1),
  CONSTRAINT config_revision_value_ck CHECK ((value IS NULL) <> (secret_ref IS NULL)),
  CONSTRAINT config_revision_status_ck CHECK (status IN ('pending_approval', 'active', 'superseded', 'rejected')),
  CONSTRAINT config_revision_approval_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);
CREATE INDEX config_revision_lookup_ix ON configuration.config_revision (tenant_id, config_key, scope_type, scope_ref, revision DESC)
  WHERE status = 'active';

ALTER TABLE platform.idempotency_record ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.idempotency_record FORCE ROW LEVEL SECURITY;
CREATE POLICY idempotency_record_tenant_isolation ON platform.idempotency_record
  USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE platform.outbox_dispatch_stream ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.outbox_dispatch_stream FORCE ROW LEVEL SECURITY;
CREATE POLICY outbox_dispatch_stream_tenant_isolation ON platform.outbox_dispatch_stream
  USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE platform.outbox ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.outbox FORCE ROW LEVEL SECURITY;
CREATE POLICY outbox_tenant_isolation ON platform.outbox
  USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE platform.inbox ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.inbox FORCE ROW LEVEL SECURITY;
CREATE POLICY inbox_tenant_isolation ON platform.inbox
  USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE platform.inbox_checkpoint ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.inbox_checkpoint FORCE ROW LEVEL SECURITY;
CREATE POLICY inbox_checkpoint_tenant_isolation ON platform.inbox_checkpoint
  USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE platform.audit_event ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.audit_event FORCE ROW LEVEL SECURITY;
CREATE POLICY audit_event_tenant_isolation ON platform.audit_event
  USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE platform.numbering_counter ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.numbering_counter FORCE ROW LEVEL SECURITY;
CREATE POLICY numbering_counter_company_isolation ON platform.numbering_counter
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE platform.job ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.job FORCE ROW LEVEL SECURITY;
CREATE POLICY job_tenant_isolation ON platform.job
  USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE configuration.config_revision ENABLE ROW LEVEL SECURITY;
ALTER TABLE configuration.config_revision FORCE ROW LEVEL SECURITY;
CREATE POLICY config_revision_tenant_isolation ON configuration.config_revision
  USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

GRANT SELECT, INSERT, UPDATE, DELETE ON platform.idempotency_record TO erp_app;
GRANT SELECT, INSERT, UPDATE ON platform.outbox_dispatch_stream, platform.inbox_checkpoint, platform.numbering_counter, platform.job TO erp_app;
GRANT SELECT, INSERT ON platform.outbox, platform.inbox TO erp_app;
-- Dispatcher chỉ đánh dấu published_at; nội dung event bất biến.
GRANT UPDATE (published_at) ON platform.outbox TO erp_app;
-- Audit append-only: không UPDATE/DELETE cho runtime.
GRANT SELECT, INSERT ON platform.audit_event TO erp_app;
GRANT SELECT, INSERT, UPDATE ON configuration.config_revision TO erp_app;
GRANT SELECT ON platform.audit_event TO erp_report;
