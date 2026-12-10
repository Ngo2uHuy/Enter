-- capability: TAX-02, TAX-03, TAX-04, TAX-05, TAX-06, TAX-09, TAX-10, TAX-11, TAX-12
-- adr: ADR-003, ADR-004, ADR-009, ADR-013
-- V0025: sổ thuế GTGT, vòng đời HĐĐT VN (provider-owned number Q18, xử lý sai sót NĐ254/2026 khóa phương thức),
-- tờ khai thuế (export != filed), thuế khấu trừ/TNDN/nhà thầu/chứng từ khấu trừ TNCN điện tử.

CREATE TABLE tax.vat_fact (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  direction text NOT NULL,
  source_type text NOT NULL,
  source_id uuid NOT NULL,
  tax_code text NOT NULL,
  tax_date date NOT NULL,
  tax_period_key text NOT NULL,
  net_amount numeric(28,8) NOT NULL,
  tax_amount numeric(28,8) NOT NULL,
  recoverable boolean NOT NULL DEFAULT true,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  created_at timestamptz NOT NULL DEFAULT now(),
  CONSTRAINT vat_fact_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT vat_fact_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT vat_fact_dir_ck CHECK (direction IN ('input', 'output'))
);
CREATE INDEX vat_fact_period_ix ON tax.vat_fact (tenant_id, company_id, tax_period_key, direction);

CREATE TABLE tax.einvoice_series (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  provider_code text NOT NULL,
  form_code text NOT NULL,
  series_code text NOT NULL,
  has_tax_authority_code boolean NOT NULL DEFAULT true,
  is_pos_cash_register boolean NOT NULL DEFAULT false,
  xml_schema_version text NOT NULL DEFAULT 'QD1233',
  numbering_owner text NOT NULL DEFAULT 'provider',
  effective_from date NOT NULL,
  status text NOT NULL DEFAULT 'draft',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT einv_series_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT einv_series_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT einv_series_uq UNIQUE (tenant_id, company_id, form_code, series_code),
  CONSTRAINT einv_series_owner_ck CHECK (numbering_owner IN ('provider', 'local')),
  CONSTRAINT einv_series_status_ck CHECK (status IN ('draft', 'active', 'retired')),
  CONSTRAINT einv_series_sod_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);

CREATE TABLE tax.einvoice_document (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  series_id uuid NOT NULL,
  source_invoice_id uuid NOT NULL,
  internal_request_ref text NOT NULL,
  provider_invoice_no text,
  tax_authority_code text,
  payment_method text NOT NULL DEFAULT 'TM/CK',
  is_pos_cash_register boolean NOT NULL DEFAULT false,
  is_registered_asset boolean NOT NULL DEFAULT false,
  xml_schema_version text NOT NULL DEFAULT 'QD1233',
  total_amount numeric(28,8) NOT NULL,
  vat_amount numeric(28,8) NOT NULL DEFAULT 0,
  status text NOT NULL DEFAULT 'pending',
  locked_correction_method text,
  signed_by uuid REFERENCES identity.user_account (id),
  issued_by uuid NOT NULL REFERENCES identity.user_account (id),
  issued_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT einv_doc_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT einv_doc_series_fk FOREIGN KEY (tenant_id, company_id, series_id) REFERENCES tax.einvoice_series (tenant_id, company_id, id),
  CONSTRAINT einv_doc_req_uq UNIQUE (tenant_id, company_id, internal_request_ref),
  CONSTRAINT einv_doc_status_ck CHECK (status IN ('pending', 'issued', 'unknown', 'failed', 'adjusted', 'replaced')),
  CONSTRAINT einv_doc_corr_ck CHECK (locked_correction_method IS NULL OR locked_correction_method IN ('adjust', 'replace'))
);

CREATE TABLE tax.einvoice_correction (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  original_document_id uuid NOT NULL,
  correction_method text NOT NULL,
  reason text NOT NULL,
  delta_amount numeric(28,8) NOT NULL DEFAULT 0,
  notice_04ss_ref text,
  status text NOT NULL DEFAULT 'draft',
  proposed_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT einv_corr_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT einv_corr_doc_fk FOREIGN KEY (tenant_id, company_id, original_document_id) REFERENCES tax.einvoice_document (tenant_id, company_id, id),
  CONSTRAINT einv_corr_method_ck CHECK (correction_method IN ('adjust', 'replace', 'notice_04ss')),
  CONSTRAINT einv_corr_status_ck CHECK (status IN ('draft', 'approved', 'issued')),
  CONSTRAINT einv_corr_sod_ck CHECK (approved_by IS NULL OR approved_by <> proposed_by)
);

CREATE TABLE tax.tax_return (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  return_kind text NOT NULL,
  tax_period_key text NOT NULL,
  schema_version text NOT NULL,
  payable_amount numeric(28,8) NOT NULL DEFAULT 0,
  payload_json jsonb NOT NULL,
  status text NOT NULL DEFAULT 'draft',
  filing_confirmation_no text,
  filed_at timestamptz,
  prepared_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT tax_ret_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT tax_ret_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT tax_ret_kind_ck CHECK (return_kind IN ('vat', 'cit_provisional', 'cit_final', 'pit_monthly', 'pit_final', 'fct')),
  CONSTRAINT tax_ret_status_ck CHECK (status IN ('draft', 'approved', 'exported', 'filed')),
  CONSTRAINT tax_ret_filed_ck CHECK (status <> 'filed' OR (filing_confirmation_no IS NOT NULL AND filed_at IS NOT NULL)),
  CONSTRAINT tax_ret_sod_ck CHECK (approved_by IS NULL OR approved_by <> prepared_by)
);

CREATE TABLE tax.withholding_fact (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  kind text NOT NULL,
  party_ref text NOT NULL,
  tax_date date NOT NULL,
  gross_amount numeric(28,8) NOT NULL,
  tax_rate numeric(10,6) NOT NULL,
  withheld_amount numeric(28,8) NOT NULL,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  rule_version text NOT NULL,
  status text NOT NULL DEFAULT 'calculated',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT tax_wht_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT tax_wht_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT tax_wht_kind_ck CHECK (kind IN ('wht', 'reverse_charge', 'import_tax', 'pit_irregular')),
  CONSTRAINT tax_wht_status_ck CHECK (status IN ('calculated', 'posted'))
);

CREATE TABLE tax.cit_working_paper (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  fiscal_year bigint NOT NULL,
  period_kind text NOT NULL,
  accounting_profit numeric(28,8) NOT NULL,
  nondeductible_expenses numeric(28,8) NOT NULL DEFAULT 0,
  nondeductible_reason_code text,
  taxable_income numeric(28,8) NOT NULL,
  cit_rate numeric(10,6) NOT NULL,
  cit_expense numeric(28,8) NOT NULL,
  status text NOT NULL DEFAULT 'draft',
  prepared_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT tax_cit_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT tax_cit_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT tax_cit_kind_ck CHECK (period_kind IN ('quarterly_provisional', 'annual_final')),
  CONSTRAINT tax_cit_status_ck CHECK (status IN ('draft', 'approved', 'posted')),
  CONSTRAINT tax_cit_sod_ck CHECK (approved_by IS NULL OR approved_by <> prepared_by)
);

CREATE TABLE tax.fct_record (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  contractor_name text NOT NULL,
  contract_mode text NOT NULL,
  contract_amount numeric(28,8) NOT NULL,
  vat_rate numeric(10,6) NOT NULL,
  cit_rate numeric(10,6) NOT NULL,
  fct_vat_amount numeric(28,8) NOT NULL,
  fct_cit_amount numeric(28,8) NOT NULL,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  status text NOT NULL DEFAULT 'calculated',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT tax_fct_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT tax_fct_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT tax_fct_mode_ck CHECK (contract_mode IN ('gross', 'net')),
  CONSTRAINT tax_fct_status_ck CHECK (status IN ('calculated', 'approved', 'posted')),
  CONSTRAINT tax_fct_sod_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);

CREATE TABLE tax.pit_certificate (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  certificate_no text NOT NULL,
  recipient_name text NOT NULL,
  recipient_tax_id text NOT NULL,
  tax_period_key text NOT NULL,
  taxable_income numeric(28,8) NOT NULL,
  pit_withheld numeric(28,8) NOT NULL,
  policy_version text NOT NULL,
  status text NOT NULL DEFAULT 'issued',
  issued_by uuid NOT NULL REFERENCES identity.user_account (id),
  issued_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT tax_pit_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT tax_pit_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT tax_pit_no_uq UNIQUE (tenant_id, company_id, certificate_no),
  CONSTRAINT tax_pit_status_ck CHECK (status IN ('issued', 'adjusted', 'replaced'))
);

ALTER TABLE tax.vat_fact ENABLE ROW LEVEL SECURITY;
ALTER TABLE tax.vat_fact FORCE ROW LEVEL SECURITY;
CREATE POLICY vat_fact_company_iso ON tax.vat_fact USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE tax.einvoice_series ENABLE ROW LEVEL SECURITY;
ALTER TABLE tax.einvoice_series FORCE ROW LEVEL SECURITY;
CREATE POLICY einv_series_company_iso ON tax.einvoice_series USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE tax.einvoice_document ENABLE ROW LEVEL SECURITY;
ALTER TABLE tax.einvoice_document FORCE ROW LEVEL SECURITY;
CREATE POLICY einv_doc_company_iso ON tax.einvoice_document USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE tax.einvoice_correction ENABLE ROW LEVEL SECURITY;
ALTER TABLE tax.einvoice_correction FORCE ROW LEVEL SECURITY;
CREATE POLICY einv_corr_company_iso ON tax.einvoice_correction USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE tax.tax_return ENABLE ROW LEVEL SECURITY;
ALTER TABLE tax.tax_return FORCE ROW LEVEL SECURITY;
CREATE POLICY tax_ret_company_iso ON tax.tax_return USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE tax.withholding_fact ENABLE ROW LEVEL SECURITY;
ALTER TABLE tax.withholding_fact FORCE ROW LEVEL SECURITY;
CREATE POLICY tax_wht_company_iso ON tax.withholding_fact USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE tax.cit_working_paper ENABLE ROW LEVEL SECURITY;
ALTER TABLE tax.cit_working_paper FORCE ROW LEVEL SECURITY;
CREATE POLICY tax_cit_company_iso ON tax.cit_working_paper USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE tax.fct_record ENABLE ROW LEVEL SECURITY;
ALTER TABLE tax.fct_record FORCE ROW LEVEL SECURITY;
CREATE POLICY tax_fct_company_iso ON tax.fct_record USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE tax.pit_certificate ENABLE ROW LEVEL SECURITY;
ALTER TABLE tax.pit_certificate FORCE ROW LEVEL SECURITY;
CREATE POLICY tax_pit_company_iso ON tax.pit_certificate USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

GRANT SELECT, INSERT ON tax.vat_fact TO erp_app;
GRANT SELECT, INSERT, UPDATE ON tax.einvoice_series, tax.einvoice_document, tax.einvoice_correction, tax.tax_return,
  tax.withholding_fact, tax.cit_working_paper, tax.fct_record, tax.pit_certificate TO erp_app;
GRANT SELECT ON tax.vat_fact, tax.einvoice_series, tax.einvoice_document, tax.einvoice_correction, tax.tax_return,
  tax.withholding_fact, tax.cit_working_paper, tax.fct_record, tax.pit_certificate TO erp_report;
