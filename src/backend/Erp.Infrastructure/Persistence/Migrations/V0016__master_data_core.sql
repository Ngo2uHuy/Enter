-- capability: MDM-01, MDM-02, MDM-03, MDM-04, MDM-05, MDM-06, MDM-08
-- adr: ADR-003, ADR-004, ADR-013
-- V0016: dữ liệu chủ (Party + bank approval + merge, Item/UOM conversion, Exchange rates, Payment terms, VN admin units, CoA role bindings).

CREATE SCHEMA IF NOT EXISTS master AUTHORIZATION erp_owner;
GRANT USAGE ON SCHEMA master TO erp_app, erp_report;
-- scope: control-plane (danh mục đơn vị hành chính có hiệu lực theo ngày: NQ202/2025/QH15 & QĐ19/2025/QĐ-TTg).
CREATE TABLE master.admin_unit (
  country_code text NOT NULL,
  unit_code text NOT NULL,
  name text NOT NULL,
  level text NOT NULL,
  parent_code text,
  effective_from date NOT NULL,
  effective_to date,
  legal_basis text NOT NULL,
  CONSTRAINT admin_unit_pk PRIMARY KEY (country_code, unit_code, effective_from),
  CONSTRAINT admin_unit_level_ck CHECK (level IN ('province', 'district', 'commune')),
  CONSTRAINT admin_unit_effective_ck CHECK (effective_to IS NULL OR effective_to >= effective_from)
);

CREATE TABLE master.payment_term (
  tenant_id uuid NOT NULL REFERENCES platform.tenant (id),
  id uuid NOT NULL,
  code text NOT NULL,
  name text NOT NULL,
  net_days bigint NOT NULL DEFAULT 30,
  cutoff_day bigint,
  holiday_policy text NOT NULL DEFAULT 'next_business_day',
  status text NOT NULL DEFAULT 'active',
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT payment_term_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT payment_term_code_uq UNIQUE (tenant_id, code),
  CONSTRAINT payment_term_days_ck CHECK (net_days BETWEEN 0 AND 3650 AND (cutoff_day IS NULL OR cutoff_day BETWEEN 1 AND 31)),
  CONSTRAINT payment_term_holiday_ck CHECK (holiday_policy IN ('next_business_day', 'previous_business_day', 'exact')),
  CONSTRAINT payment_term_status_ck CHECK (status IN ('active', 'inactive'))
);

CREATE TABLE master.party (
  tenant_id uuid NOT NULL REFERENCES platform.tenant (id),
  id uuid NOT NULL,
  code text NOT NULL,
  legal_name text NOT NULL,
  party_kind text NOT NULL DEFAULT 'organization',
  is_customer boolean NOT NULL DEFAULT false,
  is_supplier boolean NOT NULL DEFAULT false,
  tax_id text,
  national_id text,
  address_line text,
  admin_unit_code text,
  status text NOT NULL DEFAULT 'active',
  merged_into_party_id uuid,
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT party_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT party_code_uq UNIQUE (tenant_id, code),
  CONSTRAINT party_kind_ck CHECK (party_kind IN ('organization', 'individual')),
  CONSTRAINT party_role_ck CHECK (is_customer OR is_supplier),
  CONSTRAINT party_status_ck CHECK (status IN ('active', 'inactive', 'merged')),
  CONSTRAINT party_merge_fk FOREIGN KEY (tenant_id, merged_into_party_id) REFERENCES master.party (tenant_id, id),
  CONSTRAINT party_merge_ck CHECK ((status <> 'merged' AND merged_into_party_id IS NULL) OR (status = 'merged' AND merged_into_party_id IS NOT NULL AND merged_into_party_id <> id))
);

CREATE TABLE master.party_company_override (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  party_id uuid NOT NULL,
  payment_term_id uuid,
  credit_limit numeric(28,8) NOT NULL DEFAULT 0,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  status text NOT NULL DEFAULT 'active',
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT party_override_pk PRIMARY KEY (tenant_id, company_id, party_id),
  CONSTRAINT party_override_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT party_override_party_fk FOREIGN KEY (tenant_id, party_id) REFERENCES master.party (tenant_id, id),
  CONSTRAINT party_override_term_fk FOREIGN KEY (tenant_id, payment_term_id) REFERENCES master.payment_term (tenant_id, id),
  CONSTRAINT party_override_credit_ck CHECK (credit_limit >= 0)
);

CREATE TABLE master.party_bank_account (
  tenant_id uuid NOT NULL REFERENCES platform.tenant (id),
  id uuid NOT NULL,
  party_id uuid NOT NULL,
  bank_name text NOT NULL,
  bank_code text,
  account_number text NOT NULL,
  account_holder text NOT NULL,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  status text NOT NULL DEFAULT 'pending_approval',
  proposed_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  approved_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT party_bank_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT party_bank_party_fk FOREIGN KEY (tenant_id, party_id) REFERENCES master.party (tenant_id, id),
  CONSTRAINT party_bank_status_ck CHECK (status IN ('pending_approval', 'active', 'inactive')),
  CONSTRAINT party_bank_approval_ck CHECK (status <> 'active' OR (approved_by IS NOT NULL AND approved_at IS NOT NULL AND approved_by <> proposed_by))
);

CREATE TABLE master.party_merge_log (
  tenant_id uuid NOT NULL REFERENCES platform.tenant (id),
  id uuid NOT NULL,
  source_party_id uuid NOT NULL,
  target_party_id uuid NOT NULL,
  merged_by uuid NOT NULL REFERENCES identity.user_account (id),
  reason text NOT NULL,
  merged_at timestamptz NOT NULL DEFAULT clock_timestamp(),
  CONSTRAINT party_merge_log_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT party_merge_src_fk FOREIGN KEY (tenant_id, source_party_id) REFERENCES master.party (tenant_id, id),
  CONSTRAINT party_merge_tgt_fk FOREIGN KEY (tenant_id, target_party_id) REFERENCES master.party (tenant_id, id),
  CONSTRAINT party_merge_diff_ck CHECK (source_party_id <> target_party_id AND length(btrim(reason)) BETWEEN 1 AND 500)
);

CREATE TABLE master.uom (
  tenant_id uuid NOT NULL REFERENCES platform.tenant (id),
  id uuid NOT NULL,
  code text NOT NULL,
  name text NOT NULL,
  category text NOT NULL DEFAULT 'unit',
  decimal_precision bigint NOT NULL DEFAULT 0,
  status text NOT NULL DEFAULT 'active',
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT uom_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT uom_code_uq UNIQUE (tenant_id, code),
  CONSTRAINT uom_precision_ck CHECK (decimal_precision BETWEEN 0 AND 8),
  CONSTRAINT uom_status_ck CHECK (status IN ('active', 'inactive'))
);

CREATE TABLE master.item (
  tenant_id uuid NOT NULL REFERENCES platform.tenant (id),
  id uuid NOT NULL,
  sku text NOT NULL,
  name text NOT NULL,
  item_type text NOT NULL DEFAULT 'goods',
  category_code text,
  base_uom_id uuid NOT NULL,
  valuation_method text NOT NULL DEFAULT 'moving_average',
  default_inventory_role text,
  default_revenue_role text,
  default_cogs_role text,
  status text NOT NULL DEFAULT 'active',
  created_at timestamptz NOT NULL DEFAULT now(),
  updated_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT item_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT item_sku_uq UNIQUE (tenant_id, sku),
  CONSTRAINT item_uom_fk FOREIGN KEY (tenant_id, base_uom_id) REFERENCES master.uom (tenant_id, id),
  CONSTRAINT item_type_ck CHECK (item_type IN ('goods', 'material', 'finished', 'tool', 'service')),
  CONSTRAINT item_val_ck CHECK (valuation_method IN ('moving_average', 'fifo', 'periodic_average', 'specific')),
  CONSTRAINT item_status_ck CHECK (status IN ('active', 'discontinued'))
);

CREATE TABLE master.item_uom_conversion (
  tenant_id uuid NOT NULL REFERENCES platform.tenant (id),
  id uuid NOT NULL,
  item_id uuid NOT NULL,
  from_uom_id uuid NOT NULL,
  to_uom_id uuid NOT NULL,
  factor numeric(28,8) NOT NULL,
  rounding_scale bigint NOT NULL DEFAULT 4,
  status text NOT NULL DEFAULT 'active',
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT item_uom_conv_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT item_uom_conv_item_fk FOREIGN KEY (tenant_id, item_id) REFERENCES master.item (tenant_id, id),
  CONSTRAINT item_uom_conv_from_fk FOREIGN KEY (tenant_id, from_uom_id) REFERENCES master.uom (tenant_id, id),
  CONSTRAINT item_uom_conv_to_fk FOREIGN KEY (tenant_id, to_uom_id) REFERENCES master.uom (tenant_id, id),
  CONSTRAINT item_uom_conv_uq UNIQUE (tenant_id, item_id, from_uom_id, to_uom_id),
  CONSTRAINT item_uom_conv_ck CHECK (from_uom_id <> to_uom_id AND factor > 0 AND rounding_scale BETWEEN 0 AND 8 AND status IN ('active', 'inactive'))
);

CREATE TABLE master.exchange_rate (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  rate_type text NOT NULL,
  from_currency text NOT NULL REFERENCES platform.currency (code),
  to_currency text NOT NULL REFERENCES platform.currency (code),
  quote_basis text NOT NULL DEFAULT 'direct',
  rate numeric(28,12) NOT NULL,
  effective_date date NOT NULL,
  source_name text NOT NULL,
  status text NOT NULL DEFAULT 'draft',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  approved_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT exchange_rate_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT exchange_rate_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT exchange_rate_pair_ck CHECK (from_currency <> to_currency AND rate > 0),
  CONSTRAINT exchange_rate_type_ck CHECK (rate_type IN ('spot', 'buy', 'sell', 'closing', 'customs')),
  CONSTRAINT exchange_rate_basis_ck CHECK (quote_basis IN ('direct', 'indirect')),
  CONSTRAINT exchange_rate_status_ck CHECK (status IN ('draft', 'approved', 'superseded')),
  CONSTRAINT exchange_rate_approval_ck CHECK (status <> 'approved' OR (approved_by IS NOT NULL AND approved_at IS NOT NULL AND approved_by <> created_by))
);
CREATE INDEX exchange_rate_lookup_ix ON master.exchange_rate (tenant_id, company_id, rate_type, from_currency, to_currency, effective_date DESC);

CREATE TABLE master.coa_account_role_binding (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  regime_id text NOT NULL,
  fiscal_year bigint NOT NULL,
  account_role text NOT NULL,
  account_id uuid NOT NULL,
  required_dimensions text[] NOT NULL DEFAULT '{}'::text[],
  binding_status text NOT NULL DEFAULT 'draft',
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT coa_binding_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT coa_binding_account_fk FOREIGN KEY (tenant_id, company_id, account_id) REFERENCES finance.account (tenant_id, company_id, id),
  CONSTRAINT coa_binding_uq UNIQUE (tenant_id, company_id, regime_id, fiscal_year, account_role),
  CONSTRAINT coa_binding_regime_ck CHECK (regime_id IN ('TT99', 'TT133', 'TT58')),
  CONSTRAINT coa_binding_status_ck CHECK (binding_status IN ('draft', 'verified', 'active'))
);

ALTER TABLE master.payment_term ENABLE ROW LEVEL SECURITY;
ALTER TABLE master.payment_term FORCE ROW LEVEL SECURITY;
CREATE POLICY payment_term_tenant_iso ON master.payment_term USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE master.party ENABLE ROW LEVEL SECURITY;
ALTER TABLE master.party FORCE ROW LEVEL SECURITY;
CREATE POLICY party_tenant_iso ON master.party USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE master.party_company_override ENABLE ROW LEVEL SECURITY;
ALTER TABLE master.party_company_override FORCE ROW LEVEL SECURITY;
CREATE POLICY party_override_company_iso ON master.party_company_override USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE master.party_bank_account ENABLE ROW LEVEL SECURITY;
ALTER TABLE master.party_bank_account FORCE ROW LEVEL SECURITY;
CREATE POLICY party_bank_tenant_iso ON master.party_bank_account USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE master.party_merge_log ENABLE ROW LEVEL SECURITY;
ALTER TABLE master.party_merge_log FORCE ROW LEVEL SECURITY;
CREATE POLICY party_merge_tenant_iso ON master.party_merge_log USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE master.uom ENABLE ROW LEVEL SECURITY;
ALTER TABLE master.uom FORCE ROW LEVEL SECURITY;
CREATE POLICY uom_tenant_iso ON master.uom USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE master.item ENABLE ROW LEVEL SECURITY;
ALTER TABLE master.item FORCE ROW LEVEL SECURITY;
CREATE POLICY item_tenant_iso ON master.item USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE master.item_uom_conversion ENABLE ROW LEVEL SECURITY;
ALTER TABLE master.item_uom_conversion FORCE ROW LEVEL SECURITY;
CREATE POLICY item_uom_conv_tenant_iso ON master.item_uom_conversion USING (platform.tenant_visible(tenant_id)) WITH CHECK (platform.tenant_visible(tenant_id));

ALTER TABLE master.exchange_rate ENABLE ROW LEVEL SECURITY;
ALTER TABLE master.exchange_rate FORCE ROW LEVEL SECURITY;
CREATE POLICY exchange_rate_company_iso ON master.exchange_rate USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE master.coa_account_role_binding ENABLE ROW LEVEL SECURITY;
ALTER TABLE master.coa_account_role_binding FORCE ROW LEVEL SECURITY;
CREATE POLICY coa_binding_company_iso ON master.coa_account_role_binding USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

CREATE FUNCTION master.guard_account_in_use() RETURNS trigger LANGUAGE plpgsql SET search_path = pg_catalog AS $$
BEGIN
  IF (NEW.account_type IS DISTINCT FROM OLD.account_type OR NEW.normal_side IS DISTINCT FROM OLD.normal_side OR (OLD.status = 'active' AND NEW.status = 'inactive'))
     AND EXISTS (SELECT 1 FROM finance.journal_line l WHERE l.tenant_id = NEW.tenant_id AND l.company_id = NEW.company_id AND l.account_id = NEW.id) THEN
    RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'mdm.coa.account_in_use';
  END IF;
  RETURN NEW;
END $$;
REVOKE ALL ON FUNCTION master.guard_account_in_use() FROM PUBLIC;
CREATE TRIGGER mdm_account_in_use_guard BEFORE UPDATE ON finance.account FOR EACH ROW EXECUTE FUNCTION master.guard_account_in_use();

GRANT SELECT ON master.admin_unit TO erp_app, erp_report;
GRANT SELECT, INSERT, UPDATE ON master.payment_term, master.party, master.party_company_override, master.party_bank_account,
  master.party_merge_log, master.uom, master.item, master.item_uom_conversion, master.exchange_rate, master.coa_account_role_binding TO erp_app;
GRANT SELECT ON master.payment_term, master.party, master.party_company_override, master.uom, master.item, master.item_uom_conversion,
  master.exchange_rate, master.coa_account_role_binding TO erp_report;
