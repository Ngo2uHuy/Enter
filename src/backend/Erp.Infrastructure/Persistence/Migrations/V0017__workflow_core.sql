-- capability: WFL-01, WFL-02, WFL-04
-- adr: ADR-003, ADR-004, ADR-013, ADR-015
-- V0017: lõi workflow phê duyệt theo ngưỡng N0/N1/N2 (WFL-01/02) và ủy quyền duyệt có hạn & SoD (WFL-04, D1/D2/D10).

CREATE SCHEMA IF NOT EXISTS workflow AUTHORIZATION erp_owner;
GRANT USAGE ON SCHEMA workflow TO erp_app, erp_report;

CREATE TABLE workflow.approval_policy (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  document_type text NOT NULL,
  revision bigint NOT NULL DEFAULT 1,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  n0_amount numeric(28,8) NOT NULL DEFAULT 0,
  n1_amount numeric(28,8) NOT NULL,
  n2_amount numeric(28,8) NOT NULL,
  level1_role_code text NOT NULL DEFAULT 'KTT',
  level2_role_code text NOT NULL DEFAULT 'GD',
  level3_role_code text NOT NULL DEFAULT 'ApproverL3',
  require_step_up_above_n1 boolean NOT NULL DEFAULT true,
  status text NOT NULL DEFAULT 'pending_approval',
  proposed_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  approved_at timestamptz,
  checksum text NOT NULL,
  reason text NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT approval_policy_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT approval_policy_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT approval_policy_rev_uq UNIQUE (tenant_id, company_id, document_type, revision),
  CONSTRAINT approval_policy_thresholds_ck CHECK (n0_amount = 0 AND n1_amount > 0 AND n2_amount >= n1_amount),
  CONSTRAINT approval_policy_status_ck CHECK (status IN ('pending_approval', 'active', 'superseded', 'rejected')),
  CONSTRAINT approval_policy_approval_ck CHECK (status <> 'active' OR (approved_by IS NOT NULL AND approved_at IS NOT NULL AND approved_by <> proposed_by))
);
CREATE UNIQUE INDEX approval_policy_active_uq ON workflow.approval_policy (tenant_id, company_id, document_type) WHERE status = 'active';

CREATE TABLE workflow.approval_delegation (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  delegator_user_id uuid NOT NULL REFERENCES identity.user_account (id),
  delegate_user_id uuid NOT NULL REFERENCES identity.user_account (id),
  document_types text[] NOT NULL,
  max_amount numeric(28,8) NOT NULL,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  starts_at timestamptz NOT NULL,
  ends_at timestamptz NOT NULL,
  status text NOT NULL DEFAULT 'active',
  reason text NOT NULL,
  revoked_by uuid REFERENCES identity.user_account (id),
  revoked_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT approval_delegation_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT approval_delegation_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT approval_delegation_actor_ck CHECK (delegator_user_id <> delegate_user_id),
  CONSTRAINT approval_delegation_window_ck CHECK (ends_at > starts_at AND ends_at <= starts_at + interval '30 days'),
  CONSTRAINT approval_delegation_amount_ck CHECK (max_amount > 0),
  CONSTRAINT approval_delegation_status_ck CHECK (status IN ('active', 'revoked', 'expired')),
  CONSTRAINT approval_delegation_doc_types_ck CHECK (cardinality(document_types) >= 1)
);
CREATE INDEX approval_delegation_lookup_ix ON workflow.approval_delegation (tenant_id, company_id, delegate_user_id, status, ends_at);

CREATE TABLE workflow.approval_instance (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  document_type text NOT NULL,
  document_id uuid NOT NULL,
  document_version bigint NOT NULL,
  document_checksum text NOT NULL,
  gross_amount numeric(28,8) NOT NULL,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  approval_rate numeric(28,12) NOT NULL DEFAULT 1,
  gross_amount_vnd numeric(28,8) NOT NULL,
  policy_id uuid,
  required_levels bigint NOT NULL,
  current_level bigint NOT NULL DEFAULT 1,
  state text NOT NULL DEFAULT 'pending',
  submitted_by uuid NOT NULL REFERENCES identity.user_account (id),
  submitted_at timestamptz NOT NULL DEFAULT now(),
  completed_at timestamptz,
  reason text,
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT approval_instance_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT approval_instance_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT approval_instance_policy_fk FOREIGN KEY (tenant_id, company_id, policy_id) REFERENCES workflow.approval_policy (tenant_id, company_id, id),
  CONSTRAINT approval_instance_levels_ck CHECK (required_levels BETWEEN 1 AND 3 AND current_level BETWEEN 1 AND 4),
  CONSTRAINT approval_instance_amount_ck CHECK (gross_amount >= 0 AND gross_amount_vnd >= 0 AND approval_rate > 0),
  CONSTRAINT approval_instance_state_ck CHECK (state IN ('pending', 'approved', 'rejected', 'cancelled', 'invalidated'))
);
CREATE UNIQUE INDEX approval_instance_active_doc_uq ON workflow.approval_instance (tenant_id, company_id, document_type, document_id, document_version)
  WHERE state = 'pending';
CREATE INDEX approval_instance_queue_ix ON workflow.approval_instance (tenant_id, company_id, state, submitted_at DESC);

CREATE TABLE workflow.approval_step (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  instance_id uuid NOT NULL,
  level_no bigint NOT NULL,
  required_role_code text NOT NULL,
  state text NOT NULL DEFAULT 'pending',
  actor_user_id uuid REFERENCES identity.user_account (id),
  delegator_user_id uuid REFERENCES identity.user_account (id),
  delegation_id uuid,
  decision_reason text,
  decided_at timestamptz,
  CONSTRAINT approval_step_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT approval_step_instance_fk FOREIGN KEY (tenant_id, company_id, instance_id) REFERENCES workflow.approval_instance (tenant_id, company_id, id),
  CONSTRAINT approval_step_delegation_fk FOREIGN KEY (tenant_id, company_id, delegation_id) REFERENCES workflow.approval_delegation (tenant_id, company_id, id),
  CONSTRAINT approval_step_level_uq UNIQUE (tenant_id, company_id, instance_id, level_no),
  CONSTRAINT approval_step_level_ck CHECK (level_no BETWEEN 1 AND 3),
  CONSTRAINT approval_step_state_ck CHECK (state IN ('pending', 'approved', 'rejected', 'skipped')),
  CONSTRAINT approval_step_delegate_ck CHECK (actor_user_id IS NULL OR delegator_user_id IS NULL OR actor_user_id <> delegator_user_id)
);

CREATE FUNCTION workflow.guard_sod_self_approval() RETURNS trigger
LANGUAGE plpgsql
SET search_path = workflow, pg_catalog
AS $$
DECLARE
  v_submitted_by uuid;
BEGIN
  IF NEW.state IN ('approved', 'rejected') THEN
    SELECT submitted_by INTO v_submitted_by
    FROM workflow.approval_instance
    WHERE tenant_id = NEW.tenant_id AND company_id = NEW.company_id AND id = NEW.instance_id;
    IF NEW.actor_user_id IS NULL THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'wfl.step.actor_required';
    END IF;
    IF NEW.actor_user_id = v_submitted_by OR (NEW.delegator_user_id IS NOT NULL AND NEW.delegator_user_id = v_submitted_by) THEN
      RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'iam.sod.same_actor';
    END IF;
  END IF;
  RETURN NEW;
END
$$;
REVOKE ALL ON FUNCTION workflow.guard_sod_self_approval() FROM PUBLIC;
CREATE TRIGGER workflow_step_sod_guard BEFORE INSERT OR UPDATE ON workflow.approval_step
  FOR EACH ROW EXECUTE FUNCTION workflow.guard_sod_self_approval();

ALTER TABLE workflow.approval_policy ENABLE ROW LEVEL SECURITY;
ALTER TABLE workflow.approval_policy FORCE ROW LEVEL SECURITY;
CREATE POLICY approval_policy_company_iso ON workflow.approval_policy
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE workflow.approval_delegation ENABLE ROW LEVEL SECURITY;
ALTER TABLE workflow.approval_delegation FORCE ROW LEVEL SECURITY;
CREATE POLICY approval_delegation_company_iso ON workflow.approval_delegation
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE workflow.approval_instance ENABLE ROW LEVEL SECURITY;
ALTER TABLE workflow.approval_instance FORCE ROW LEVEL SECURITY;
CREATE POLICY approval_instance_company_iso ON workflow.approval_instance
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE workflow.approval_step ENABLE ROW LEVEL SECURITY;
ALTER TABLE workflow.approval_step FORCE ROW LEVEL SECURITY;
CREATE POLICY approval_step_company_iso ON workflow.approval_step
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

GRANT SELECT, INSERT, UPDATE ON workflow.approval_policy, workflow.approval_delegation, workflow.approval_instance, workflow.approval_step TO erp_app;
GRANT SELECT ON workflow.approval_policy, workflow.approval_delegation, workflow.approval_instance, workflow.approval_step TO erp_report;
