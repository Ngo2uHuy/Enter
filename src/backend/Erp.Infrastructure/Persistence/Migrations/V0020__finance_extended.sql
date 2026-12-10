-- capability: FIN-04, FIN-05, FIN-08, FIN-09, FIN-17, FIN-18, FIN-19, FIN-20, FIN-21
-- adr: ADR-003, ADR-004, ADR-009, ADR-013
-- V0020: mở rộng lõi sổ cái S1 (mapping posting, bút toán định kỳ, lưu chuyển tiền tệ, đánh giá lại FX,
-- BCTC mẫu VN TT99/TT133/TT58, kết chuyển 911->421, chi nhánh phụ thuộc 136/336, quy đổi BCTC sang VND, dự phòng).

CREATE TABLE finance.posting_mapping_rule (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  event_type text NOT NULL,
  regime_id text NOT NULL,
  version_no bigint NOT NULL DEFAULT 1,
  debit_role text NOT NULL,
  credit_role text NOT NULL,
  tax_role text,
  description text NOT NULL,
  status text NOT NULL DEFAULT 'draft',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  approved_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT posting_mapping_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT posting_mapping_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT posting_mapping_ver_uq UNIQUE (tenant_id, company_id, event_type, regime_id, version_no),
  CONSTRAINT posting_mapping_regime_ck CHECK (regime_id IN ('TT99', 'TT133', 'TT58')),
  CONSTRAINT posting_mapping_status_ck CHECK (status IN ('draft', 'active', 'superseded')),
  CONSTRAINT posting_mapping_sod_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);

CREATE TABLE finance.recurring_template (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  code text NOT NULL,
  name text NOT NULL,
  ledger_id uuid NOT NULL,
  frequency text NOT NULL DEFAULT 'monthly',
  auto_reverse_next_period boolean NOT NULL DEFAULT false,
  next_run_date date NOT NULL,
  lines_json jsonb NOT NULL,
  policy_version text NOT NULL,
  status text NOT NULL DEFAULT 'draft',
  last_run_period_key text,
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  approved_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT recurring_tpl_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT recurring_tpl_ledger_fk FOREIGN KEY (tenant_id, company_id, ledger_id) REFERENCES finance.ledger (tenant_id, company_id, id),
  CONSTRAINT recurring_tpl_code_uq UNIQUE (tenant_id, company_id, code),
  CONSTRAINT recurring_tpl_freq_ck CHECK (frequency IN ('monthly', 'quarterly')),
  CONSTRAINT recurring_tpl_status_ck CHECK (status IN ('draft', 'approved', 'suspended')),
  CONSTRAINT recurring_tpl_sod_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);

CREATE TABLE finance.cashflow_policy (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  ledger_id uuid NOT NULL,
  method text NOT NULL DEFAULT 'indirect',
  mapping_version bigint NOT NULL DEFAULT 1,
  status text NOT NULL DEFAULT 'pending_approval',
  proposed_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  approved_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT cashflow_policy_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT cashflow_policy_ledger_fk FOREIGN KEY (tenant_id, company_id, ledger_id) REFERENCES finance.ledger (tenant_id, company_id, id),
  CONSTRAINT cashflow_policy_method_ck CHECK (method IN ('direct', 'indirect')),
  CONSTRAINT cashflow_policy_status_ck CHECK (status IN ('pending_approval', 'active', 'superseded')),
  CONSTRAINT cashflow_policy_sod_ck CHECK (approved_by IS NULL OR approved_by <> proposed_by)
);

CREATE TABLE finance.fx_revaluation_run (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  ledger_id uuid NOT NULL,
  fiscal_period_id uuid NOT NULL,
  reval_date date NOT NULL,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  closing_buy_rate numeric(28,12) NOT NULL,
  closing_sell_rate numeric(28,12) NOT NULL,
  posting_mode text NOT NULL DEFAULT 'via_413',
  net_gain_loss numeric(28,8) NOT NULL DEFAULT 0,
  status text NOT NULL DEFAULT 'preview',
  journal_id uuid,
  clearing_journal_id uuid,
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  posted_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT fx_reval_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT fx_reval_period_fk FOREIGN KEY (tenant_id, company_id, fiscal_period_id) REFERENCES finance.fiscal_period (tenant_id, company_id, id),
  CONSTRAINT fx_reval_rate_ck CHECK (closing_buy_rate > 0 AND closing_sell_rate > 0),
  CONSTRAINT fx_reval_mode_ck CHECK (posting_mode IN ('via_413', 'direct_515_635')),
  CONSTRAINT fx_reval_status_ck CHECK (status IN ('preview', 'posted', 'reversed'))
);

CREATE TABLE finance.statutory_report_run (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  ledger_id uuid NOT NULL,
  regime_id text NOT NULL,
  report_role text NOT NULL,
  fiscal_year bigint NOT NULL,
  period_from date NOT NULL,
  period_to date NOT NULL,
  policy_version text NOT NULL,
  snapshot_sha256 text NOT NULL,
  payload_json jsonb NOT NULL,
  status text NOT NULL DEFAULT 'generated',
  generated_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  approved_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT statutory_rep_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT statutory_rep_ledger_fk FOREIGN KEY (tenant_id, company_id, ledger_id) REFERENCES finance.ledger (tenant_id, company_id, id),
  CONSTRAINT statutory_rep_regime_ck CHECK (regime_id IN ('TT99', 'TT133', 'TT58')),
  CONSTRAINT statutory_rep_role_ck CHECK (report_role IN ('balance_sheet', 'income_statement', 'cashflow_direct', 'cashflow_indirect', 'general_journal', 'notes')),
  CONSTRAINT statutory_rep_status_ck CHECK (status IN ('generated', 'approved', 'exported')),
  CONSTRAINT statutory_rep_sod_ck CHECK (approved_by IS NULL OR approved_by <> generated_by)
);

CREATE TABLE finance.closing_entry_run (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  ledger_id uuid NOT NULL,
  fiscal_period_id uuid NOT NULL,
  closing_kind text NOT NULL,
  net_result numeric(28,8) NOT NULL DEFAULT 0,
  status text NOT NULL DEFAULT 'preview',
  journal_id uuid,
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  posted_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT closing_run_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT closing_run_period_fk FOREIGN KEY (tenant_id, company_id, fiscal_period_id) REFERENCES finance.fiscal_period (tenant_id, company_id, id),
  CONSTRAINT closing_run_kind_ck CHECK (closing_kind IN ('period_pl', 'year_end_transfer')),
  CONSTRAINT closing_run_status_ck CHECK (status IN ('preview', 'posted', 'reversed'))
);

CREATE TABLE finance.interbranch_transaction (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  source_branch_id uuid NOT NULL,
  target_branch_id uuid NOT NULL,
  ledger_id uuid NOT NULL,
  posting_date date NOT NULL,
  tx_kind text NOT NULL,
  amount numeric(28,8) NOT NULL,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  due_from_journal_id uuid,
  due_to_journal_id uuid,
  reconciled boolean NOT NULL DEFAULT false,
  status text NOT NULL DEFAULT 'draft',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT interbranch_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT interbranch_ledger_fk FOREIGN KEY (tenant_id, company_id, ledger_id) REFERENCES finance.ledger (tenant_id, company_id, id),
  CONSTRAINT interbranch_branch_ck CHECK (source_branch_id <> target_branch_id AND amount > 0),
  CONSTRAINT interbranch_kind_ck CHECK (tx_kind IN ('capital_allocation', 'expense_allocation', 'inventory_transfer', 'cash_on_behalf')),
  CONSTRAINT interbranch_status_ck CHECK (status IN ('draft', 'posted', 'reconciled'))
);

CREATE TABLE finance.report_translation_run (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  ledger_id uuid NOT NULL,
  fiscal_period_id uuid NOT NULL,
  source_currency text NOT NULL REFERENCES platform.currency (code),
  target_currency text NOT NULL DEFAULT 'VND' REFERENCES platform.currency (code),
  closing_rate numeric(28,12) NOT NULL,
  average_rate numeric(28,12) NOT NULL,
  historical_rate numeric(28,12) NOT NULL,
  translation_equity_diff numeric(28,8) NOT NULL DEFAULT 0,
  policy_version text NOT NULL,
  payload_json jsonb NOT NULL,
  status text NOT NULL DEFAULT 'calculated',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT translation_run_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT translation_run_period_fk FOREIGN KEY (tenant_id, company_id, fiscal_period_id) REFERENCES finance.fiscal_period (tenant_id, company_id, id),
  CONSTRAINT translation_run_rates_ck CHECK (closing_rate > 0 AND average_rate > 0 AND historical_rate > 0),
  CONSTRAINT translation_run_status_ck CHECK (status IN ('calculated', 'approved'))
);

CREATE TABLE finance.provision_entry (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  ledger_id uuid NOT NULL,
  fiscal_period_id uuid NOT NULL,
  provision_kind text NOT NULL,
  basis_summary text NOT NULL,
  amount numeric(28,8) NOT NULL,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  policy_version text NOT NULL,
  status text NOT NULL DEFAULT 'calculated',
  journal_id uuid,
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  posted_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT provision_entry_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT provision_entry_period_fk FOREIGN KEY (tenant_id, company_id, fiscal_period_id) REFERENCES finance.fiscal_period (tenant_id, company_id, id),
  CONSTRAINT provision_entry_kind_ck CHECK (provision_kind IN ('ar_bad_debt', 'inventory_writedown', 'investment_impairment')),
  CONSTRAINT provision_entry_amt_ck CHECK (amount > 0),
  CONSTRAINT provision_entry_status_ck CHECK (status IN ('calculated', 'approved', 'posted', 'reversed')),
  CONSTRAINT provision_entry_sod_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);

ALTER TABLE finance.posting_mapping_rule ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.posting_mapping_rule FORCE ROW LEVEL SECURITY;
CREATE POLICY posting_mapping_company_iso ON finance.posting_mapping_rule USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE finance.recurring_template ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.recurring_template FORCE ROW LEVEL SECURITY;
CREATE POLICY recurring_tpl_company_iso ON finance.recurring_template USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE finance.cashflow_policy ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.cashflow_policy FORCE ROW LEVEL SECURITY;
CREATE POLICY cashflow_policy_company_iso ON finance.cashflow_policy USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE finance.fx_revaluation_run ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.fx_revaluation_run FORCE ROW LEVEL SECURITY;
CREATE POLICY fx_reval_company_iso ON finance.fx_revaluation_run USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE finance.statutory_report_run ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.statutory_report_run FORCE ROW LEVEL SECURITY;
CREATE POLICY statutory_rep_company_iso ON finance.statutory_report_run USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE finance.closing_entry_run ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.closing_entry_run FORCE ROW LEVEL SECURITY;
CREATE POLICY closing_run_company_iso ON finance.closing_entry_run USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE finance.interbranch_transaction ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.interbranch_transaction FORCE ROW LEVEL SECURITY;
CREATE POLICY interbranch_company_iso ON finance.interbranch_transaction USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE finance.report_translation_run ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.report_translation_run FORCE ROW LEVEL SECURITY;
CREATE POLICY translation_run_company_iso ON finance.report_translation_run USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE finance.provision_entry ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.provision_entry FORCE ROW LEVEL SECURITY;
CREATE POLICY provision_entry_company_iso ON finance.provision_entry USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

GRANT SELECT, INSERT, UPDATE ON finance.posting_mapping_rule, finance.recurring_template, finance.cashflow_policy,
  finance.fx_revaluation_run, finance.statutory_report_run, finance.closing_entry_run, finance.interbranch_transaction,
  finance.report_translation_run, finance.provision_entry TO erp_app;
GRANT SELECT ON finance.posting_mapping_rule, finance.recurring_template, finance.cashflow_policy,
  finance.fx_revaluation_run, finance.statutory_report_run, finance.closing_entry_run, finance.interbranch_transaction,
  finance.report_translation_run, finance.provision_entry TO erp_report;
