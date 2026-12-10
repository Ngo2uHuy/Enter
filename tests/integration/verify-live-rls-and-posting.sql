-- WP-10 live PostgreSQL verification (V-SEC-01/02, V-ACC-01/04, V-ARC-01).
DO $$
DECLARE
  tA uuid := '00000000-0000-7000-8000-00000000a001'; tB uuid := '00000000-0000-7000-8000-00000000b001';
  cA uuid := '00000000-0000-7000-8000-00000000a002'; cB uuid := '00000000-0000-7000-8000-00000000b002';
  uA uuid := '00000000-0000-7000-8000-00000000a003'; uA2 uuid := '00000000-0000-7000-8000-00000000a004';
  ledA uuid := '00000000-0000-7000-8000-00000000a010'; perA uuid := '00000000-0000-7000-8000-00000000a011';
  acc1 uuid := '00000000-0000-7000-8000-00000000a012'; acc2 uuid := '00000000-0000-7000-8000-00000000a013';
  jBad uuid := '00000000-0000-7000-8000-00000000a020'; jOk uuid := '00000000-0000-7000-8000-00000000a021';
  v_cnt bigint; v_caught boolean;
BEGIN
  INSERT INTO platform.tenant (id, code, name, plan_id, home_region, state)
  VALUES (tA, 'TEN-A', 'Tenant A', 's1_trade', 'vn-hn', 'active'), (tB, 'TEN-B', 'Tenant B', 's1_trade', 'vn-hn', 'active');
  INSERT INTO platform.company (tenant_id, id, code, legal_name, country_code, functional_currency, timezone, fiscal_year_start_month, accounting_regime, state)
  VALUES (tA, cA, 'CO-A', 'Company A', 'VN', 'VND', 'Asia/Ho_Chi_Minh', 1, 'TT99', 'active'),
         (tB, cB, 'CO-B', 'Company B', 'VN', 'VND', 'Asia/Ho_Chi_Minh', 1, 'TT99', 'active');
  INSERT INTO identity.user_account (id, issuer, subject, display_name, state)
  VALUES (uA, 'https://idp.synthetic.local', 'sub-a1', 'User A1', 'active'),
         (uA2, 'https://idp.synthetic.local', 'sub-a2', 'User A2', 'active');
  INSERT INTO finance.ledger (tenant_id, company_id, id, code, name, ledger_type, accounting_standard, functional_currency, state)
  VALUES (tA, cA, ledA, 'MAIN', 'Primary TT99', 'primary', 'TT99', 'VND', 'active');
  INSERT INTO finance.fiscal_period (tenant_id, company_id, id, ledger_id, fiscal_year, period_no, start_date, end_date, state)
  VALUES (tA, cA, perA, ledA, 2026, 12, DATE '2026-12-01', DATE '2026-12-31', 'open');
  INSERT INTO finance.account (tenant_id, company_id, id, code, name, account_type, normal_side, postable, status, effective_from)
  VALUES (tA, cA, acc1, '111', 'Cash', 'asset', 'debit', true, 'active', DATE '2026-01-01'),
         (tA, cA, acc2, '511', 'Revenue', 'revenue', 'credit', true, 'active', DATE '2026-01-01');

  SET LOCAL ROLE erp_app;

  SELECT count(*) INTO v_cnt FROM platform.company;
  IF v_cnt <> 0 THEN RAISE EXCEPTION 'V-SEC-02 FAIL: saw % rows without tenant context', v_cnt; END IF;

  PERFORM set_config('erp.tenant_id', tA::text, true);
  PERFORM set_config('erp.company_ids', cA::text, true);
  SELECT count(*) INTO v_cnt FROM platform.company;
  IF v_cnt <> 1 THEN RAISE EXCEPTION 'V-SEC-01 FAIL: expected 1 company, saw %', v_cnt; END IF;
  SELECT count(*) INTO v_cnt FROM platform.company WHERE tenant_id = tB;
  IF v_cnt <> 0 THEN RAISE EXCEPTION 'V-SEC-01 FAIL: cross-tenant leak'; END IF;

  v_caught := false;
  BEGIN
    INSERT INTO finance.journal (tenant_id, company_id, id, ledger_id, fiscal_period_id, posting_date, journal_type, state, document_number, description, functional_currency, functional_scale, policy_version, created_by, created_at, posted_by, posted_at, updated_at)
    VALUES (tA, cA, jBad, ledA, perA, DATE '2026-12-08', 'manual', 'posted', 'BT-BAD', 'Direct', 'VND', 0, 'v1', uA, now(), uA2, now(), now());
  EXCEPTION WHEN OTHERS THEN v_caught := true; END;
  IF NOT v_caught THEN RAISE EXCEPTION 'V-ARC-01 FAIL: direct INSERT posted allowed'; END IF;

  v_caught := false; BEGIN DELETE FROM finance.journal WHERE tenant_id = tA; EXCEPTION WHEN insufficient_privilege THEN v_caught := true; END;
  IF NOT v_caught THEN RAISE EXCEPTION 'V-ACC-04 FAIL: DELETE finance.journal allowed'; END IF;
  v_caught := false; BEGIN DELETE FROM inventory.stock_movement WHERE tenant_id = tA; EXCEPTION WHEN insufficient_privilege THEN v_caught := true; END;
  IF NOT v_caught THEN RAISE EXCEPTION 'V-ACC-04 FAIL: DELETE stock_movement allowed'; END IF;

  INSERT INTO finance.journal (tenant_id, company_id, id, ledger_id, fiscal_period_id, posting_date, journal_type, state, description, functional_currency, functional_scale, policy_version, created_by, created_at, approved_by, approved_at, updated_at)
  VALUES (tA, cA, jOk, ledA, perA, DATE '2026-12-08', 'manual', 'approved', 'WP-10 Balanced', 'VND', 0, 'v1', uA, now(), uA2, now(), now());
  INSERT INTO finance.journal_line (tenant_id, company_id, posting_date, journal_id, line_no, ledger_id, account_id, debit, credit, functional_scale, transaction_currency, transaction_debit, transaction_credit, transaction_scale, exchange_rate, rate_quote_basis, created_at)
  VALUES (tA, cA, DATE '2026-12-08', jOk, 1, ledA, acc1, 1000, 0, 0, 'VND', 1000, 0, 0, 1, 'per_unit_of_from', now()),
         (tA, cA, DATE '2026-12-08', jOk, 2, ledA, acc2, 0, 1000, 0, 'VND', 0, 1000, 0, 1, 'per_unit_of_from', now());
  INSERT INTO finance.posting_source_registry (tenant_id, company_id, source_type, source_id, source_version, ledger_id, posting_purpose, journal_id, posting_date)
  VALUES (tA, cA, 'manual', jOk, 1, ledA, 'primary', jOk, DATE '2026-12-08');
  INSERT INTO finance.ledger_balance_delta (tenant_id, company_id, id, ledger_id, fiscal_period_id, account_id, currency, posting_date, journal_id, debit, credit, created_at)
  VALUES (tA, cA, '00000000-0000-7000-8000-00000000a031', ledA, perA, acc1, 'VND', DATE '2026-12-08', jOk, 1000, 0, now()),
         (tA, cA, '00000000-0000-7000-8000-00000000a032', ledA, perA, acc2, 'VND', DATE '2026-12-08', jOk, 0, 1000, now());
  PERFORM finance.post_journal(tA, cA, jOk, 'BT-2026-000001', uA2, now());

  v_caught := false;
  BEGIN
    INSERT INTO finance.journal_line (tenant_id, company_id, posting_date, journal_id, line_no, ledger_id, account_id, debit, credit, functional_scale, transaction_currency, transaction_debit, transaction_credit, transaction_scale, exchange_rate, rate_quote_basis, created_at)
    VALUES (tA, cA, DATE '2026-12-08', jOk, 3, ledA, acc1, 100, 0, 0, 'VND', 100, 0, 0, 1, 'per_unit_of_from', now());
  EXCEPTION WHEN OTHERS THEN v_caught := true; END;
  IF NOT v_caught THEN RAISE EXCEPTION 'V-ARC-01 FAIL: insert into posted journal allowed'; END IF;

  v_caught := false;
  BEGIN DELETE FROM finance.journal_line WHERE tenant_id = tA AND company_id = cA AND journal_id = jOk; EXCEPTION WHEN OTHERS THEN v_caught := true; END;
  IF NOT v_caught THEN RAISE EXCEPTION 'V-ARC-01 FAIL: delete line of posted journal allowed'; END IF;

  RESET ROLE;
  RAISE NOTICE 'WP-10 LIVE RLS / IMMUTABILITY / BALANCED POSTING CHECKS PASSED.';
END $$;
