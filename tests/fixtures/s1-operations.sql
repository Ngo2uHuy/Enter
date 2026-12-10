-- Synthetic S1 operations fixture: CAS-01/02/03/11, AST-01/03/09,
-- INV-04/05/06, WFL-01/04, DOC-02/03, OPS-02. Four rows/table/company.
-- Prerequisite: seed_company and pg_temp.seed_uuid(text) from isolated runner;
-- finance account :1 is cash, :7 is bank. No posting, bank export/send,
-- physical file, certificate, provider call or legal approval is simulated.
DO $seed$
DECLARE
  c record;
  n integer;
BEGIN
  FOR c IN SELECT * FROM seed_company ORDER BY company_no LOOP
    FOR n IN 1..4 LOOP
      INSERT INTO treasury.cash_account
        (tenant_id, company_id, id, code, name, account_kind,
         bank_name, account_number, currency_code, gl_account_id,
         status, created_by, approved_by, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':cash_account:' || n),
         format('SYN-CAS-%s-%s', c.company_no, n),
         format('Synthetic %s account %s', CASE WHEN n = 1 THEN 'cash' ELSE 'bank' END, n),
         CASE WHEN n = 1 THEN 'cash' ELSE 'bank' END,
         CASE WHEN n = 1 THEN NULL ELSE 'Synthetic Test Bank' END,
         CASE WHEN n = 1 THEN NULL ELSE format('TEST-%s-%s', c.company_no, n) END,
         'VND', pg_temp.seed_uuid(c.company_id::text || ':account:' ||
           CASE WHEN n = 1 THEN '1' ELSE '7' END),
         CASE WHEN n <= 2 THEN 'active' ELSE 'pending_approval' END,
         c.maker_id, CASE WHEN n <= 2 THEN c.checker_id END,
         TIMESTAMPTZ '2026-02-01 02:00:00+00' + n * INTERVAL '30 days');

      INSERT INTO assets.depreciation_policy
        (tenant_id, company_id, id, code, name, method,
         useful_life_months, residual_rate, effective_from, status,
         created_by, approved_by, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':depreciation_policy:' || n),
         format('SYN-DP-%s-%s', c.company_no, n),
         format('Synthetic depreciation policy %s', n),
         CASE WHEN n = 4 THEN 'declining_balance' ELSE 'straight_line' END,
         24 + n * 12, 0.05, DATE '2026-01-01' + n * 30,
         (ARRAY['draft', 'active', 'retired', 'draft'])[n],
         c.maker_id, CASE WHEN n IN (2, 3) THEN c.checker_id END,
         TIMESTAMPTZ '2026-01-02 02:00:00+00' + n * INTERVAL '30 days');

    END LOOP;
    FOR n IN 1..4 LOOP
      INSERT INTO treasury.cash_payment
        (tenant_id, company_id, id, ledger_id, cash_account_id,
         direction, payment_date, party_id, currency_code, amount,
         beneficiary_snapshot, purpose, state, created_by, approved_by, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':cash_payment:' || n),
         c.ledger_id, pg_temp.seed_uuid(c.company_id::text || ':cash_account:' ||
           CASE WHEN n % 2 = 0 THEN '2' ELSE '1' END),
         CASE WHEN n = 1 THEN 'receipt' ELSE 'payment' END,
         DATE '2026-12-09' - n * 14,
         CASE WHEN n = 1 THEN c.customer_id ELSE c.supplier_id END,
         'VND', (n * 125000)::numeric,
         CASE WHEN n = 1 THEN 'Synthetic customer' ELSE 'Synthetic supplier' END,
         format('Synthetic pending payment %s', n),
         (ARRAY['draft', 'submitted', 'approved', 'cancelled'])[n],
         c.maker_id, CASE WHEN n = 3 THEN c.checker_id END,
         TIMESTAMPTZ '2026-08-01 03:00:00+00' + n * INTERVAL '14 days');

      INSERT INTO treasury.cash_transfer
        (tenant_id, company_id, id, ledger_id, source_account_id,
         target_account_id, transfer_date, amount, fee_amount,
         currency_code, state, created_by, approved_by, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':cash_transfer:' || n),
         c.ledger_id, pg_temp.seed_uuid(c.company_id::text || ':cash_account:1'),
         pg_temp.seed_uuid(c.company_id::text || ':cash_account:2'),
         DATE '2026-12-09' - n * 11, (n * 75000)::numeric,
         CASE WHEN n = 2 THEN 2500 ELSE 0 END, 'VND',
         (ARRAY['draft', 'approved', 'cancelled', 'draft'])[n],
         c.maker_id, CASE WHEN n = 2 THEN c.checker_id END,
         TIMESTAMPTZ '2026-09-01 03:00:00+00' + n * INTERVAL '11 days');

      INSERT INTO treasury.bank_loan
        (tenant_id, company_id, id, ledger_id, contract_no, lender_name,
         principal_amount, outstanding_principal, annual_interest_rate,
         day_count_basis, currency_code, start_date, maturity_date,
         status, created_by, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':bank_loan:' || n),
         c.ledger_id, format('SYN-LOAN-%s-%s', c.company_no, n),
         'Synthetic Test Bank', (n * 1000000)::numeric, 0,
         (0.06 + n * 0.005)::numeric, 365, 'VND',
         DATE '2026-12-09' - n * 30, DATE '2027-12-09' + n * 30,
         'draft', c.maker_id,
         TIMESTAMPTZ '2026-04-01 03:00:00+00' + n * INTERVAL '35 days');

      -- Draft assets carry no capitalization journal or depreciation movement.
      INSERT INTO assets.fixed_asset
        (tenant_id, company_id, id, ledger_id, asset_code, name,
         asset_group, policy_id, custodian_user_id, location_name,
         capitalization_date, original_cost, residual_value,
         useful_life_months, currency_code, status, created_by, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':fixed_asset:' || n),
         c.ledger_id, format('SYN-FA-%s-%s', c.company_no, n),
         format('Synthetic office asset %s', n), 'office_equipment',
         pg_temp.seed_uuid(c.company_id::text || ':depreciation_policy:2'),
         c.maker_id, format('Synthetic site %s', n),
         DATE '2026-12-09' - n * 20, (n * 300000)::numeric,
         (n * 15000)::numeric, 48, 'VND', 'draft', c.maker_id,
         TIMESTAMPTZ '2026-06-01 03:00:00+00' + n * INTERVAL '28 days');

      INSERT INTO assets.prepaid_tool_item
        (tenant_id, company_id, id, ledger_id, code, name, item_kind,
         custodian_user_id, location_name, start_date, total_amount,
         total_periods, currency_code, status, created_by, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':prepaid_tool_item:' || n),
         c.ledger_id, format('SYN-PT-%s-%s', c.company_no, n),
         format('Synthetic %s %s', CASE WHEN n % 2 = 0 THEN 'prepaid expense' ELSE 'tool' END, n),
         CASE WHEN n % 2 = 0 THEN 'prepaid_expense' ELSE 'ccdc' END,
         c.maker_id, format('Synthetic site %s', n),
         DATE '2026-12-09' - n * 16, (n * 90000)::numeric,
         6 + n * 3, 'VND', 'draft', c.maker_id,
         TIMESTAMPTZ '2026-07-01 03:00:00+00' + n * INTERVAL '16 days');

      INSERT INTO inventory.cost_book_policy
        (tenant_id, company_id, id, code, item_group, costing_method,
         allow_negative_stock, effective_from, status,
         created_by, approved_by, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':cost_book_policy:' || n),
         format('SYN-COST-%s-%s', c.company_no, n),
         format('synthetic_group_%s', n),
         (ARRAY['moving_average', 'fifo', 'period_weighted_average', 'specific_identification'])[n],
         false, DATE '2026-01-01' + n * 60,
         (ARRAY['draft', 'active', 'retired', 'draft'])[n],
         c.maker_id, CASE WHEN n IN (2, 3) THEN c.checker_id END,
         TIMESTAMPTZ '2026-01-01 03:00:00+00' + n * INTERVAL '60 days');

      -- Adjustment is a proposal only. No stock_balance or stock_movement is
      -- changed; no negative on-hand position is fabricated.
      INSERT INTO inventory.stock_adjustment
        (tenant_id, company_id, id, warehouse_id, item_id,
         adjustment_date, quantity_delta, unit_cost, value_delta,
         reason_code, reason, status, created_by, approved_by, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':stock_adjustment:' || n),
         c.warehouse_id, c.item_id, DATE '2026-12-09' - n * 9,
         (n::numeric / 2), (50000 + n * 2000)::numeric,
         ((n::numeric / 2) * (50000 + n * 2000))::numeric,
         'COUNT_GAIN', format('Synthetic proposed count gain %s', n),
         (ARRAY['draft', 'submitted', 'approved', 'draft'])[n],
         c.maker_id, CASE WHEN n = 3 THEN c.checker_id END,
         TIMESTAMPTZ '2026-08-01 03:00:00+00' + n * INTERVAL '9 days');

      INSERT INTO inventory.physical_count
        (tenant_id, company_id, id, warehouse_id, item_id,
         count_date, system_qty, status, created_by, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':physical_count:' || n),
         c.warehouse_id, c.item_id, DATE '2026-12-09' - n * 18,
         0, 'draft', c.maker_id,
         TIMESTAMPTZ '2026-07-01 03:00:00+00' + n * INTERVAL '18 days');

      INSERT INTO workflow.approval_policy
        (tenant_id, company_id, id, document_type, revision, currency_code,
         n0_amount, n1_amount, n2_amount, status, proposed_by,
         checksum, reason, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':approval_policy:' || n),
         (ARRAY['sales_order', 'purchase_order', 'stock_adjustment', 'cash_payment'])[n],
         1, 'VND', 0, 50000000, 500000000,
         'pending_approval', c.maker_id,
         md5(c.company_id::text || ':approval_policy:' || n),
         'Synthetic policy proposal; not activated',
         TIMESTAMPTZ '2026-06-01 03:00:00+00' + n * INTERVAL '10 days');

      -- Historical, expired records never grant authority in this fixture.
      INSERT INTO workflow.approval_delegation
        (tenant_id, company_id, id, delegator_user_id, delegate_user_id,
         document_types, max_amount, currency_code, starts_at, ends_at,
         status, reason, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':approval_delegation:' || n),
         c.checker_id, c.maker_id,
         ARRAY[(ARRAY['sales_order', 'purchase_order', 'stock_adjustment', 'cash_payment'])[n]],
         (n * 1000000)::numeric, 'VND',
         TIMESTAMPTZ '2026-01-01 00:00:00+00' + n * INTERVAL '30 days',
         TIMESTAMPTZ '2026-01-08 00:00:00+00' + n * INTERVAL '30 days',
         'expired', 'Synthetic expired delegation; no active approval rights',
         TIMESTAMPTZ '2026-01-01 00:00:00+00' + n * INTERVAL '30 days');

      INSERT INTO document.template
        (tenant_id, company_id, id, code, name, document_type,
         version_no, locale, template_body, checksum, status,
         created_by, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':document_template:' || n),
         format('SYN-TPL-%s-%s', c.company_no, n),
         format('Synthetic draft template %s', n),
         (ARRAY['sales_order', 'purchase_order', 'cash_payment', 'stock_adjustment'])[n],
         1, 'vi-VN', format('Synthetic fixture template %s: {{document_number}}', n),
         md5(c.company_id::text || ':document_template:' || n),
         'draft', c.maker_id,
         TIMESTAMPTZ '2026-03-01 03:00:00+00' + n * INTERVAL '20 days');

      INSERT INTO document.comment
        (tenant_id, company_id, id, entity_type, entity_id,
         body, restricted, author_user_id, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':document_comment:' || n),
         'sales_order', pg_temp.seed_uuid(c.company_id::text || ':sales_order:' || n),
         format('Synthetic internal review note for order %s', n),
         n = 4, c.maker_id,
         TIMESTAMPTZ '2026-08-01 03:00:00+00' + n * INTERVAL '10 days');

      INSERT INTO document.task
        (tenant_id, company_id, id, entity_type, entity_id,
         title, assigned_to, created_by, due_at, status,
         completed_at, created_at)
      VALUES
        (c.tenant_id, c.company_id, pg_temp.seed_uuid(c.company_id::text || ':document_task:' || n),
         'sales_order', pg_temp.seed_uuid(c.company_id::text || ':sales_order:' || n),
         format('Synthetic review task %s', n), c.checker_id, c.maker_id,
         TIMESTAMPTZ '2026-12-09 03:00:00+00' + n * INTERVAL '3 days',
         (ARRAY['open', 'in_progress', 'completed', 'cancelled'])[n],
         CASE WHEN n = 3 THEN TIMESTAMPTZ '2026-11-25 03:00:00+00' END,
         TIMESTAMPTZ '2026-09-01 03:00:00+00' + n * INTERVAL '12 days');

      -- Tenant-scoped rule IDs and metric names include the fixture company;
      -- muted synthetic metrics cannot be mistaken for observed OPS evidence.
      INSERT INTO platform.ops_alert_rule
        (tenant_id, id, metric_key, threshold_text, owner_team,
         status, created_at)
      VALUES
        (c.tenant_id, pg_temp.seed_uuid(c.company_id::text || ':ops_alert_rule:' || n),
         format('synthetic.company_%s.metric_%s', c.company_no, n),
         format('synthetic threshold %s', n), 'fixture-team', 'muted',
         TIMESTAMPTZ '2026-10-01 03:00:00+00' + n * INTERVAL '5 days');
    END LOOP;
  END LOOP;
END
$seed$;
