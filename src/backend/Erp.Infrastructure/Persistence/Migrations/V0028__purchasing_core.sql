-- capability: PUR-01, PUR-03, PUR-04, PUR-05, PUR-06
-- adr: ADR-003, ADR-004, ADR-013
-- V0028: mua hàng P2P (đề nghị mua PUR-01, đơn mua & change order tái duyệt PUR-03,
-- phiếu nhận hàng tolerance & SOD-09 PUR-04, đối chiếu 2/3 chiều + hold không sinh bút toán PUR-05, trả hàng mua PUR-06).

CREATE SCHEMA IF NOT EXISTS purchasing AUTHORIZATION erp_owner;
GRANT USAGE ON SCHEMA purchasing TO erp_app, erp_report;

CREATE TABLE purchasing.purchase_requisition (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  requisition_no text NOT NULL,
  cost_center_code text NOT NULL,
  item_id uuid NOT NULL,
  quantity numeric(28,8) NOT NULL,
  estimated_amount numeric(28,8) NOT NULL,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  reason text NOT NULL,
  status text NOT NULL DEFAULT 'draft',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT pur_req_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT pur_req_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT pur_req_item_fk FOREIGN KEY (tenant_id, item_id) REFERENCES master.item (tenant_id, id),
  CONSTRAINT pur_req_no_uq UNIQUE (tenant_id, company_id, requisition_no),
  CONSTRAINT pur_req_qty_ck CHECK (quantity > 0 AND estimated_amount >= 0),
  CONSTRAINT pur_req_status_ck CHECK (status IN ('draft', 'submitted', 'approved', 'cancelled')),
  CONSTRAINT pur_req_sod_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);

CREATE TABLE purchasing.purchase_order (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  po_no text NOT NULL,
  supplier_party_id uuid NOT NULL,
  item_id uuid NOT NULL,
  quantity numeric(28,8) NOT NULL,
  received_qty numeric(28,8) NOT NULL DEFAULT 0,
  unit_price numeric(28,8) NOT NULL,
  total_amount numeric(28,8) NOT NULL,
  tolerance_pct numeric(10,6) NOT NULL DEFAULT 0,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  order_date date NOT NULL,
  revision_no bigint NOT NULL DEFAULT 1,
  status text NOT NULL DEFAULT 'draft',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT pur_po_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT pur_po_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT pur_po_party_fk FOREIGN KEY (tenant_id, supplier_party_id) REFERENCES master.party (tenant_id, id),
  CONSTRAINT pur_po_item_fk FOREIGN KEY (tenant_id, item_id) REFERENCES master.item (tenant_id, id),
  CONSTRAINT pur_po_no_uq UNIQUE (tenant_id, company_id, po_no),
  CONSTRAINT pur_po_qty_ck CHECK (quantity > 0 AND received_qty >= 0 AND unit_price >= 0 AND total_amount >= 0 AND tolerance_pct >= 0 AND tolerance_pct <= 0.5),
  CONSTRAINT pur_po_status_ck CHECK (status IN ('draft', 'submitted', 'approved', 'partially_received', 'received', 'cancelled')),
  CONSTRAINT pur_po_sod_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);

CREATE TABLE purchasing.goods_receipt (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  receipt_no text NOT NULL,
  po_id uuid NOT NULL,
  warehouse_id uuid NOT NULL,
  item_id uuid NOT NULL,
  quantity numeric(28,8) NOT NULL,
  returned_qty numeric(28,8) NOT NULL DEFAULT 0,
  unit_cost numeric(28,8) NOT NULL,
  receipt_date date NOT NULL,
  status text NOT NULL DEFAULT 'draft',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  posted_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT pur_gr_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT pur_gr_po_fk FOREIGN KEY (tenant_id, company_id, po_id) REFERENCES purchasing.purchase_order (tenant_id, company_id, id),
  CONSTRAINT pur_gr_wh_fk FOREIGN KEY (tenant_id, company_id, warehouse_id) REFERENCES platform.warehouse (tenant_id, company_id, id),
  CONSTRAINT pur_gr_item_fk FOREIGN KEY (tenant_id, item_id) REFERENCES master.item (tenant_id, id),
  CONSTRAINT pur_gr_no_uq UNIQUE (tenant_id, company_id, receipt_no),
  CONSTRAINT pur_gr_qty_ck CHECK (quantity > 0 AND returned_qty >= 0 AND returned_qty <= quantity AND unit_cost >= 0),
  CONSTRAINT pur_gr_status_ck CHECK (status IN ('draft', 'posted', 'reversed'))
);

CREATE TABLE purchasing.invoice_match (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  po_id uuid NOT NULL,
  receipt_id uuid,
  supplier_invoice_id uuid NOT NULL,
  match_mode text NOT NULL DEFAULT 'three_way',
  po_amount numeric(28,8) NOT NULL,
  receipt_qty numeric(28,8) NOT NULL DEFAULT 0,
  invoice_qty numeric(28,8) NOT NULL,
  invoice_amount numeric(28,8) NOT NULL,
  qty_variance numeric(28,8) NOT NULL DEFAULT 0,
  price_variance numeric(28,8) NOT NULL DEFAULT 0,
  status text NOT NULL DEFAULT 'held',
  exception_reason text,
  matched_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT pur_match_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT pur_match_po_fk FOREIGN KEY (tenant_id, company_id, po_id) REFERENCES purchasing.purchase_order (tenant_id, company_id, id),
  CONSTRAINT pur_match_gr_fk FOREIGN KEY (tenant_id, company_id, receipt_id) REFERENCES purchasing.goods_receipt (tenant_id, company_id, id),
  CONSTRAINT pur_match_mode_ck CHECK (match_mode IN ('two_way', 'three_way')),
  CONSTRAINT pur_match_status_ck CHECK (status IN ('matched', 'held', 'exception_approved')),
  CONSTRAINT pur_match_sod_ck CHECK (approved_by IS NULL OR approved_by <> matched_by)
);

CREATE TABLE purchasing.purchase_return (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  return_no text NOT NULL,
  receipt_id uuid NOT NULL,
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
  CONSTRAINT pur_ret_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT pur_ret_gr_fk FOREIGN KEY (tenant_id, company_id, receipt_id) REFERENCES purchasing.goods_receipt (tenant_id, company_id, id),
  CONSTRAINT pur_ret_wh_fk FOREIGN KEY (tenant_id, company_id, warehouse_id) REFERENCES platform.warehouse (tenant_id, company_id, id),
  CONSTRAINT pur_ret_item_fk FOREIGN KEY (tenant_id, item_id) REFERENCES master.item (tenant_id, id),
  CONSTRAINT pur_ret_no_uq UNIQUE (tenant_id, company_id, return_no),
  CONSTRAINT pur_ret_qty_ck CHECK (quantity > 0),
  CONSTRAINT pur_ret_status_ck CHECK (status IN ('draft', 'approved', 'posted')),
  CONSTRAINT pur_ret_sod_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);

ALTER TABLE purchasing.purchase_requisition ENABLE ROW LEVEL SECURITY;
ALTER TABLE purchasing.purchase_requisition FORCE ROW LEVEL SECURITY;
CREATE POLICY pur_req_company_iso ON purchasing.purchase_requisition USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE purchasing.purchase_order ENABLE ROW LEVEL SECURITY;
ALTER TABLE purchasing.purchase_order FORCE ROW LEVEL SECURITY;
CREATE POLICY pur_po_company_iso ON purchasing.purchase_order USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE purchasing.goods_receipt ENABLE ROW LEVEL SECURITY;
ALTER TABLE purchasing.goods_receipt FORCE ROW LEVEL SECURITY;
CREATE POLICY pur_gr_company_iso ON purchasing.goods_receipt USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE purchasing.invoice_match ENABLE ROW LEVEL SECURITY;
ALTER TABLE purchasing.invoice_match FORCE ROW LEVEL SECURITY;
CREATE POLICY pur_match_company_iso ON purchasing.invoice_match USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE purchasing.purchase_return ENABLE ROW LEVEL SECURITY;
ALTER TABLE purchasing.purchase_return FORCE ROW LEVEL SECURITY;
CREATE POLICY pur_ret_company_iso ON purchasing.purchase_return USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

GRANT SELECT, INSERT, UPDATE ON purchasing.purchase_requisition, purchasing.purchase_order, purchasing.goods_receipt,
  purchasing.invoice_match, purchasing.purchase_return TO erp_app;
GRANT SELECT ON purchasing.purchase_requisition, purchasing.purchase_order, purchasing.goods_receipt,
  purchasing.invoice_match, purchasing.purchase_return TO erp_report;
