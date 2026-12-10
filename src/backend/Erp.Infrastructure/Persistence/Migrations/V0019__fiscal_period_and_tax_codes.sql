-- capability: FIN-01, FIN-02, TAX-01
-- adr: ADR-003, ADR-004, ADR-009, ADR-013
-- V0019: kiểm soát khóa kỳ theo subledger & đề nghị mở kỳ độc lập (FIN-02, D3, SOD-10) và danh mục mã thuế có hiệu lực theo ngày (TAX-01, ALG-29, Q17).

CREATE SCHEMA IF NOT EXISTS tax AUTHORIZATION erp_owner;
GRANT USAGE ON SCHEMA tax TO erp_app, erp_report;

CREATE TABLE finance.fiscal_period_subledger (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  fiscal_period_id uuid NOT NULL,
  subledger text NOT NULL,
  state text NOT NULL DEFAULT 'open',
  closed_by uuid REFERENCES identity.user_account (id),
  closed_at timestamptz,
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT fiscal_period_subledger_pk PRIMARY KEY (tenant_id, company_id, fiscal_period_id, subledger),
  CONSTRAINT fiscal_period_subledger_period_fk FOREIGN KEY (tenant_id, company_id, fiscal_period_id)
    REFERENCES finance.fiscal_period (tenant_id, company_id, id),
  CONSTRAINT fiscal_period_subledger_kind_ck CHECK (subledger IN ('AR', 'AP', 'INV', 'CAS', 'AST')),
  CONSTRAINT fiscal_period_subledger_state_ck CHECK (state IN ('open', 'closed'))
);

CREATE TABLE finance.fiscal_period_reopen_request (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  fiscal_period_id uuid NOT NULL,
  reason text NOT NULL,
  requested_by uuid NOT NULL REFERENCES identity.user_account (id),
  requested_at timestamptz NOT NULL DEFAULT now(),
  status text NOT NULL DEFAULT 'pending',
  approved_by uuid REFERENCES identity.user_account (id),
  approved_at timestamptz,
  step_up_verified boolean NOT NULL DEFAULT false,
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT period_reopen_req_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT period_reopen_req_period_fk FOREIGN KEY (tenant_id, company_id, fiscal_period_id)
    REFERENCES finance.fiscal_period (tenant_id, company_id, id),
  CONSTRAINT period_reopen_req_status_ck CHECK (status IN ('pending', 'approved', 'rejected')),
  CONSTRAINT period_reopen_req_reason_ck CHECK (length(btrim(reason)) BETWEEN 3 AND 500),
  CONSTRAINT period_reopen_req_sod_ck CHECK (approved_by IS NULL OR approved_by <> requested_by)
);
CREATE INDEX period_reopen_req_period_ix ON finance.fiscal_period_reopen_request (tenant_id, company_id, fiscal_period_id, status);

CREATE TABLE tax.tax_code (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  country_code text NOT NULL DEFAULT 'VN',
  code text NOT NULL,
  name text NOT NULL,
  tax_kind text NOT NULL,
  rate numeric(10,6) NOT NULL,
  price_mode text NOT NULL DEFAULT 'exclusive',
  rounding_mode text NOT NULL DEFAULT 'per_line',
  recoverable boolean NOT NULL DEFAULT true,
  account_role text NOT NULL,
  effective_from date NOT NULL,
  effective_to date,
  legal_basis text NOT NULL,
  status text NOT NULL DEFAULT 'draft',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  approved_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT tax_code_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT tax_code_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT tax_code_eff_uq UNIQUE (tenant_id, company_id, code, effective_from),
  CONSTRAINT tax_code_kind_ck CHECK (tax_kind IN ('vat_output', 'vat_input', 'vat_exempt', 'vat_zero', 'cit', 'wht', 'fct', 'pit')),
  CONSTRAINT tax_code_rate_ck CHECK (rate >= 0 AND rate <= 1),
  CONSTRAINT tax_code_price_ck CHECK (price_mode IN ('exclusive', 'inclusive')),
  CONSTRAINT tax_code_round_ck CHECK (rounding_mode IN ('per_line', 'per_document')),
  CONSTRAINT tax_code_dates_ck CHECK (effective_to IS NULL OR effective_to >= effective_from),
  CONSTRAINT tax_code_status_ck CHECK (status IN ('draft', 'approved', 'inactive')),
  CONSTRAINT tax_code_approval_ck CHECK (status <> 'approved' OR (approved_by IS NOT NULL AND approved_at IS NOT NULL AND approved_by <> created_by))
);
CREATE INDEX tax_code_effective_ix ON tax.tax_code (tenant_id, company_id, code, effective_from DESC) WHERE status = 'approved';

ALTER TABLE finance.fiscal_period_subledger ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.fiscal_period_subledger FORCE ROW LEVEL SECURITY;
CREATE POLICY fiscal_period_subledger_company_iso ON finance.fiscal_period_subledger
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE finance.fiscal_period_reopen_request ENABLE ROW LEVEL SECURITY;
ALTER TABLE finance.fiscal_period_reopen_request FORCE ROW LEVEL SECURITY;
CREATE POLICY period_reopen_req_company_iso ON finance.fiscal_period_reopen_request
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE tax.tax_code ENABLE ROW LEVEL SECURITY;
ALTER TABLE tax.tax_code FORCE ROW LEVEL SECURITY;
CREATE POLICY tax_code_company_iso ON tax.tax_code
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

GRANT SELECT, INSERT, UPDATE ON finance.fiscal_period_subledger, finance.fiscal_period_reopen_request, tax.tax_code TO erp_app;
GRANT SELECT ON finance.fiscal_period_subledger, finance.fiscal_period_reopen_request, tax.tax_code TO erp_report;
