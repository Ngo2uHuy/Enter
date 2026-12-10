-- capability: AP-01, AP-02, AP-03, AP-04, AP-05, AP-09, AP-10
-- adr: ADR-003, ADR-004, ADR-013
-- V0023: công nợ phải trả (hóa đơn NCC chống trùng, tạm giữ thanh toán, trả trước, credit/debit note, tạm ứng/hoàn ứng 141, kiểm soát HĐ đầu vào AP-10).

CREATE SCHEMA IF NOT EXISTS payables AUTHORIZATION erp_owner;
GRANT USAGE ON SCHEMA payables TO erp_app, erp_report;

CREATE TABLE payables.supplier_invoice (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  ledger_id uuid NOT NULL,
  party_id uuid NOT NULL,
  supplier_invoice_no text NOT NULL,
  invoice_date date NOT NULL,
  due_date date NOT NULL,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  exchange_rate numeric(28,12) NOT NULL DEFAULT 1,
  subtotal_amount numeric(28,8) NOT NULL,
  tax_amount numeric(28,8) NOT NULL DEFAULT 0,
  total_amount numeric(28,8) NOT NULL,
  open_amount numeric(28,8) NOT NULL,
  match_status text NOT NULL DEFAULT 'matched',
  is_held boolean NOT NULL DEFAULT false,
  hold_reason text,
  state text NOT NULL DEFAULT 'draft',
  journal_id uuid,
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  posted_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT ap_inv_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT ap_inv_ledger_fk FOREIGN KEY (tenant_id, company_id, ledger_id) REFERENCES finance.ledger (tenant_id, company_id, id),
  CONSTRAINT ap_inv_party_fk FOREIGN KEY (tenant_id, party_id) REFERENCES master.party (tenant_id, id),
  CONSTRAINT ap_inv_dup_uq UNIQUE (tenant_id, company_id, party_id, supplier_invoice_no),
  CONSTRAINT ap_inv_amt_ck CHECK (subtotal_amount >= 0 AND tax_amount >= 0 AND total_amount = subtotal_amount + tax_amount AND open_amount >= 0 AND open_amount <= total_amount AND exchange_rate > 0),
  CONSTRAINT ap_inv_match_ck CHECK (match_status IN ('matched', 'exception_hold', 'exception_approved')),
  CONSTRAINT ap_inv_state_ck CHECK (state IN ('draft', 'submitted', 'approved', 'posted', 'cancelled'))
);
CREATE INDEX ap_inv_aging_ix ON payables.supplier_invoice (tenant_id, company_id, party_id, invoice_date, due_date) WHERE state = 'posted';

CREATE TABLE payables.supplier_prepayment (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  ledger_id uuid NOT NULL,
  party_id uuid NOT NULL,
  prepayment_date date NOT NULL,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  amount numeric(28,8) NOT NULL,
  remaining_amount numeric(28,8) NOT NULL,
  state text NOT NULL DEFAULT 'draft',
  journal_id uuid,
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT ap_prep_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT ap_prep_party_fk FOREIGN KEY (tenant_id, party_id) REFERENCES master.party (tenant_id, id),
  CONSTRAINT ap_prep_amt_ck CHECK (amount > 0 AND remaining_amount >= 0 AND remaining_amount <= amount),
  CONSTRAINT ap_prep_state_ck CHECK (state IN ('draft', 'approved', 'posted', 'reversed')),
  CONSTRAINT ap_prep_sod_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);

CREATE TABLE payables.supplier_note (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  ledger_id uuid NOT NULL,
  original_invoice_id uuid NOT NULL,
  note_kind text NOT NULL,
  note_date date NOT NULL,
  amount numeric(28,8) NOT NULL,
  tax_amount numeric(28,8) NOT NULL DEFAULT 0,
  reason text NOT NULL,
  state text NOT NULL DEFAULT 'draft',
  journal_id uuid,
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT ap_note_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT ap_note_inv_fk FOREIGN KEY (tenant_id, company_id, original_invoice_id) REFERENCES payables.supplier_invoice (tenant_id, company_id, id),
  CONSTRAINT ap_note_kind_ck CHECK (note_kind IN ('credit_note', 'debit_note')),
  CONSTRAINT ap_note_amt_ck CHECK (amount > 0 AND tax_amount >= 0),
  CONSTRAINT ap_note_state_ck CHECK (state IN ('draft', 'submitted', 'approved', 'posted', 'cancelled')),
  CONSTRAINT ap_note_sod_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);

CREATE TABLE payables.employee_advance (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  ledger_id uuid NOT NULL,
  employee_user_id uuid NOT NULL REFERENCES identity.user_account (id),
  advance_date date NOT NULL,
  due_date date NOT NULL,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  amount numeric(28,8) NOT NULL,
  settled_amount numeric(28,8) NOT NULL DEFAULT 0,
  purpose text NOT NULL,
  state text NOT NULL DEFAULT 'draft',
  journal_id uuid,
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT ap_adv_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT ap_adv_amt_ck CHECK (amount > 0 AND settled_amount >= 0 AND settled_amount <= amount),
  CONSTRAINT ap_adv_state_ck CHECK (state IN ('draft', 'submitted', 'approved', 'posted', 'settled')),
  CONSTRAINT ap_adv_sod_ck CHECK (approved_by IS NULL OR (approved_by <> created_by AND approved_by <> employee_user_id))
);

CREATE TABLE payables.expense_claim (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  advance_id uuid,
  employee_user_id uuid NOT NULL REFERENCES identity.user_account (id),
  claim_ref text NOT NULL,
  claim_date date NOT NULL,
  amount numeric(28,8) NOT NULL,
  tax_amount numeric(28,8) NOT NULL DEFAULT 0,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  state text NOT NULL DEFAULT 'draft',
  journal_id uuid,
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT ap_exp_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT ap_exp_adv_fk FOREIGN KEY (tenant_id, company_id, advance_id) REFERENCES payables.employee_advance (tenant_id, company_id, id),
  CONSTRAINT ap_exp_ref_uq UNIQUE (tenant_id, company_id, claim_ref),
  CONSTRAINT ap_exp_amt_ck CHECK (amount > 0 AND tax_amount >= 0),
  CONSTRAINT ap_exp_state_ck CHECK (state IN ('draft', 'submitted', 'approved', 'posted', 'rejected')),
  CONSTRAINT ap_exp_sod_ck CHECK (approved_by IS NULL OR (approved_by <> created_by AND approved_by <> employee_user_id))
);

CREATE TABLE payables.inbound_invoice (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  seller_tax_id text NOT NULL,
  invoice_series text NOT NULL,
  invoice_number text NOT NULL,
  invoice_date date NOT NULL,
  total_gross numeric(28,8) NOT NULL,
  vat_amount numeric(28,8) NOT NULL DEFAULT 0,
  payment_method text NOT NULL DEFAULT 'bank_transfer',
  seller_mst_status text NOT NULL DEFAULT 'active',
  deductible_status text NOT NULL DEFAULT 'pending_verify',
  rule_version text NOT NULL,
  source_portal text NOT NULL,
  verified_at timestamptz,
  evidence_note text,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT ap_inb_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT ap_inb_uq UNIQUE (tenant_id, company_id, seller_tax_id, invoice_series, invoice_number),
  CONSTRAINT ap_inb_amt_ck CHECK (total_gross >= 0 AND vat_amount >= 0),
  CONSTRAINT ap_inb_pay_ck CHECK (payment_method IN ('cash', 'bank_transfer', 'offset', 'mixed')),
  CONSTRAINT ap_inb_ded_ck CHECK (deductible_status IN ('pending_verify', 'deductible', 'non_deductible_cash_threshold', 'non_deductible_seller_invalid', 'accepted_with_evidence'))
);

ALTER TABLE payables.supplier_invoice ENABLE ROW LEVEL SECURITY;
ALTER TABLE payables.supplier_invoice FORCE ROW LEVEL SECURITY;
CREATE POLICY ap_inv_company_iso ON payables.supplier_invoice USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE payables.supplier_prepayment ENABLE ROW LEVEL SECURITY;
ALTER TABLE payables.supplier_prepayment FORCE ROW LEVEL SECURITY;
CREATE POLICY ap_prep_company_iso ON payables.supplier_prepayment USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE payables.supplier_note ENABLE ROW LEVEL SECURITY;
ALTER TABLE payables.supplier_note FORCE ROW LEVEL SECURITY;
CREATE POLICY ap_note_company_iso ON payables.supplier_note USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE payables.employee_advance ENABLE ROW LEVEL SECURITY;
ALTER TABLE payables.employee_advance FORCE ROW LEVEL SECURITY;
CREATE POLICY ap_adv_company_iso ON payables.employee_advance USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE payables.expense_claim ENABLE ROW LEVEL SECURITY;
ALTER TABLE payables.expense_claim FORCE ROW LEVEL SECURITY;
CREATE POLICY ap_exp_company_iso ON payables.expense_claim USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE payables.inbound_invoice ENABLE ROW LEVEL SECURITY;
ALTER TABLE payables.inbound_invoice FORCE ROW LEVEL SECURITY;
CREATE POLICY ap_inb_company_iso ON payables.inbound_invoice USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

GRANT SELECT, INSERT, UPDATE ON payables.supplier_invoice, payables.supplier_prepayment, payables.supplier_note,
  payables.employee_advance, payables.expense_claim, payables.inbound_invoice TO erp_app;
GRANT SELECT ON payables.supplier_invoice, payables.supplier_prepayment, payables.supplier_note,
  payables.employee_advance, payables.expense_claim, payables.inbound_invoice TO erp_report;
