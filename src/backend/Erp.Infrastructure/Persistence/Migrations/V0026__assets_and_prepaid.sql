-- capability: AST-01, AST-02, AST-03, AST-04, AST-06, AST-09
-- adr: ADR-003, ADR-004, ADR-013
-- V0026: tài sản cố định & CCDC/chi phí chờ phân bổ 242 (sổ tài sản, vốn hóa, chính sách khấu hao ALG-30,
-- chạy khấu hao idempotent, thanh lý/nhượng bán, CCDC/242).

CREATE SCHEMA IF NOT EXISTS assets AUTHORIZATION erp_owner;
GRANT USAGE ON SCHEMA assets TO erp_app, erp_report;

CREATE TABLE assets.depreciation_policy (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  code text NOT NULL,
  name text NOT NULL,
  method text NOT NULL,
  useful_life_months bigint NOT NULL,
  residual_rate numeric(10,6) NOT NULL DEFAULT 0,
  effective_from date NOT NULL,
  status text NOT NULL DEFAULT 'draft',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT ast_pol_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT ast_pol_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT ast_pol_code_uq UNIQUE (tenant_id, company_id, code),
  CONSTRAINT ast_pol_method_ck CHECK (method IN ('straight_line', 'declining_balance', 'units_of_production')),
  CONSTRAINT ast_pol_life_ck CHECK (useful_life_months > 0 AND residual_rate >= 0 AND residual_rate < 1),
  CONSTRAINT ast_pol_status_ck CHECK (status IN ('draft', 'active', 'retired')),
  CONSTRAINT ast_pol_sod_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);

CREATE TABLE assets.fixed_asset (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  ledger_id uuid NOT NULL,
  asset_code text NOT NULL,
  name text NOT NULL,
  asset_group text NOT NULL,
  policy_id uuid NOT NULL,
  source_invoice_id uuid,
  custodian_user_id uuid REFERENCES identity.user_account (id),
  location_name text,
  capitalization_date date NOT NULL,
  original_cost numeric(28,8) NOT NULL,
  residual_value numeric(28,8) NOT NULL DEFAULT 0,
  accumulated_depreciation numeric(28,8) NOT NULL DEFAULT 0,
  useful_life_months bigint NOT NULL,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  status text NOT NULL DEFAULT 'draft',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT ast_fa_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT ast_fa_ledger_fk FOREIGN KEY (tenant_id, company_id, ledger_id) REFERENCES finance.ledger (tenant_id, company_id, id),
  CONSTRAINT ast_fa_pol_fk FOREIGN KEY (tenant_id, company_id, policy_id) REFERENCES assets.depreciation_policy (tenant_id, company_id, id),
  CONSTRAINT ast_fa_code_uq UNIQUE (tenant_id, company_id, asset_code),
  CONSTRAINT ast_fa_cost_ck CHECK (original_cost > 0 AND residual_value >= 0 AND residual_value < original_cost AND accumulated_depreciation >= 0 AND accumulated_depreciation <= original_cost - residual_value),
  CONSTRAINT ast_fa_status_ck CHECK (status IN ('draft', 'capitalized', 'fully_depreciated', 'disposed')),
  CONSTRAINT ast_fa_sod_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);

CREATE TABLE assets.depreciation_run (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  asset_id uuid NOT NULL,
  fiscal_period_id uuid NOT NULL,
  period_key text NOT NULL,
  depreciation_amount numeric(28,8) NOT NULL,
  status text NOT NULL DEFAULT 'preview',
  journal_id uuid,
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  posted_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT ast_dep_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT ast_dep_asset_fk FOREIGN KEY (tenant_id, company_id, asset_id) REFERENCES assets.fixed_asset (tenant_id, company_id, id),
  CONSTRAINT ast_dep_uq UNIQUE (tenant_id, company_id, asset_id, period_key),
  CONSTRAINT ast_dep_amt_ck CHECK (depreciation_amount >= 0),
  CONSTRAINT ast_dep_status_ck CHECK (status IN ('preview', 'posted', 'reversed'))
);

CREATE TABLE assets.asset_disposal (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  asset_id uuid NOT NULL,
  disposal_date date NOT NULL,
  disposal_kind text NOT NULL,
  proceeds_amount numeric(28,8) NOT NULL DEFAULT 0,
  disposal_cost numeric(28,8) NOT NULL DEFAULT 0,
  nbv_at_disposal numeric(28,8) NOT NULL,
  gain_loss numeric(28,8) NOT NULL,
  related_party boolean NOT NULL DEFAULT false,
  status text NOT NULL DEFAULT 'draft',
  journal_id uuid,
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT ast_disp_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT ast_disp_asset_fk FOREIGN KEY (tenant_id, company_id, asset_id) REFERENCES assets.fixed_asset (tenant_id, company_id, id),
  CONSTRAINT ast_disp_kind_ck CHECK (disposal_kind IN ('sale', 'scrap', 'write_off')),
  CONSTRAINT ast_disp_status_ck CHECK (status IN ('draft', 'approved', 'posted', 'reversed')),
  CONSTRAINT ast_disp_sod_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);

CREATE TABLE assets.prepaid_tool_item (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  ledger_id uuid NOT NULL,
  code text NOT NULL,
  name text NOT NULL,
  item_kind text NOT NULL DEFAULT 'ccdc',
  custodian_user_id uuid REFERENCES identity.user_account (id),
  location_name text,
  start_date date NOT NULL,
  total_amount numeric(28,8) NOT NULL,
  allocated_amount numeric(28,8) NOT NULL DEFAULT 0,
  total_periods bigint NOT NULL,
  allocated_periods bigint NOT NULL DEFAULT 0,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  status text NOT NULL DEFAULT 'draft',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT ast_prep_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT ast_prep_ledger_fk FOREIGN KEY (tenant_id, company_id, ledger_id) REFERENCES finance.ledger (tenant_id, company_id, id),
  CONSTRAINT ast_prep_code_uq UNIQUE (tenant_id, company_id, code),
  CONSTRAINT ast_prep_kind_ck CHECK (item_kind IN ('ccdc', 'prepaid_expense')),
  CONSTRAINT ast_prep_amt_ck CHECK (total_amount > 0 AND allocated_amount >= 0 AND allocated_amount <= total_amount AND total_periods >= 1 AND allocated_periods >= 0 AND allocated_periods <= total_periods),
  CONSTRAINT ast_prep_status_ck CHECK (status IN ('draft', 'active', 'completed', 'returned', 'written_off')),
  CONSTRAINT ast_prep_sod_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);

ALTER TABLE assets.depreciation_policy ENABLE ROW LEVEL SECURITY;
ALTER TABLE assets.depreciation_policy FORCE ROW LEVEL SECURITY;
CREATE POLICY ast_pol_company_iso ON assets.depreciation_policy USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE assets.fixed_asset ENABLE ROW LEVEL SECURITY;
ALTER TABLE assets.fixed_asset FORCE ROW LEVEL SECURITY;
CREATE POLICY ast_fa_company_iso ON assets.fixed_asset USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE assets.depreciation_run ENABLE ROW LEVEL SECURITY;
ALTER TABLE assets.depreciation_run FORCE ROW LEVEL SECURITY;
CREATE POLICY ast_dep_company_iso ON assets.depreciation_run USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE assets.asset_disposal ENABLE ROW LEVEL SECURITY;
ALTER TABLE assets.asset_disposal FORCE ROW LEVEL SECURITY;
CREATE POLICY ast_disp_company_iso ON assets.asset_disposal USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));
ALTER TABLE assets.prepaid_tool_item ENABLE ROW LEVEL SECURITY;
ALTER TABLE assets.prepaid_tool_item FORCE ROW LEVEL SECURITY;
CREATE POLICY ast_prep_company_iso ON assets.prepaid_tool_item USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

GRANT SELECT, INSERT, UPDATE ON assets.depreciation_policy, assets.fixed_asset, assets.depreciation_run, assets.asset_disposal, assets.prepaid_tool_item TO erp_app;
GRANT SELECT ON assets.depreciation_policy, assets.fixed_asset, assets.depreciation_run, assets.asset_disposal, assets.prepaid_tool_item TO erp_report;
