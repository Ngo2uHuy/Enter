-- capability: SAL-01, SAL-02, SAL-03, SAL-04, SAL-05, SAL-06, SAL-07
-- adr: ADR-003, ADR-004, ADR-013
-- V0029: bán hàng O2C (báo giá SAL-01, đơn bán & tái duyệt amendment SAL-02, bảng giá & trần chiết khấu SAL-03,
-- kiểm tra hạn mức tín dụng & override SAL-04, giao hàng từng phần/backorder/157 SAL-05,
-- yêu cầu xuất HĐ idempotent SAL-06, trả hàng/RMA SAL-07).

CREATE SCHEMA IF NOT EXISTS sales AUTHORIZATION erp_owner;
GRANT USAGE ON SCHEMA sales TO erp_app, erp_report;

CREATE TABLE sales.price_list (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  code text NOT NULL,
  name text NOT NULL,
  item_id uuid NOT NULL,
  unit_price numeric(28,8) NOT NULL,
  max_discount_pct numeric(10,6) NOT NULL DEFAULT 0,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  effective_from date NOT NULL,
  effective_to date,
  status text NOT NULL DEFAULT 'draft',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT sal_pl_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT sal_pl_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT sal_pl_item_fk FOREIGN KEY (tenant_id, item_id) REFERENCES master.item (tenant_id, id),
  CONSTRAINT sal_pl_code_uq UNIQUE (tenant_id, company_id, code),
  CONSTRAINT sal_pl_price_ck CHECK (unit_price >= 0 AND max_discount_pct >= 0 AND max_discount_pct <= 1),
  CONSTRAINT sal_pl_eff_ck CHECK (effective_to IS NULL OR effective_to >= effective_from),
  CONSTRAINT sal_pl_status_ck CHECK (status IN ('draft', 'active', 'retired')),
  CONSTRAINT sal_pl_sod_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);

CREATE TABLE sales.sales_quote (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  quote_no text NOT NULL,
  customer_party_id uuid NOT NULL,
  item_id uuid NOT NULL,
  quantity numeric(28,8) NOT NULL,
  unit_price numeric(28,8) NOT NULL,
  discount_pct numeric(10,6) NOT NULL DEFAULT 0,
  tax_rate numeric(10,6) NOT NULL DEFAULT 0,
  total_amount numeric(28,8) NOT NULL,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  valid_until date NOT NULL,
  revision_no bigint NOT NULL DEFAULT 1,
  status text NOT NULL DEFAULT 'draft',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT sal_qt_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT sal_qt_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT sal_qt_party_fk FOREIGN KEY (tenant_id, customer_party_id) REFERENCES master.party (tenant_id, id),
  CONSTRAINT sal_qt_item_fk FOREIGN KEY (tenant_id, item_id) REFERENCES master.item (tenant_id, id),
  CONSTRAINT sal_qt_no_uq UNIQUE (tenant_id, company_id, quote_no),
  CONSTRAINT sal_qt_amt_ck CHECK (quantity > 0 AND unit_price >= 0 AND discount_pct >= 0 AND discount_pct <= 1 AND total_amount >= 0),
  CONSTRAINT sal_qt_status_ck CHECK (status IN ('draft', 'submitted', 'approved', 'expired', 'cancelled')),
  CONSTRAINT sal_qt_sod_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);

CREATE TABLE sales.sales_order (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  order_no text NOT NULL,
  customer_party_id uuid NOT NULL,
  item_id uuid NOT NULL,
  quantity numeric(28,8) NOT NULL,
  delivered_qty numeric(28,8) NOT NULL DEFAULT 0,
  billed_qty numeric(28,8) NOT NULL DEFAULT 0,
  unit_price numeric(28,8) NOT NULL,
  discount_pct numeric(10,6) NOT NULL DEFAULT 0,
  tax_rate numeric(10,6) NOT NULL DEFAULT 0,
  total_amount numeric(28,8) NOT NULL,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  order_date date NOT NULL,
  is_consignment boolean NOT NULL DEFAULT false,
  revision_no bigint NOT NULL DEFAULT 1,
  status text NOT NULL DEFAULT 'draft',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT sal_so_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT sal_so_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT sal_so_party_fk FOREIGN KEY (tenant_id, customer_party_id) REFERENCES master.party (tenant_id, id),
  CONSTRAINT sal_so_item_fk FOREIGN KEY (tenant_id, item_id) REFERENCES master.item (tenant_id, id),
  CONSTRAINT sal_so_no_uq UNIQUE (tenant_id, company_id, order_no),
  CONSTRAINT sal_so_qty_ck CHECK (quantity > 0 AND delivered_qty >= 0 AND delivered_qty <= quantity AND billed_qty >= 0 AND billed_qty <= quantity),
  CONSTRAINT sal_so_status_ck CHECK (status IN ('draft', 'submitted', 'approved', 'partially_delivered', 'delivered', 'cancelled')),
  CONSTRAINT sal_so_sod_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);

CREATE TABLE sales.credit_check (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  sales_order_id uuid NOT NULL,
  customer_party_id uuid NOT NULL,
  credit_limit numeric(28,8) NOT NULL,
  current_exposure numeric(28,8) NOT NULL,
  order_amount numeric(28,8) NOT NULL,
  has_overdue boolean NOT NULL DEFAULT false,
  status text NOT NULL DEFAULT 'held',
  override_reason text,
  override_expires_at timestamptz,
  checked_by uuid NOT NULL REFERENCES identity.user_account (id),
  override_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT sal_cc_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT sal_cc_so_fk FOREIGN KEY (tenant_id, company_id, sales_order_id) REFERENCES sales.sales_order (tenant_id, company_id, id),
  CONSTRAINT sal_cc_party_fk FOREIGN KEY (tenant_id, customer_party_id) REFERENCES master.party (tenant_id, id),
  CONSTRAINT sal_cc_status_ck CHECK (status IN ('passed', 'held', 'overridden')),
  CONSTRAINT sal_cc_sod_ck CHECK (override_by IS NULL OR override_by <> checked_by)
);

CREATE TABLE sales.sales_delivery (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  delivery_no text NOT NULL,
  sales_order_id uuid NOT NULL,
  warehouse_id uuid NOT NULL,
  item_id uuid NOT NULL,
  quantity numeric(28,8) NOT NULL,
  returned_qty numeric(28,8) NOT NULL DEFAULT 0,
  delivery_date date NOT NULL,
  control_transferred boolean NOT NULL DEFAULT true,
  status text NOT NULL DEFAULT 'posted',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  posted_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT sal_del_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT sal_del_so_fk FOREIGN KEY (tenant_id, company_id, sales_order_id) REFERENCES sales.sales_order (tenant_id, company_id, id),
  CONSTRAINT sal_del_wh_fk FOREIGN KEY (tenant_id, company_id, warehouse_id) REFERENCES platform.warehouse (tenant_id, company_id, id),
  CONSTRAINT sal_del_item_fk FOREIGN KEY (tenant_id, item_id) REFERENCES master.item (tenant_id, id),
  CONSTRAINT sal_del_no_uq UNIQUE (tenant_id, company_id, delivery_no),
  CONSTRAINT sal_del_qty_ck CHECK (quantity > 0 AND returned_qty >= 0 AND returned_qty <= quantity),
  CONSTRAINT sal_del_status_ck CHECK (status IN ('draft', 'posted', 'reversed'))
);

CREATE TABLE sales.invoice_request (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  request_ref text NOT NULL,
  sales_order_id uuid NOT NULL,
  delivery_id uuid,
  billable_qty numeric(28,8) NOT NULL,
  billable_amount numeric(28,8) NOT NULL,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  status text NOT NULL DEFAULT 'requested',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT sal_ireq_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT sal_ireq_so_fk FOREIGN KEY (tenant_id, company_id, sales_order_id) REFERENCES sales.sales_order (tenant_id, company_id, id),
  CONSTRAINT sal_ireq_del_fk FOREIGN KEY (tenant_id, company_id, delivery_id) REFERENCES sales.sales_delivery (tenant_id, company_id, id),
  CONSTRAINT sal_ireq_ref_uq UNIQUE (tenant_id, company_id, request_ref),
  CONSTRAINT sal_ireq_qty_ck CHECK (billable_qty > 0 AND billable_amount >= 0),
  CONSTRAINT sal_ireq_status_ck CHECK (status IN ('requested', 'invoiced', 'cancelled'))
);

CREATE TABLE sales.sales_return (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  return_no text NOT NULL,
  delivery_id uuid NOT NULL,
  warehouse_id uuid NOT NULL,
  item_id uuid NOT NULL,
  quantity numeric(28,8) NOT NULL,
  reason text NOT NULL,
  status text NOT NULL DEFAULT 'draft',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  posted_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT sal_ret_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT sal_ret_del_fk FOREIGN KEY (tenant_id, company_id, delivery_id) REFERENCES sales.sales_delivery (tenant_id, company_id, id),
  CONSTRAINT sal_ret_wh_fk FOREIGN KEY (tenant_id, company_id, warehouse_id) REFERENCES platform.warehouse (tenant_id, company_id, id),
  CONSTRAINT sal_ret_item_fk FOREIGN KEY (tenant_id, item_id) REFERENCES master.item (tenant_id, id),
  CONSTRAINT sal_ret_no_uq UNIQUE (tenant_id, company_id, return_no),
  CONSTRAINT sal_ret_qty_ck CHECK (quantity > 0),
  CONSTRAINT sal_ret_status_ck CHECK (status IN ('draft', 'approved', 'posted')),
  CONSTRAINT sal_ret_sod_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);


ALTER TABLE sales.price_list ENABLE ROW LEVEL SECURITY;
ALTER TABLE sales.price_list FORCE ROW LEVEL SECURITY;
CREATE POLICY sal_pl_company_iso ON sales.price_list USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE sales.sales_quote ENABLE ROW LEVEL SECURITY;
ALTER TABLE sales.sales_quote FORCE ROW LEVEL SECURITY;
CREATE POLICY sal_qt_company_iso ON sales.sales_quote USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE sales.sales_order ENABLE ROW LEVEL SECURITY;
ALTER TABLE sales.sales_order FORCE ROW LEVEL SECURITY;
CREATE POLICY sal_so_company_iso ON sales.sales_order USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE sales.credit_check ENABLE ROW LEVEL SECURITY;
ALTER TABLE sales.credit_check FORCE ROW LEVEL SECURITY;
CREATE POLICY sal_cc_company_iso ON sales.credit_check USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE sales.sales_delivery ENABLE ROW LEVEL SECURITY;
ALTER TABLE sales.sales_delivery FORCE ROW LEVEL SECURITY;
CREATE POLICY sal_del_company_iso ON sales.sales_delivery USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE sales.invoice_request ENABLE ROW LEVEL SECURITY;
ALTER TABLE sales.invoice_request FORCE ROW LEVEL SECURITY;
CREATE POLICY sal_ireq_company_iso ON sales.invoice_request USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE sales.sales_return ENABLE ROW LEVEL SECURITY;
ALTER TABLE sales.sales_return FORCE ROW LEVEL SECURITY;
CREATE POLICY sal_ret_company_iso ON sales.sales_return USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

GRANT SELECT, INSERT, UPDATE ON sales.price_list, sales.sales_quote, sales.sales_order, sales.credit_check,
  sales.sales_delivery, sales.invoice_request, sales.sales_return TO erp_app;
GRANT SELECT ON sales.price_list, sales.sales_quote, sales.sales_order, sales.credit_check,
  sales.sales_delivery, sales.invoice_request, sales.sales_return TO erp_report;

