-- capability: FND-01, FND-02, FND-03, FND-04, FND-05, FND-06
-- adr: ADR-003, ADR-013, ADR-015
-- V0013: nền tảng tổ chức — provisioning idempotent, tập đoàn/pháp nhân có khóa sau posting & maker/checker,
-- cây đơn vị tổ chức chặn vòng lặp, kho/vị trí theo công ty và hạn mức entitlement.

ALTER TABLE platform.tenant
  ADD COLUMN onboarding_state text NOT NULL DEFAULT 'pending_owner',
  ADD COLUMN owner_user_id uuid REFERENCES identity.user_account (id),
  ADD COLUMN provisioning_key text;
ALTER TABLE platform.tenant
  ADD CONSTRAINT tenant_onboarding_ck CHECK (onboarding_state IN ('pending_owner', 'owner_bootstrapped', 'active'));
CREATE UNIQUE INDEX tenant_provisioning_key_uq ON platform.tenant (provisioning_key) WHERE provisioning_key IS NOT NULL;
-- scope: control-plane (nhật ký idempotent cho FND-01 provisioning theo provisioning_key; không chứa dữ liệu nghiệp vụ tenant).
CREATE TABLE platform.tenant_provisioning_log (
  provisioning_key text PRIMARY KEY,
  tenant_id uuid NOT NULL REFERENCES platform.tenant (id),
  cell_id text NOT NULL,
  home_region text NOT NULL,
  plan_id text NOT NULL,
  owner_email text NOT NULL,
  status text NOT NULL DEFAULT 'completed',
  created_at timestamptz NOT NULL DEFAULT clock_timestamp(),
  CONSTRAINT tenant_prov_key_ck CHECK (length(btrim(provisioning_key)) BETWEEN 8 AND 128),
  CONSTRAINT tenant_prov_status_ck CHECK (status IN ('completed', 'failed'))
);

CREATE TABLE platform.entity_group (
  tenant_id uuid NOT NULL REFERENCES platform.tenant (id),
  id uuid NOT NULL,
  code text NOT NULL,
  name text NOT NULL,
  reporting_currency text NOT NULL REFERENCES platform.currency (code),
  state text NOT NULL DEFAULT 'active',
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT entity_group_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT entity_group_code_uq UNIQUE (tenant_id, code),
  CONSTRAINT entity_group_state_ck CHECK (state IN ('active', 'inactive'))
);

ALTER TABLE platform.company
  ADD COLUMN group_id uuid,
  ADD COLUMN fiscal_year_start_month bigint NOT NULL DEFAULT 1,
  ADD COLUMN accounting_regime text NOT NULL DEFAULT 'TT99';
ALTER TABLE platform.company
  ADD CONSTRAINT company_group_fk FOREIGN KEY (tenant_id, group_id) REFERENCES platform.entity_group (tenant_id, id),
  ADD CONSTRAINT company_fiscal_month_ck CHECK (fiscal_year_start_month BETWEEN 1 AND 12),
  ADD CONSTRAINT company_regime_ck CHECK (accounting_regime IN ('TT99', 'TT133', 'TT58'));

-- Tenant-shared maker/checker cho thay đổi thông tin pháp nhân nhạy cảm (tên pháp lý, MST, tiền tệ, chế độ kế toán).
CREATE TABLE platform.company_change_request (
  tenant_id uuid NOT NULL REFERENCES platform.tenant (id),
  id uuid NOT NULL,
  target_company_id uuid NOT NULL,
  base_version bigint NOT NULL,
  legal_name text NOT NULL,
  tax_registration text,
  functional_currency text NOT NULL REFERENCES platform.currency (code),
  accounting_regime text NOT NULL,
  status text NOT NULL DEFAULT 'pending_approval',
  proposed_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  approved_at timestamptz,
  checksum text NOT NULL,
  reason text NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  CONSTRAINT company_change_pk PRIMARY KEY (tenant_id, id),
  CONSTRAINT company_change_target_fk FOREIGN KEY (tenant_id, target_company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT company_change_regime_ck CHECK (accounting_regime IN ('TT99', 'TT133', 'TT58')),
  CONSTRAINT company_change_status_ck CHECK (status IN ('pending_approval', 'approved', 'superseded')),
  CONSTRAINT company_change_reason_ck CHECK (length(btrim(reason)) BETWEEN 1 AND 500),
  CONSTRAINT company_change_approval_ck CHECK (status <> 'approved' OR (approved_by IS NOT NULL AND approved_at IS NOT NULL AND approved_by <> proposed_by))
);

CREATE TABLE platform.org_unit (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  code text NOT NULL,
  name text NOT NULL,
  unit_type text NOT NULL,
  parent_id uuid,
  tax_registration text,
  state text NOT NULL DEFAULT 'active',
  effective_from date NOT NULL,
  effective_to date,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT org_unit_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT org_unit_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT org_unit_parent_fk FOREIGN KEY (tenant_id, company_id, parent_id) REFERENCES platform.org_unit (tenant_id, company_id, id),
  CONSTRAINT org_unit_code_uq UNIQUE (tenant_id, company_id, code),
  CONSTRAINT org_unit_type_ck CHECK (unit_type IN ('branch', 'site', 'department', 'cost_center')),
  CONSTRAINT org_unit_state_ck CHECK (state IN ('active', 'inactive')),
  CONSTRAINT org_unit_self_parent_ck CHECK (parent_id IS NULL OR parent_id <> id),
  CONSTRAINT org_unit_effective_ck CHECK (effective_to IS NULL OR effective_to >= effective_from)
);
CREATE INDEX org_unit_parent_ix ON platform.org_unit (tenant_id, company_id, parent_id);

CREATE TABLE platform.warehouse (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  code text NOT NULL,
  name text NOT NULL,
  org_unit_id uuid,
  warehouse_type text NOT NULL DEFAULT 'standard',
  allow_negative_stock boolean NOT NULL DEFAULT false,
  state text NOT NULL DEFAULT 'active',
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT warehouse_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT warehouse_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT warehouse_org_unit_fk FOREIGN KEY (tenant_id, company_id, org_unit_id) REFERENCES platform.org_unit (tenant_id, company_id, id),
  CONSTRAINT warehouse_code_uq UNIQUE (tenant_id, company_id, code),
  CONSTRAINT warehouse_type_ck CHECK (warehouse_type IN ('standard', 'transit', 'quarantine', 'consignment')),
  CONSTRAINT warehouse_state_ck CHECK (state IN ('active', 'inactive'))
);

CREATE TABLE platform.warehouse_location (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  warehouse_id uuid NOT NULL,
  code text NOT NULL,
  name text NOT NULL,
  location_type text NOT NULL DEFAULT 'storage',
  state text NOT NULL DEFAULT 'active',
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT warehouse_location_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT warehouse_location_wh_fk FOREIGN KEY (tenant_id, company_id, warehouse_id) REFERENCES platform.warehouse (tenant_id, company_id, id),
  CONSTRAINT warehouse_location_code_uq UNIQUE (tenant_id, company_id, warehouse_id, code),
  CONSTRAINT warehouse_location_type_ck CHECK (location_type IN ('storage', 'receiving', 'shipping', 'staging', 'quarantine')),
  CONSTRAINT warehouse_location_state_ck CHECK (state IN ('active', 'inactive'))
);

CREATE TABLE platform.tenant_entitlement (
  tenant_id uuid PRIMARY KEY REFERENCES platform.tenant (id),
  plan_code text NOT NULL DEFAULT 'S1-STD',
  max_users bigint NOT NULL DEFAULT 25,
  max_companies bigint NOT NULL DEFAULT 3,
  max_storage_gb bigint NOT NULL DEFAULT 50,
  api_rpm_limit bigint NOT NULL DEFAULT 600,
  enabled_modules text[] NOT NULL DEFAULT ARRAY['FND','IAM','MDM','WFL','DOC','SAL','PUR','INV','FIN','AR','AP','CAS','TAX','AST','GRC','INT','OPS','UXD','CFG'],
  grace_days bigint NOT NULL DEFAULT 14,
  grace_until timestamptz,
  state text NOT NULL DEFAULT 'active',
  updated_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT tenant_entitlement_bounds_ck CHECK (
    max_users >= 1 AND max_companies >= 1 AND max_storage_gb >= 1 AND
    api_rpm_limit >= 60 AND grace_days BETWEEN 0 AND 90),
  CONSTRAINT tenant_entitlement_state_ck CHECK (state IN ('active', 'grace', 'throttled'))
);

ALTER TABLE platform.tenant_provisioning_log ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.tenant_provisioning_log FORCE ROW LEVEL SECURITY;
CREATE POLICY tenant_prov_platform ON platform.tenant_provisioning_log FOR ALL USING (
  platform.current_tenant_id() IS NULL AND platform.current_principal() = 'platform' AND cell_id = nullif(current_setting('erp.cell_id', true), ''))
  WITH CHECK (platform.current_tenant_id() IS NULL AND platform.current_principal() = 'platform' AND cell_id = nullif(current_setting('erp.cell_id', true), ''));

ALTER TABLE platform.entity_group ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.entity_group FORCE ROW LEVEL SECURITY;
CREATE POLICY entity_group_read ON platform.entity_group FOR SELECT USING (platform.tenant_visible(tenant_id));
CREATE POLICY entity_group_write ON platform.entity_group FOR INSERT WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);
CREATE POLICY entity_group_update ON platform.entity_group FOR UPDATE USING (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0)
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);

ALTER TABLE platform.company_change_request ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.company_change_request FORCE ROW LEVEL SECURITY;
CREATE POLICY company_change_read ON platform.company_change_request FOR SELECT USING (platform.tenant_visible(tenant_id));
CREATE POLICY company_change_insert ON platform.company_change_request FOR INSERT WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);
CREATE POLICY company_change_update ON platform.company_change_request FOR UPDATE USING (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0)
  WITH CHECK (platform.tenant_visible(tenant_id) AND cardinality(platform.current_company_ids()) = 0);

ALTER TABLE platform.org_unit ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.org_unit FORCE ROW LEVEL SECURITY;
CREATE POLICY org_unit_company_isolation ON platform.org_unit
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE platform.warehouse ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.warehouse FORCE ROW LEVEL SECURITY;
CREATE POLICY warehouse_company_isolation ON platform.warehouse
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE platform.warehouse_location ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.warehouse_location FORCE ROW LEVEL SECURITY;
CREATE POLICY warehouse_location_company_isolation ON platform.warehouse_location
  USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE platform.tenant_entitlement ENABLE ROW LEVEL SECURITY;
ALTER TABLE platform.tenant_entitlement FORCE ROW LEVEL SECURITY;
CREATE POLICY tenant_entitlement_read ON platform.tenant_entitlement FOR SELECT USING (
  platform.tenant_visible(tenant_id) OR (platform.current_tenant_id() IS NULL AND platform.current_principal() = 'platform'));
CREATE POLICY tenant_entitlement_platform_write ON platform.tenant_entitlement FOR INSERT
  WITH CHECK (platform.current_tenant_id() IS NULL AND platform.current_principal() = 'platform');
CREATE POLICY tenant_entitlement_platform_update ON platform.tenant_entitlement FOR UPDATE
  USING (platform.current_tenant_id() IS NULL AND platform.current_principal() = 'platform')
  WITH CHECK (platform.current_tenant_id() IS NULL AND platform.current_principal() = 'platform');

CREATE FUNCTION platform.guard_company_posted() RETURNS trigger LANGUAGE plpgsql SET search_path = pg_catalog AS $$
BEGIN
  IF (NEW.functional_currency IS DISTINCT FROM OLD.functional_currency OR NEW.accounting_regime IS DISTINCT FROM OLD.accounting_regime)
     AND EXISTS (SELECT 1 FROM finance.journal j WHERE j.tenant_id = NEW.tenant_id AND j.company_id = NEW.id AND j.state = 'posted') THEN
    RAISE EXCEPTION USING ERRCODE = 'ERC01', MESSAGE = 'fnd.company.locked_after_posting';
  END IF;
  RETURN NEW;
END $$;
REVOKE ALL ON FUNCTION platform.guard_company_posted() FROM PUBLIC;
CREATE TRIGGER company_posted_guard BEFORE UPDATE ON platform.company FOR EACH ROW EXECUTE FUNCTION platform.guard_company_posted();

CREATE FUNCTION platform.guard_org_unit_cycle() RETURNS trigger LANGUAGE plpgsql SET search_path = pg_catalog AS $$
DECLARE v_cycle boolean;
BEGIN
  IF NEW.parent_id IS NOT NULL THEN
    WITH RECURSIVE anc(id, parent_id, depth) AS (
      SELECT o.id, o.parent_id, 1 FROM platform.org_unit o
      WHERE o.tenant_id = NEW.tenant_id AND o.company_id = NEW.company_id AND o.id = NEW.parent_id
      UNION ALL
      SELECT o.id, o.parent_id, a.depth + 1 FROM platform.org_unit o
      JOIN anc a ON o.tenant_id = NEW.tenant_id AND o.company_id = NEW.company_id AND o.id = a.parent_id
      WHERE a.depth < 32
    )
    SELECT EXISTS (SELECT 1 FROM anc WHERE id = NEW.id OR depth >= 32) INTO v_cycle;
    IF v_cycle THEN
      RAISE EXCEPTION USING ERRCODE = 'ERB01', MESSAGE = 'fnd.org_unit.cycle_detected';
    END IF;
  END IF;
  RETURN NEW;
END $$;
REVOKE ALL ON FUNCTION platform.guard_org_unit_cycle() FROM PUBLIC;
CREATE TRIGGER org_unit_cycle_guard BEFORE INSERT OR UPDATE ON platform.org_unit FOR EACH ROW EXECUTE FUNCTION platform.guard_org_unit_cycle();

GRANT SELECT, INSERT, UPDATE ON platform.tenant, platform.tenant_placement, platform.tenant_provisioning_log,
  platform.entity_group, platform.company_change_request, platform.org_unit, platform.warehouse,
  platform.warehouse_location, platform.tenant_entitlement TO erp_app;
GRANT SELECT ON platform.entity_group, platform.org_unit, platform.warehouse, platform.warehouse_location TO erp_report;
