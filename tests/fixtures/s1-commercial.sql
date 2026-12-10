-- S1 synthetic commercial fixture: SAL-01..04, PUR-01/03/04,
-- AR-01/02, AP-01/03/05/06. No posted document or external side effect.
-- Prerequisite: temporary seed_company and pg_temp.seed_uuid(text) from the
-- isolated WP-10 runner. All references stay within the current tenant/company.
-- Values and the illustrative 10% tax are test inputs, not statutory advice.
DO $seed$
DECLARE
  c record;
  n integer;
  doc_state text;
BEGIN
  FOR c IN SELECT * FROM seed_company ORDER BY company_no LOOP
    -- Approved order/PO :3 must exist before dependent credit checks/receipts.
    FOR n IN SELECT unnest(ARRAY[3, 1, 2, 4, 5]) LOOP
      doc_state := (ARRAY['draft', 'submitted', 'approved', 'cancelled', 'draft'])[n];

      INSERT INTO sales.price_list
        (tenant_id, company_id, id, code, name, item_id, unit_price,
         max_discount_pct, currency_code, effective_from, effective_to,
         status, created_by, approved_by, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':price_list:' || n),
         format('PL-%s-%s', c.company_no, n), format('Synthetic price %s', n), c.item_id,
         (100000 + n * 12500)::numeric, 0.05, 'VND', DATE '2026-01-01' + (n - 1) * 60,
         CASE WHEN n = 3 THEN DATE '2026-10-31' ELSE NULL END,
         (ARRAY['draft', 'active', 'retired', 'draft', 'active'])[n],
         c.maker_id, CASE WHEN n IN (2, 3, 5) THEN c.checker_id END,
         TIMESTAMPTZ '2026-01-02 02:00:00+00' + n * INTERVAL '60 days');

      INSERT INTO sales.sales_quote
        (tenant_id, company_id, id, quote_no, customer_party_id, item_id,
         quantity, unit_price, discount_pct, tax_rate, total_amount,
         currency_code, valid_until, status, created_by, approved_by, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':sales_quote:' || n),
         format('SQ-%s-%s', c.company_no, n), c.customer_id, c.item_id,
         (n + 2)::numeric, (100000 + n * 12500)::numeric, 0, 0.10,
         ((n + 2) * (100000 + n * 12500) * 1.10)::numeric,
         'VND', CASE WHEN n = 5 THEN DATE '2026-10-01'
                     ELSE DATE '2026-12-09' + n * 7 END,
         (ARRAY['draft', 'submitted', 'approved', 'cancelled', 'expired'])[n],
         c.maker_id, CASE WHEN n = 3 THEN c.checker_id END,
         TIMESTAMPTZ '2026-05-01 03:00:00+00' + n * INTERVAL '25 days');

      INSERT INTO sales.sales_order
        (tenant_id, company_id, id, order_no, customer_party_id, item_id,
         quantity, unit_price, discount_pct, tax_rate, total_amount,
         currency_code, order_date, status, created_by, approved_by, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':sales_order:' || n),
         format('SO-%s-%s', c.company_no, n), c.customer_id, c.item_id,
         (CASE WHEN n = 5 THEN 100 ELSE n + 3 END)::numeric, (120000 + n * 10000)::numeric, 0, 0.10,
         ((CASE WHEN n = 5 THEN 100 ELSE n + 3 END) * (120000 + n * 10000) * 1.10)::numeric,
         'VND', DATE '2026-12-09' - n * 21,
         doc_state, c.maker_id, CASE WHEN n = 3 THEN c.checker_id END,
         TIMESTAMPTZ '2026-05-03 03:00:00+00' + n * INTERVAL '25 days');

      -- Several checks against an approved order; no credit override is granted.
      INSERT INTO sales.credit_check
        (tenant_id, company_id, id, sales_order_id, customer_party_id,
         credit_limit, current_exposure, order_amount, has_overdue,
         status, checked_by, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':credit_check:' || n),
         pg_temp.seed_uuid(c.company_id::text || ':sales_order:3'), c.customer_id,
         5000000, (n * 350000)::numeric, 990000,
         n IN (4, 5), CASE WHEN n IN (4, 5) THEN 'held' ELSE 'passed' END,
         c.checker_id, TIMESTAMPTZ '2026-08-01 04:00:00+00' + n * INTERVAL '7 days');

      INSERT INTO purchasing.purchase_requisition
        (tenant_id, company_id, id, requisition_no, cost_center_code,
         item_id, quantity, estimated_amount, currency_code, reason,
         status, created_by, approved_by, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':purchase_requisition:' || n),
         format('PR-%s-%s', c.company_no, n), format('CC-%s', c.company_no),
         c.item_id, (n + 4)::numeric, ((n + 4) * (60000 + n * 5000))::numeric,
         'VND', format('Synthetic replenishment cycle %s', n), doc_state,
         c.maker_id, CASE WHEN n = 3 THEN c.checker_id END,
         TIMESTAMPTZ '2026-02-01 02:00:00+00' + n * INTERVAL '35 days');

      INSERT INTO purchasing.purchase_order
        (tenant_id, company_id, id, po_no, supplier_party_id, item_id,
         quantity, unit_price, total_amount, tolerance_pct, currency_code,
         order_date, status, created_by, approved_by, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':purchase_order:' || n),
         format('PO-%s-%s', c.company_no, n), c.supplier_id, c.item_id,
         (n + 5)::numeric, (60000 + n * 5000)::numeric,
         ((n + 5) * (60000 + n * 5000) + (n + 1) * 5000)::numeric, 0.05, 'VND',
         DATE '2026-12-09' - n * 25, 'submitted', c.maker_id,
         NULL,
         TIMESTAMPTZ '2026-02-02 02:00:00+00' + n * INTERVAL '35 days');

      -- Synthetic new POs have explicit repeated-item line IDs, prices and dates.
      -- No backfill of legacy/posted records and no stock/GL projections are invented.
      INSERT INTO purchasing.purchase_order_line
        (tenant_id, company_id, po_id, id, line_no, item_id, item_code, item_name,
         base_uom_id, base_uom_code, quantity_scale, quantity, received_qty, unit_price, total_amount, delivery_date, minor_unit)
      SELECT c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':purchase_order:' || n),
         pg_temp.seed_uuid(c.company_id::text || ':purchase_order:' || n || ':line:' || l.line_no),
         l.line_no, i.id, i.sku, i.name, u.id, u.code, u.decimal_precision,
         CASE WHEN l.line_no = 1 THEN n + 5 ELSE n + 1 END, 0,
         CASE WHEN l.line_no = 1 THEN 60000 + n * 5000 ELSE 5000 END,
         CASE WHEN l.line_no = 1 THEN (n + 5) * (60000 + n * 5000) ELSE (n + 1) * 5000 END,
         DATE '2026-12-09' - n * 25 + l.line_no, 0
      FROM (VALUES (1), (2)) AS l(line_no)
      JOIN master.item i ON i.tenant_id = c.tenant_id AND i.id = c.item_id
      JOIN master.uom u ON u.tenant_id = i.tenant_id AND u.id = i.base_uom_id;
      UPDATE purchasing.purchase_order
         SET status = doc_state, approved_by = CASE WHEN n = 3 THEN c.checker_id END
         WHERE tenant_id = c.tenant_id AND company_id = c.company_id
           AND id = pg_temp.seed_uuid(c.company_id::text || ':purchase_order:' || n);

      -- Draft receipts are linked to the approved PO; posting would require
      -- inventory, cost, audit and journal side effects from the application.
      INSERT INTO purchasing.goods_receipt
        (tenant_id, company_id, id, receipt_no, po_id, warehouse_id,
         item_id, quantity, unit_cost, receipt_date, status, created_by, created_at,
         uom_id, base_uom_id, received_quantity, conversion_factor, quantity_scale, base_quantity_scale, uom_policy_version, po_line_id)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':goods_receipt:' || n),
         format('GR-%s-%s', c.company_no, n),
         pg_temp.seed_uuid(c.company_id::text || ':purchase_order:3'),
         c.warehouse_id, c.item_id, n::numeric, 75000,
         DATE '2026-10-01' + n * 7, 'draft', c.checker_id,
         TIMESTAMPTZ '2026-10-01 04:00:00+00' + n * INTERVAL '7 days',
         pg_temp.seed_uuid(c.tenant_id::text || ':uom:unit'), pg_temp.seed_uuid(c.tenant_id::text || ':uom:unit'),
         n::numeric, 1, 0, 0, 'synthetic-draft-v1',
         pg_temp.seed_uuid(c.company_id::text || ':purchase_order:3:line:1'));

      INSERT INTO receivables.customer_invoice
        (tenant_id, company_id, id, ledger_id, party_id, invoice_number,
         invoice_date, due_date, currency_code, subtotal_amount, tax_amount,
         total_amount, open_amount, state, created_by, approved_by, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':customer_invoice:' || n),
         c.ledger_id, c.customer_id, NULL, DATE '2026-12-09' - n * 25,
         DATE '2026-12-09' - n * 25 + 30, 'VND', (n * 200000)::numeric,
         (n * 20000)::numeric, (n * 220000)::numeric, (n * 220000)::numeric,
         doc_state, c.maker_id, CASE WHEN n = 3 THEN c.checker_id END,
         TIMESTAMPTZ '2026-04-02 02:00:00+00' + n * INTERVAL '30 days');

      INSERT INTO receivables.customer_receipt
        (tenant_id, company_id, id, ledger_id, party_id, receipt_number,
         receipt_date, currency_code, amount, unapplied_amount, state,
         created_by, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':customer_receipt:' || n),
         c.ledger_id, c.customer_id, NULL, DATE '2026-12-09' - n * 12,
         'VND', (n * 50000)::numeric, (n * 50000)::numeric, 'draft',
         c.maker_id, TIMESTAMPTZ '2026-07-02 02:00:00+00' + n * INTERVAL '18 days');

      INSERT INTO payables.supplier_invoice
        (tenant_id, company_id, id, ledger_id, party_id, supplier_invoice_no,
         invoice_date, due_date, currency_code, subtotal_amount, tax_amount,
         total_amount, open_amount, match_status, is_held, hold_reason,
         state, created_by, approved_by, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':supplier_invoice:' || n),
         c.ledger_id, c.supplier_id, format('SYN-%s-%s', c.company_no, n),
         DATE '2026-12-09' - n * 24, DATE '2026-12-09' - n * 24 + 30,
         'VND', (n * 180000)::numeric, (n * 18000)::numeric,
         (n * 198000)::numeric, (n * 198000)::numeric,
         CASE WHEN n = 2 THEN 'exception_hold' ELSE 'matched' END,
         n = 2, CASE WHEN n = 2 THEN 'Synthetic quantity variance' END,
         CASE WHEN n = 2 THEN 'submitted' ELSE doc_state END,
         c.maker_id, CASE WHEN n = 3 THEN c.checker_id END,
         TIMESTAMPTZ '2026-03-02 02:00:00+00' + n * INTERVAL '32 days');

      INSERT INTO payables.supplier_prepayment
        (tenant_id, company_id, id, ledger_id, party_id, prepayment_date,
         currency_code, amount, remaining_amount, state,
         created_by, approved_by, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':supplier_prepayment:' || n),
         c.ledger_id, c.supplier_id, DATE '2026-12-09' - n * 19,
         'VND', (n * 75000)::numeric, (n * 75000)::numeric,
         CASE WHEN n IN (3, 5) THEN 'approved' ELSE 'draft' END,
         c.maker_id, CASE WHEN n IN (3, 5) THEN c.checker_id END,
         TIMESTAMPTZ '2026-05-02 02:00:00+00' + n * INTERVAL '27 days');

      INSERT INTO payables.employee_advance
        (tenant_id, company_id, id, ledger_id, employee_user_id,
         advance_date, due_date, currency_code, amount, purpose,
         state, created_by, approved_by, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':employee_advance:' || n),
         c.ledger_id, c.maker_id, DATE '2026-12-09' - n * 17,
         DATE '2026-12-09' - n * 17 + 30, 'VND', (n * 40000)::numeric,
         format('Synthetic field expense %s', n),
         (ARRAY['draft', 'submitted', 'approved', 'draft', 'draft'])[n],
         c.maker_id, CASE WHEN n = 3 THEN c.checker_id END,
         TIMESTAMPTZ '2026-05-04 02:00:00+00' + n * INTERVAL '25 days');

      INSERT INTO payables.expense_claim
        (tenant_id, company_id, id, advance_id, employee_user_id, claim_ref,
         claim_date, amount, tax_amount, currency_code, state,
         created_by, approved_by, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':expense_claim:' || n),
         CASE WHEN n = 3 THEN pg_temp.seed_uuid(c.company_id::text || ':employee_advance:3') END,
         c.maker_id, format('EC-%s-%s', c.company_no, n),
         DATE '2026-12-09' - n * 12, (n * 30000)::numeric,
         (n * 3000)::numeric, 'VND',
         (ARRAY['draft', 'submitted', 'approved', 'rejected', 'draft'])[n],
         c.maker_id, CASE WHEN n = 3 THEN c.checker_id END,
         TIMESTAMPTZ '2026-06-04 02:00:00+00' + n * INTERVAL '18 days');
    END LOOP;
  END LOOP;
END
$seed$;

-- Real line identities for the V0031 schema, including one 100-line order/company.
-- Historical synthetic prices intentionally have no fabricated price-list approval.
INSERT INTO sales.sales_order_line
  (tenant_id,company_id,sales_order_id,id,line_no,item_id,uom_id,base_uom_id,conversion_factor,
   quantity,base_quantity,unit_price,discount_pct,max_discount_pct,tax_rate,net_amount,tax_amount,
   total_amount,delivery_date,minor_unit,quantity_scale,base_quantity_scale)
SELECT o.tenant_id,o.company_id,o.id,
       CASE WHEN l.line_no = 1 THEN o.id ELSE pg_temp.seed_uuid(o.id::text || ':line:' || l.line_no) END,
       l.line_no,o.item_id,i.base_uom_id,i.base_uom_id,1,
       q.quantity,q.quantity,o.unit_price,0,0,o.tax_rate,q.quantity * o.unit_price,
       q.quantity * o.unit_price * o.tax_rate,q.quantity * o.unit_price * (1 + o.tax_rate),
       GREATEST(o.order_date,DATE '2026-12-09') + 7,0,0,0
FROM seed_company c
JOIN sales.sales_order o ON o.tenant_id = c.tenant_id AND o.company_id = c.company_id
JOIN master.item i ON i.tenant_id = o.tenant_id AND i.id = o.item_id
CROSS JOIN LATERAL generate_series(1,CASE WHEN o.id = pg_temp.seed_uuid(c.company_id::text || ':sales_order:5') THEN 100 ELSE 2 END) l(line_no)
CROSS JOIN LATERAL (SELECT CASE WHEN o.quantity = 100 THEN 1 WHEN l.line_no = 1 THEN 1 ELSE o.quantity - 1 END::numeric AS quantity) q;
