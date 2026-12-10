-- capability: INT-11
-- adr: ADR-003, ADR-004, ADR-013
-- V0021: số dư đầu kỳ và chuyển đổi SME (Q9, PM-120/121, VN-F03): GL opening nhập đủ một lần,
-- chi tiết AR/AP/INV/AST không post GL lần hai mà đối soát về control balances; khóa sau duyệt, mở khóa cần step-up (SOD-10).

CREATE TABLE integration.cutover_batch (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  ledger_id uuid NOT NULL,
  cutoff_date date NOT NULL,
  source_hash text NOT NULL,
  revision_no bigint NOT NULL DEFAULT 1,
  gl_total_debit numeric(28,8) NOT NULL DEFAULT 0,
  gl_total_credit numeric(28,8) NOT NULL DEFAULT 0,
  gl_journal_id uuid,
  reconciled boolean NOT NULL DEFAULT false,
  status text NOT NULL DEFAULT 'draft',
  prepared_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  approved_at timestamptz,
  locked_by uuid REFERENCES identity.user_account (id),
  locked_at timestamptz,
  unlocked_by uuid REFERENCES identity.user_account (id),
  unlocked_at timestamptz,
  unlock_reason text,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT cutover_batch_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT cutover_batch_ledger_fk FOREIGN KEY (tenant_id, company_id, ledger_id) REFERENCES finance.ledger (tenant_id, company_id, id),
  CONSTRAINT cutover_batch_rev_uq UNIQUE (tenant_id, company_id, ledger_id, revision_no),
  CONSTRAINT cutover_batch_bal_ck CHECK (gl_total_debit >= 0 AND gl_total_credit >= 0),
  CONSTRAINT cutover_batch_status_ck CHECK (status IN ('draft', 'gl_imported', 'reconciled', 'approved', 'locked')),
  CONSTRAINT cutover_batch_sod_ck CHECK (approved_by IS NULL OR approved_by <> prepared_by)
);

CREATE TABLE integration.cutover_detail_item (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  batch_id uuid NOT NULL,
  subledger_kind text NOT NULL,
  control_account_code text NOT NULL,
  party_or_item_ref text NOT NULL,
  quantity numeric(28,8) NOT NULL DEFAULT 0,
  amount numeric(28,8) NOT NULL,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT cutover_detail_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT cutover_detail_batch_fk FOREIGN KEY (tenant_id, company_id, batch_id) REFERENCES integration.cutover_batch (tenant_id, company_id, id),
  CONSTRAINT cutover_detail_kind_ck CHECK (subledger_kind IN ('AR', 'AP', 'INV', 'AST', 'ADV', 'TAX'))
);
CREATE INDEX cutover_detail_batch_ix ON integration.cutover_detail_item (tenant_id, company_id, batch_id, subledger_kind);

CREATE FUNCTION integration.guard_locked_cutover_detail() RETURNS trigger
LANGUAGE plpgsql
SET search_path = integration, pg_catalog
AS $$
DECLARE
  v_status text;
BEGIN
  SELECT status INTO v_status FROM integration.cutover_batch
  WHERE tenant_id = COALESCE(NEW.tenant_id, OLD.tenant_id)
    AND company_id = COALESCE(NEW.company_id, OLD.company_id)
    AND id = COALESCE(NEW.batch_id, OLD.batch_id);
  IF v_status = 'locked' THEN
    RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'int.cutover.locked';
  END IF;
  RETURN CASE WHEN TG_OP = 'DELETE' THEN OLD ELSE NEW END;
END
$$;
REVOKE ALL ON FUNCTION integration.guard_locked_cutover_detail() FROM PUBLIC;
CREATE TRIGGER cutover_detail_lock_guard BEFORE INSERT OR UPDATE OR DELETE ON integration.cutover_detail_item
  FOR EACH ROW EXECUTE FUNCTION integration.guard_locked_cutover_detail();

ALTER TABLE integration.cutover_batch ENABLE ROW LEVEL SECURITY;
ALTER TABLE integration.cutover_batch FORCE ROW LEVEL SECURITY;
CREATE POLICY cutover_batch_company_iso ON integration.cutover_batch
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE integration.cutover_detail_item ENABLE ROW LEVEL SECURITY;
ALTER TABLE integration.cutover_detail_item FORCE ROW LEVEL SECURITY;
CREATE POLICY cutover_detail_company_iso ON integration.cutover_detail_item
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

GRANT SELECT, INSERT, UPDATE ON integration.cutover_batch, integration.cutover_detail_item TO erp_app;
GRANT SELECT ON integration.cutover_batch, integration.cutover_detail_item TO erp_report;
