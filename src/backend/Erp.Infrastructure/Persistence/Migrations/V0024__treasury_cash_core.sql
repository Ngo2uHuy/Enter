-- capability: CAS-01, CAS-02, CAS-03, CAS-04, CAS-05, CAS-06, CAS-11
-- adr: ADR-003, ADR-004, ADR-009, ADR-013
-- V0024: quỹ & ngân hàng (tài khoản tiền/signer, thu chi 3 bước tạo->duyệt->release, chuyển tiền 113, sao kê chống trùng, đối chiếu SOD-06, batch xuất file thanh toán, vay ngân hàng 341/335).

CREATE SCHEMA IF NOT EXISTS treasury AUTHORIZATION erp_owner;
GRANT USAGE ON SCHEMA treasury TO erp_app, erp_report;

CREATE TABLE treasury.cash_account (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  code text NOT NULL,
  name text NOT NULL,
  account_kind text NOT NULL,
  bank_name text,
  account_number text,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  gl_account_id uuid NOT NULL,
  authorized_signer_id uuid REFERENCES identity.user_account (id),
  status text NOT NULL DEFAULT 'pending_approval',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT cas_acc_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT cas_acc_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT cas_acc_gl_fk FOREIGN KEY (tenant_id, company_id, gl_account_id) REFERENCES finance.account (tenant_id, company_id, id),
  CONSTRAINT cas_acc_code_uq UNIQUE (tenant_id, company_id, code),
  CONSTRAINT cas_acc_kind_ck CHECK (account_kind IN ('cash', 'bank')),
  CONSTRAINT cas_acc_status_ck CHECK (status IN ('pending_approval', 'active', 'closed')),
  CONSTRAINT cas_acc_sod_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);

CREATE TABLE treasury.cash_payment (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  ledger_id uuid NOT NULL,
  cash_account_id uuid NOT NULL,
  direction text NOT NULL,
  payment_date date NOT NULL,
  party_id uuid,
  ap_invoice_id uuid,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  amount numeric(28,8) NOT NULL,
  beneficiary_snapshot text NOT NULL,
  purpose text NOT NULL,
  state text NOT NULL DEFAULT 'draft',
  journal_id uuid,
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  released_by uuid REFERENCES identity.user_account (id),
  released_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT cas_pay_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT cas_pay_acc_fk FOREIGN KEY (tenant_id, company_id, cash_account_id) REFERENCES treasury.cash_account (tenant_id, company_id, id),
  CONSTRAINT cas_pay_dir_ck CHECK (direction IN ('receipt', 'payment')),
  CONSTRAINT cas_pay_amt_ck CHECK (amount > 0),
  CONSTRAINT cas_pay_state_ck CHECK (state IN ('draft', 'submitted', 'approved', 'released', 'reversed', 'cancelled')),
  CONSTRAINT cas_pay_sod_ck CHECK ((approved_by IS NULL OR approved_by <> created_by) AND (released_by IS NULL OR released_by <> approved_by))
);

CREATE TABLE treasury.cash_transfer (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  ledger_id uuid NOT NULL,
  source_account_id uuid NOT NULL,
  target_account_id uuid NOT NULL,
  transfer_date date NOT NULL,
  amount numeric(28,8) NOT NULL,
  fee_amount numeric(28,8) NOT NULL DEFAULT 0,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  state text NOT NULL DEFAULT 'draft',
  journal_id uuid,
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT cas_trf_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT cas_trf_src_fk FOREIGN KEY (tenant_id, company_id, source_account_id) REFERENCES treasury.cash_account (tenant_id, company_id, id),
  CONSTRAINT cas_trf_tgt_fk FOREIGN KEY (tenant_id, company_id, target_account_id) REFERENCES treasury.cash_account (tenant_id, company_id, id),
  CONSTRAINT cas_trf_diff_ck CHECK (source_account_id <> target_account_id AND amount > 0 AND fee_amount >= 0),
  CONSTRAINT cas_trf_state_ck CHECK (state IN ('draft', 'approved', 'posted', 'cancelled')),
  CONSTRAINT cas_trf_sod_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);

CREATE TABLE treasury.bank_statement_line (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  cash_account_id uuid NOT NULL,
  statement_date date NOT NULL,
  bank_ref text NOT NULL,
  description text NOT NULL,
  amount numeric(28,8) NOT NULL,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  line_hash text NOT NULL,
  matched_payment_id uuid,
  reconciled boolean NOT NULL DEFAULT false,
  reconciled_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT cas_stmt_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT cas_stmt_acc_fk FOREIGN KEY (tenant_id, company_id, cash_account_id) REFERENCES treasury.cash_account (tenant_id, company_id, id),
  CONSTRAINT cas_stmt_hash_uq UNIQUE (tenant_id, company_id, cash_account_id, line_hash)
);

CREATE TABLE treasury.payment_batch_export (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  cash_account_id uuid NOT NULL,
  bank_format text NOT NULL DEFAULT 'VCB_CSV',
  payment_ids uuid[] NOT NULL,
  total_amount numeric(28,8) NOT NULL,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  manifest_sha256 text NOT NULL,
  export_count bigint NOT NULL DEFAULT 1,
  status text NOT NULL DEFAULT 'exported_unpaid',
  exported_by uuid NOT NULL REFERENCES identity.user_account (id),
  exported_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT cas_batch_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT cas_batch_acc_fk FOREIGN KEY (tenant_id, company_id, cash_account_id) REFERENCES treasury.cash_account (tenant_id, company_id, id),
  CONSTRAINT cas_batch_amt_ck CHECK (total_amount > 0 AND cardinality(payment_ids) >= 1),
  CONSTRAINT cas_batch_status_ck CHECK (status IN ('exported_unpaid', 'reconciled_paid', 'cancelled'))
);

CREATE TABLE treasury.bank_loan (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  ledger_id uuid NOT NULL,
  contract_no text NOT NULL,
  lender_name text NOT NULL,
  principal_amount numeric(28,8) NOT NULL,
  outstanding_principal numeric(28,8) NOT NULL,
  annual_interest_rate numeric(10,6) NOT NULL,
  day_count_basis bigint NOT NULL DEFAULT 365,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  start_date date NOT NULL,
  maturity_date date NOT NULL,
  status text NOT NULL DEFAULT 'draft',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT cas_loan_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT cas_loan_ledger_fk FOREIGN KEY (tenant_id, company_id, ledger_id) REFERENCES finance.ledger (tenant_id, company_id, id),
  CONSTRAINT cas_loan_no_uq UNIQUE (tenant_id, company_id, contract_no),
  CONSTRAINT cas_loan_amt_ck CHECK (principal_amount > 0 AND outstanding_principal >= 0 AND annual_interest_rate >= 0 AND day_count_basis IN (360, 365) AND maturity_date > start_date),
  CONSTRAINT cas_loan_status_ck CHECK (status IN ('draft', 'approved', 'active', 'repaid')),
  CONSTRAINT cas_loan_sod_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);

ALTER TABLE treasury.cash_account ENABLE ROW LEVEL SECURITY;
ALTER TABLE treasury.cash_account FORCE ROW LEVEL SECURITY;
CREATE POLICY cas_acc_company_iso ON treasury.cash_account USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE treasury.cash_payment ENABLE ROW LEVEL SECURITY;
ALTER TABLE treasury.cash_payment FORCE ROW LEVEL SECURITY;
CREATE POLICY cas_pay_company_iso ON treasury.cash_payment USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE treasury.cash_transfer ENABLE ROW LEVEL SECURITY;
ALTER TABLE treasury.cash_transfer FORCE ROW LEVEL SECURITY;
CREATE POLICY cas_trf_company_iso ON treasury.cash_transfer USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE treasury.bank_statement_line ENABLE ROW LEVEL SECURITY;
ALTER TABLE treasury.bank_statement_line FORCE ROW LEVEL SECURITY;
CREATE POLICY cas_stmt_company_iso ON treasury.bank_statement_line USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE treasury.payment_batch_export ENABLE ROW LEVEL SECURITY;
ALTER TABLE treasury.payment_batch_export FORCE ROW LEVEL SECURITY;
CREATE POLICY cas_batch_company_iso ON treasury.payment_batch_export USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE treasury.bank_loan ENABLE ROW LEVEL SECURITY;
ALTER TABLE treasury.bank_loan FORCE ROW LEVEL SECURITY;
CREATE POLICY cas_loan_company_iso ON treasury.bank_loan USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

GRANT SELECT, INSERT, UPDATE ON treasury.cash_account, treasury.cash_payment, treasury.cash_transfer,
  treasury.bank_statement_line, treasury.payment_batch_export, treasury.bank_loan TO erp_app;
GRANT SELECT ON treasury.cash_account, treasury.cash_payment, treasury.cash_transfer,
  treasury.bank_statement_line, treasury.payment_batch_export, treasury.bank_loan TO erp_report;
