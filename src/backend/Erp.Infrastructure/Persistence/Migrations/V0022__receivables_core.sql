-- capability: AR-01, AR-02, AR-03, AR-04
-- adr: ADR-003, ADR-004, ADR-013
-- V0022: công nợ phải thu (hóa đơn bán & open item, thu tiền & allocate/unapplied, credit/debit note, aging as-of ALG-14).

CREATE SCHEMA IF NOT EXISTS receivables AUTHORIZATION erp_owner;
GRANT USAGE ON SCHEMA receivables TO erp_app, erp_report;

CREATE TABLE receivables.customer_invoice (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  ledger_id uuid NOT NULL,
  party_id uuid NOT NULL,
  invoice_number text,
  invoice_date date NOT NULL,
  due_date date NOT NULL,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  exchange_rate numeric(28,12) NOT NULL DEFAULT 1,
  subtotal_amount numeric(28,8) NOT NULL,
  tax_amount numeric(28,8) NOT NULL DEFAULT 0,
  total_amount numeric(28,8) NOT NULL,
  open_amount numeric(28,8) NOT NULL,
  state text NOT NULL DEFAULT 'draft',
  journal_id uuid,
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  posted_by uuid REFERENCES identity.user_account (id),
  posted_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT ar_inv_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT ar_inv_ledger_fk FOREIGN KEY (tenant_id, company_id, ledger_id) REFERENCES finance.ledger (tenant_id, company_id, id),
  CONSTRAINT ar_inv_party_fk FOREIGN KEY (tenant_id, party_id) REFERENCES master.party (tenant_id, id),
  CONSTRAINT ar_inv_amt_ck CHECK (subtotal_amount >= 0 AND tax_amount >= 0 AND total_amount = subtotal_amount + tax_amount AND open_amount >= 0 AND open_amount <= total_amount AND exchange_rate > 0),
  CONSTRAINT ar_inv_state_ck CHECK (state IN ('draft', 'submitted', 'approved', 'posted', 'cancelled'))
);
CREATE INDEX ar_inv_aging_ix ON receivables.customer_invoice (tenant_id, company_id, party_id, invoice_date, due_date) WHERE state = 'posted';

CREATE TABLE receivables.customer_receipt (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  ledger_id uuid NOT NULL,
  party_id uuid NOT NULL,
  receipt_number text,
  receipt_date date NOT NULL,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  exchange_rate numeric(28,12) NOT NULL DEFAULT 1,
  amount numeric(28,8) NOT NULL,
  unapplied_amount numeric(28,8) NOT NULL,
  payment_discount numeric(28,8) NOT NULL DEFAULT 0,
  state text NOT NULL DEFAULT 'draft',
  journal_id uuid,
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  posted_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT ar_rcpt_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT ar_rcpt_ledger_fk FOREIGN KEY (tenant_id, company_id, ledger_id) REFERENCES finance.ledger (tenant_id, company_id, id),
  CONSTRAINT ar_rcpt_party_fk FOREIGN KEY (tenant_id, party_id) REFERENCES master.party (tenant_id, id),
  CONSTRAINT ar_rcpt_amt_ck CHECK (amount > 0 AND unapplied_amount >= 0 AND unapplied_amount <= amount AND payment_discount >= 0 AND exchange_rate > 0),
  CONSTRAINT ar_rcpt_state_ck CHECK (state IN ('draft', 'posted', 'reversed'))
);

CREATE TABLE receivables.receipt_allocation (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  receipt_id uuid NOT NULL,
  invoice_id uuid NOT NULL,
  allocation_date date NOT NULL,
  allocated_amount numeric(28,8) NOT NULL,
  discount_amount numeric(28,8) NOT NULL DEFAULT 0,
  status text NOT NULL DEFAULT 'active',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT ar_alloc_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT ar_alloc_rcpt_fk FOREIGN KEY (tenant_id, company_id, receipt_id) REFERENCES receivables.customer_receipt (tenant_id, company_id, id),
  CONSTRAINT ar_alloc_inv_fk FOREIGN KEY (tenant_id, company_id, invoice_id) REFERENCES receivables.customer_invoice (tenant_id, company_id, id),
  CONSTRAINT ar_alloc_amt_ck CHECK (allocated_amount > 0 AND discount_amount >= 0),
  CONSTRAINT ar_alloc_status_ck CHECK (status IN ('active', 'unallocated'))
);

CREATE TABLE receivables.customer_note (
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
  posted_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT ar_note_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT ar_note_inv_fk FOREIGN KEY (tenant_id, company_id, original_invoice_id) REFERENCES receivables.customer_invoice (tenant_id, company_id, id),
  CONSTRAINT ar_note_kind_ck CHECK (note_kind IN ('credit_note', 'debit_note')),
  CONSTRAINT ar_note_amt_ck CHECK (amount > 0 AND tax_amount >= 0),
  CONSTRAINT ar_note_state_ck CHECK (state IN ('draft', 'submitted', 'approved', 'posted', 'cancelled')),
  CONSTRAINT ar_note_sod_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);

ALTER TABLE receivables.customer_invoice ENABLE ROW LEVEL SECURITY;
ALTER TABLE receivables.customer_invoice FORCE ROW LEVEL SECURITY;
CREATE POLICY ar_inv_company_iso ON receivables.customer_invoice USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE receivables.customer_receipt ENABLE ROW LEVEL SECURITY;
ALTER TABLE receivables.customer_receipt FORCE ROW LEVEL SECURITY;
CREATE POLICY ar_rcpt_company_iso ON receivables.customer_receipt USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE receivables.receipt_allocation ENABLE ROW LEVEL SECURITY;
ALTER TABLE receivables.receipt_allocation FORCE ROW LEVEL SECURITY;
CREATE POLICY ar_alloc_company_iso ON receivables.receipt_allocation USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE receivables.customer_note ENABLE ROW LEVEL SECURITY;
ALTER TABLE receivables.customer_note FORCE ROW LEVEL SECURITY;
CREATE POLICY ar_note_company_iso ON receivables.customer_note USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

GRANT SELECT, INSERT, UPDATE ON receivables.customer_invoice, receivables.customer_receipt, receivables.receipt_allocation, receivables.customer_note TO erp_app;
GRANT SELECT ON receivables.customer_invoice, receivables.customer_receipt, receivables.receipt_allocation, receivables.customer_note TO erp_report;
