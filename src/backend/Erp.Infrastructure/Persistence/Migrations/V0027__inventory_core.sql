-- capability: INV-01, INV-02, INV-03, INV-04, INV-05, INV-06, INV-13
-- adr: ADR-003, ADR-004, ADR-007, ADR-013
-- V0027: tồn kho, biến động kho phân vùng tháng theo posting_date (bất biến, chống trùng nguồn xuyên partition),
-- giữ hàng, chuyển kho in-transit (Q7), điều chỉnh tồn (SOD-04/07), kiểm kê freeze/cutoff, lớp giá vốn ALG-03/04,
-- và phiếu xuất kho kiêm VCNB điện tử (INV-13).

CREATE SCHEMA IF NOT EXISTS inventory AUTHORIZATION erp_owner;
GRANT USAGE ON SCHEMA inventory TO erp_app, erp_report;

CREATE TABLE inventory.stock_balance (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  warehouse_id uuid NOT NULL,
  item_id uuid NOT NULL,
  on_hand_qty numeric(28,8) NOT NULL DEFAULT 0,
  reserved_qty numeric(28,8) NOT NULL DEFAULT 0,
  in_transit_qty numeric(28,8) NOT NULL DEFAULT 0,
  total_value numeric(28,8) NOT NULL DEFAULT 0,
  moving_avg_cost numeric(28,8) NOT NULL DEFAULT 0,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  updated_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT inv_bal_pk PRIMARY KEY (tenant_id, company_id, warehouse_id, item_id),
  CONSTRAINT inv_bal_wh_fk FOREIGN KEY (tenant_id, company_id, warehouse_id) REFERENCES platform.warehouse (tenant_id, company_id, id),
  CONSTRAINT inv_bal_item_fk FOREIGN KEY (tenant_id, item_id) REFERENCES master.item (tenant_id, id),
  CONSTRAINT inv_bal_qty_ck CHECK (reserved_qty >= 0 AND in_transit_qty >= 0 AND reserved_qty <= GREATEST(on_hand_qty, 0))
);

CREATE TABLE inventory.stock_movement (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  posting_date date NOT NULL,
  id uuid NOT NULL,
  seq bigint NOT NULL,
  warehouse_id uuid NOT NULL,
  item_id uuid NOT NULL,
  movement_type text NOT NULL,
  direction text NOT NULL,
  quantity numeric(28,8) NOT NULL,
  unit_cost numeric(28,8) NOT NULL,
  total_cost numeric(28,8) NOT NULL,
  currency_code text NOT NULL REFERENCES platform.currency (code),
  source_type text NOT NULL,
  source_id uuid NOT NULL,
  source_line_no bigint NOT NULL DEFAULT 1,
  lot_serial_ref text,
  reversal_of_id uuid,
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  CONSTRAINT inv_mov_pk PRIMARY KEY (tenant_id, company_id, posting_date, id),
  CONSTRAINT inv_mov_wh_fk FOREIGN KEY (tenant_id, company_id, warehouse_id) REFERENCES platform.warehouse (tenant_id, company_id, id),
  CONSTRAINT inv_mov_item_fk FOREIGN KEY (tenant_id, item_id) REFERENCES master.item (tenant_id, id),
  CONSTRAINT inv_mov_type_ck CHECK (movement_type IN ('receipt', 'issue', 'transfer_out', 'transfer_in', 'adjustment', 'count_variance', 'return_in', 'return_out', 'reversal', 'recost')),
  CONSTRAINT inv_mov_dir_ck CHECK (direction IN ('in', 'out')),
  CONSTRAINT inv_mov_qty_ck CHECK (quantity > 0 AND unit_cost >= 0 AND total_cost >= 0)
) PARTITION BY RANGE (posting_date);
CREATE INDEX inv_mov_item_ix ON inventory.stock_movement (tenant_id, company_id, warehouse_id, item_id, posting_date, seq);
SELECT platform.ensure_monthly_date_partitions('inventory.stock_movement', DATE '2025-01-01', 48);

CREATE TABLE inventory.movement_source_registry (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  source_type text NOT NULL,
  source_id uuid NOT NULL,
  source_line_no bigint NOT NULL,
  movement_purpose text NOT NULL,
  movement_id uuid NOT NULL,
  posting_date date NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  CONSTRAINT inv_mov_src_pk PRIMARY KEY (tenant_id, company_id, source_type, source_id, source_line_no, movement_purpose),
  CONSTRAINT inv_mov_src_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id)
);

CREATE TABLE inventory.stock_reservation (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  source_type text NOT NULL,
  source_id uuid NOT NULL,
  source_line_no bigint NOT NULL DEFAULT 1,
  warehouse_id uuid NOT NULL,
  item_id uuid NOT NULL,
  reserved_qty numeric(28,8) NOT NULL,
  fulfilled_qty numeric(28,8) NOT NULL DEFAULT 0,
  status text NOT NULL DEFAULT 'active',
  expires_at timestamptz,
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT inv_res_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT inv_res_wh_fk FOREIGN KEY (tenant_id, company_id, warehouse_id) REFERENCES platform.warehouse (tenant_id, company_id, id),
  CONSTRAINT inv_res_item_fk FOREIGN KEY (tenant_id, item_id) REFERENCES master.item (tenant_id, id),
  CONSTRAINT inv_res_src_uq UNIQUE (tenant_id, company_id, source_type, source_id, source_line_no),
  CONSTRAINT inv_res_qty_ck CHECK (reserved_qty > 0 AND fulfilled_qty >= 0 AND fulfilled_qty <= reserved_qty),
  CONSTRAINT inv_res_status_ck CHECK (status IN ('active', 'fulfilled', 'released', 'expired'))
);

CREATE TABLE inventory.cost_layer (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  warehouse_id uuid NOT NULL,
  item_id uuid NOT NULL,
  posting_date date NOT NULL,
  seq bigint NOT NULL,
  lot_serial_ref text,
  unit_cost numeric(28,8) NOT NULL,
  original_qty numeric(28,8) NOT NULL,
  remaining_qty numeric(28,8) NOT NULL,
  remaining_value numeric(28,8) NOT NULL,
  source_movement_id uuid NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT inv_layer_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT inv_layer_wh_fk FOREIGN KEY (tenant_id, company_id, warehouse_id) REFERENCES platform.warehouse (tenant_id, company_id, id),
  CONSTRAINT inv_layer_item_fk FOREIGN KEY (tenant_id, item_id) REFERENCES master.item (tenant_id, id),
  CONSTRAINT inv_layer_qty_ck CHECK (original_qty > 0 AND remaining_qty >= 0 AND remaining_qty <= original_qty AND unit_cost >= 0 AND remaining_value >= 0)
);
CREATE INDEX inv_layer_fifo_ix ON inventory.cost_layer (tenant_id, company_id, warehouse_id, item_id, posting_date, seq) WHERE remaining_qty > 0;

CREATE TABLE inventory.cost_book_policy (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  code text NOT NULL,
  item_group text NOT NULL,
  costing_method text NOT NULL DEFAULT 'moving_average',
  allow_negative_stock boolean NOT NULL DEFAULT false,
  effective_from date NOT NULL,
  status text NOT NULL DEFAULT 'draft',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT inv_cpol_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT inv_cpol_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT inv_cpol_code_uq UNIQUE (tenant_id, company_id, code),
  CONSTRAINT inv_cpol_method_ck CHECK (costing_method IN ('moving_average', 'fifo', 'period_weighted_average', 'specific_identification')),
  CONSTRAINT inv_cpol_status_ck CHECK (status IN ('draft', 'active', 'retired')),
  CONSTRAINT inv_cpol_sod_ck CHECK (approved_by IS NULL OR approved_by <> created_by)
);

CREATE TABLE inventory.cost_run (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  period_key text NOT NULL,
  costing_method text NOT NULL,
  run_kind text NOT NULL DEFAULT 'periodic',
  adjustment_delta numeric(28,8) NOT NULL DEFAULT 0,
  status text NOT NULL DEFAULT 'completed',
  journal_id uuid,
  run_by uuid NOT NULL REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT inv_crun_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT inv_crun_company_fk FOREIGN KEY (tenant_id, company_id) REFERENCES platform.company (tenant_id, id),
  CONSTRAINT inv_crun_uq UNIQUE (tenant_id, company_id, period_key, run_kind),
  CONSTRAINT inv_crun_kind_ck CHECK (run_kind IN ('periodic', 'recost_forward', 'close')),
  CONSTRAINT inv_crun_status_ck CHECK (status IN ('completed', 'closed'))
);

CREATE TABLE inventory.stock_transfer (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  transfer_no text NOT NULL,
  from_warehouse_id uuid NOT NULL,
  to_warehouse_id uuid NOT NULL,
  item_id uuid NOT NULL,
  quantity numeric(28,8) NOT NULL,
  unit_cost numeric(28,8) NOT NULL DEFAULT 0,
  transfer_date date NOT NULL,
  status text NOT NULL DEFAULT 'draft',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  shipped_by uuid REFERENCES identity.user_account (id),
  received_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT inv_trf_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT inv_trf_from_fk FOREIGN KEY (tenant_id, company_id, from_warehouse_id) REFERENCES platform.warehouse (tenant_id, company_id, id),
  CONSTRAINT inv_trf_to_fk FOREIGN KEY (tenant_id, company_id, to_warehouse_id) REFERENCES platform.warehouse (tenant_id, company_id, id),
  CONSTRAINT inv_trf_item_fk FOREIGN KEY (tenant_id, item_id) REFERENCES master.item (tenant_id, id),
  CONSTRAINT inv_trf_no_uq UNIQUE (tenant_id, company_id, transfer_no),
  CONSTRAINT inv_trf_wh_diff_ck CHECK (from_warehouse_id <> to_warehouse_id),
  CONSTRAINT inv_trf_qty_ck CHECK (quantity > 0 AND unit_cost >= 0),
  CONSTRAINT inv_trf_status_ck CHECK (status IN ('draft', 'submitted', 'in_transit', 'received', 'cancelled')),
  CONSTRAINT inv_trf_sod_ck CHECK (received_by IS NULL OR shipped_by IS NULL OR received_by <> shipped_by)
);

CREATE TABLE inventory.stock_adjustment (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  warehouse_id uuid NOT NULL,
  item_id uuid NOT NULL,
  adjustment_date date NOT NULL,
  quantity_delta numeric(28,8) NOT NULL,
  unit_cost numeric(28,8) NOT NULL,
  value_delta numeric(28,8) NOT NULL,
  reason_code text NOT NULL,
  reason text NOT NULL,
  status text NOT NULL DEFAULT 'draft',
  journal_id uuid,
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  posted_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT inv_adj_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT inv_adj_wh_fk FOREIGN KEY (tenant_id, company_id, warehouse_id) REFERENCES platform.warehouse (tenant_id, company_id, id),
  CONSTRAINT inv_adj_item_fk FOREIGN KEY (tenant_id, item_id) REFERENCES master.item (tenant_id, id),
  CONSTRAINT inv_adj_qty_ck CHECK (quantity_delta <> 0 AND unit_cost >= 0),
  CONSTRAINT inv_adj_status_ck CHECK (status IN ('draft', 'submitted', 'approved', 'posted', 'reversed')),
  CONSTRAINT inv_adj_sod_app_ck CHECK (approved_by IS NULL OR approved_by <> created_by),
  CONSTRAINT inv_adj_sod_post_ck CHECK (posted_by IS NULL OR approved_by IS NULL OR posted_by <> approved_by)
);

CREATE TABLE inventory.physical_count (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  warehouse_id uuid NOT NULL,
  item_id uuid NOT NULL,
  count_date date NOT NULL,
  freeze_at timestamptz,
  system_qty numeric(28,8) NOT NULL DEFAULT 0,
  counted_qty numeric(28,8),
  variance_qty numeric(28,8),
  unit_cost numeric(28,8) NOT NULL DEFAULT 0,
  status text NOT NULL DEFAULT 'draft',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  counted_by uuid REFERENCES identity.user_account (id),
  approved_by uuid REFERENCES identity.user_account (id),
  posted_by uuid REFERENCES identity.user_account (id),
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT inv_cnt_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT inv_cnt_wh_fk FOREIGN KEY (tenant_id, company_id, warehouse_id) REFERENCES platform.warehouse (tenant_id, company_id, id),
  CONSTRAINT inv_cnt_item_fk FOREIGN KEY (tenant_id, item_id) REFERENCES master.item (tenant_id, id),
  CONSTRAINT inv_cnt_status_ck CHECK (status IN ('draft', 'frozen', 'recorded', 'approved', 'posted')),
  CONSTRAINT inv_cnt_sod_app_ck CHECK (approved_by IS NULL OR counted_by IS NULL OR approved_by <> counted_by),
  CONSTRAINT inv_cnt_sod_post_ck CHECK (posted_by IS NULL OR approved_by IS NULL OR posted_by <> approved_by)
);

CREATE TABLE inventory.transfer_document (
  tenant_id uuid NOT NULL,
  company_id uuid NOT NULL,
  id uuid NOT NULL,
  transfer_id uuid NOT NULL,
  series_code text NOT NULL,
  document_no text,
  request_ref text NOT NULL,
  transport_info text NOT NULL,
  status text NOT NULL DEFAULT 'draft',
  created_by uuid NOT NULL REFERENCES identity.user_account (id),
  issued_by uuid REFERENCES identity.user_account (id),
  issued_at timestamptz,
  created_at timestamptz NOT NULL DEFAULT now(),
  row_version bigint NOT NULL DEFAULT 1,
  CONSTRAINT inv_tdoc_pk PRIMARY KEY (tenant_id, company_id, id),
  CONSTRAINT inv_tdoc_trf_fk FOREIGN KEY (tenant_id, company_id, transfer_id) REFERENCES inventory.stock_transfer (tenant_id, company_id, id),
  CONSTRAINT inv_tdoc_req_uq UNIQUE (tenant_id, company_id, request_ref),
  CONSTRAINT inv_tdoc_status_ck CHECK (status IN ('draft', 'issued', 'cancelled'))
);
CREATE UNIQUE INDEX inv_tdoc_no_uq ON inventory.transfer_document (tenant_id, company_id, series_code, document_no) WHERE document_no IS NOT NULL;

ALTER TABLE inventory.stock_balance ENABLE ROW LEVEL SECURITY;
ALTER TABLE inventory.stock_balance FORCE ROW LEVEL SECURITY;
CREATE POLICY inv_bal_company_iso ON inventory.stock_balance USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE inventory.stock_movement ENABLE ROW LEVEL SECURITY;
ALTER TABLE inventory.stock_movement FORCE ROW LEVEL SECURITY;
CREATE POLICY inv_mov_company_iso ON inventory.stock_movement USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE inventory.movement_source_registry ENABLE ROW LEVEL SECURITY;
ALTER TABLE inventory.movement_source_registry FORCE ROW LEVEL SECURITY;
CREATE POLICY inv_mov_src_company_iso ON inventory.movement_source_registry USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE inventory.stock_reservation ENABLE ROW LEVEL SECURITY;
ALTER TABLE inventory.stock_reservation FORCE ROW LEVEL SECURITY;
CREATE POLICY inv_res_company_iso ON inventory.stock_reservation USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE inventory.cost_layer ENABLE ROW LEVEL SECURITY;
ALTER TABLE inventory.cost_layer FORCE ROW LEVEL SECURITY;
CREATE POLICY inv_layer_company_iso ON inventory.cost_layer USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE inventory.cost_book_policy ENABLE ROW LEVEL SECURITY;
ALTER TABLE inventory.cost_book_policy FORCE ROW LEVEL SECURITY;
CREATE POLICY inv_cpol_company_iso ON inventory.cost_book_policy USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE inventory.cost_run ENABLE ROW LEVEL SECURITY;
ALTER TABLE inventory.cost_run FORCE ROW LEVEL SECURITY;
CREATE POLICY inv_crun_company_iso ON inventory.cost_run USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE inventory.stock_transfer ENABLE ROW LEVEL SECURITY;
ALTER TABLE inventory.stock_transfer FORCE ROW LEVEL SECURITY;
CREATE POLICY inv_trf_company_iso ON inventory.stock_transfer USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE inventory.stock_adjustment ENABLE ROW LEVEL SECURITY;
ALTER TABLE inventory.stock_adjustment FORCE ROW LEVEL SECURITY;
CREATE POLICY inv_adj_company_iso ON inventory.stock_adjustment USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE inventory.physical_count ENABLE ROW LEVEL SECURITY;
ALTER TABLE inventory.physical_count FORCE ROW LEVEL SECURITY;
CREATE POLICY inv_cnt_company_iso ON inventory.physical_count USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

ALTER TABLE inventory.transfer_document ENABLE ROW LEVEL SECURITY;
ALTER TABLE inventory.transfer_document FORCE ROW LEVEL SECURITY;
CREATE POLICY inv_tdoc_company_iso ON inventory.transfer_document USING (platform.company_visible(tenant_id, company_id)) WITH CHECK (platform.company_visible(tenant_id, company_id));

GRANT SELECT, INSERT ON inventory.stock_movement, inventory.movement_source_registry TO erp_app;
GRANT SELECT, INSERT, UPDATE ON inventory.stock_balance, inventory.stock_reservation, inventory.cost_layer,
  inventory.cost_book_policy, inventory.cost_run, inventory.stock_transfer, inventory.stock_adjustment,
  inventory.physical_count, inventory.transfer_document TO erp_app;
GRANT SELECT ON inventory.stock_balance, inventory.stock_movement, inventory.movement_source_registry,
  inventory.stock_reservation, inventory.cost_layer, inventory.cost_book_policy, inventory.cost_run,
  inventory.stock_transfer, inventory.stock_adjustment, inventory.physical_count, inventory.transfer_document TO erp_report;
