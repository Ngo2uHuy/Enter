-- Synthetic local fixtures only. FND-01..06, MDM-01..06, FIN-01..03, TAX-01.
-- Loaded by run-pg-verification.mjs in one transaction into a NEW isolated DB.
-- No production identities, credentials, statutory approval or external dispatch.
CREATE FUNCTION pg_temp.seed_uuid(value text) RETURNS uuid
LANGUAGE sql IMMUTABLE STRICT AS $$ SELECT md5('erp-s1-fixture-v1:' || value)::uuid $$;

CREATE TEMP TABLE seed_company (
  tenant_id uuid, company_id uuid, maker_id uuid, checker_id uuid,
  warehouse_id uuid, ledger_id uuid, period_id uuid,
  customer_id uuid, supplier_id uuid, item_id uuid, company_no integer
);

DO $$
DECLARE
  t integer; c integer; n integer; m integer;
  tid uuid; cid uuid; maker uuid; checker uuid; gid uuid; wh uuid;
  led uuid; per uuid; term uuid; unit uuid; box uuid; party uuid; item uuid;
  journal uuid; debit_account uuid; credit_account uuid;
  fixed_at timestamptz := TIMESTAMPTZ '2026-12-09 03:00:00+00';
  regime text; quantity numeric; amount numeric; journal_state text;
BEGIN
  FOR t IN 1..3 LOOP
    tid := pg_temp.seed_uuid('tenant:' || t);
    maker := pg_temp.seed_uuid('maker:' || t);
    checker := pg_temp.seed_uuid('checker:' || t);
    INSERT INTO identity.user_account(id, issuer, subject, display_name, state)
    VALUES (maker, 'https://synthetic.invalid', 'maker-' || t, 'Người lập giả lập ' || t, 'active'),
           (checker, 'https://synthetic.invalid', 'checker-' || t, 'Người duyệt giả lập ' || t, 'active');
    INSERT INTO platform.tenant(id, code, name, state, plan_id, home_region)
    VALUES (tid, 'SYNTH-' || t, (ARRAY['Thương mại giả lập', 'Phân phối giả lập', 'Dịch vụ giả lập'])[t], 'active', 'S1-STD', 'vn-hn');
    INSERT INTO platform.tenant_placement(tenant_id, cell_id, home_region, schema_version)
    VALUES (tid, 'synthetic-local', 'vn-hn', 'V0030');
    INSERT INTO platform.tenant_entitlement(tenant_id) VALUES (tid);
    gid := pg_temp.seed_uuid('group:' || t);
    INSERT INTO platform.entity_group(tenant_id, id, code, name, reporting_currency)
    VALUES (tid, gid, 'GROUP', 'Nhóm công ty giả lập ' || t, 'VND');
    FOR n IN 1..4 LOOP
      term := pg_temp.seed_uuid(tid || ':term:' || n);
      INSERT INTO master.payment_term(tenant_id, id, code, name, net_days, holiday_policy, status)
      VALUES (tid, term, 'NET-' || (n - 1) * 15, 'Thanh toán ' || (n - 1) * 15 || ' ngày',
              (n - 1) * 15, (ARRAY['exact','next_business_day','previous_business_day','exact'])[n],
              CASE WHEN n = 4 THEN 'inactive' ELSE 'active' END);
    END LOOP;
    unit := pg_temp.seed_uuid(tid || ':uom:unit'); box := pg_temp.seed_uuid(tid || ':uom:box');
    INSERT INTO master.uom(tenant_id, id, code, name, decimal_precision)
    VALUES (tid, unit, 'CAI', 'Cái', 0), (tid, box, 'THUNG', 'Thùng', 0),
           (tid, pg_temp.seed_uuid(tid || ':uom:kg'), 'KG', 'Kilôgam', 4);
    FOR n IN 1..12 LOOP
      party := pg_temp.seed_uuid(tid || ':party:' || n);
      INSERT INTO master.party(tenant_id, id, code, legal_name, party_kind, is_customer, is_supplier, address_line, status)
      VALUES (tid, party, 'DT-' || lpad(n::text, 3, '0'),
              (ARRAY['Công ty thử nghiệm Ánh Dương', 'Nhà cung cấp thử nghiệm Bình Minh', 'Đối tác thử nghiệm Bắc Nam'])[1 + (n - 1) % 3] || ' ' || n,
              CASE WHEN n = 12 THEN 'individual' ELSE 'organization' END,
              n % 2 = 1 OR n = 12, n % 2 = 0, 'Địa chỉ giả lập ' || n || ', không dùng giao dịch thật',
              CASE WHEN n = 11 THEN 'inactive' ELSE 'active' END);
    END LOOP;
    FOR n IN 1..10 LOOP
      item := pg_temp.seed_uuid(tid || ':item:' || n);
      INSERT INTO master.item(tenant_id, id, sku, name, item_type, base_uom_id, valuation_method, status)
      VALUES (tid, item, 'SKU-' || lpad(n::text, 3, '0'),
              (ARRAY['Bàn phím thử nghiệm', 'Giấy A4 thử nghiệm', 'Vật tư thử nghiệm', 'Dụng cụ thử nghiệm', 'Dịch vụ thử nghiệm'])[1 + (n - 1) % 5] || ' ' || n,
              (ARRAY['goods','goods','material','tool','service'])[1 + (n - 1) % 5], unit,
              (ARRAY['moving_average','fifo','periodic_average','specific'])[1 + (n - 1) % 4],
              CASE WHEN n = 10 THEN 'discontinued' ELSE 'active' END);
      INSERT INTO master.item_uom_conversion(tenant_id, id, item_id, from_uom_id, to_uom_id, factor)
      VALUES (tid, pg_temp.seed_uuid(item || ':conversion'), item, box, unit, 6 + n);
    END LOOP;
    FOR c IN 1..2 LOOP
      cid := pg_temp.seed_uuid(tid || ':company:' || c);
      regime := (ARRAY['TT99','TT133','TT58'])[t];
      INSERT INTO platform.company(tenant_id, id, code, legal_name, country_code, functional_currency, group_id, accounting_regime)
      VALUES (tid, cid, 'CT-' || c, 'Công ty giả lập ' || t || '.' || c, 'VN', 'VND', gid, regime);
      FOR n IN 1..3 LOOP
        INSERT INTO platform.branch(tenant_id, company_id, id, code, name, effective_from, state)
        VALUES (tid, cid, pg_temp.seed_uuid(cid || ':branch:' || n), 'CN-' || n, 'Chi nhánh giả lập ' || n, DATE '2026-01-01', CASE WHEN n = 3 THEN 'inactive' ELSE 'active' END);
        INSERT INTO platform.org_unit(tenant_id, company_id, id, code, name, unit_type, effective_from)
        VALUES (tid, cid, pg_temp.seed_uuid(cid || ':org:' || n), 'DV-' || n, 'Đơn vị giả lập ' || n,
                (ARRAY['department','cost_center','site'])[n], DATE '2026-01-01');
        wh := pg_temp.seed_uuid(cid || ':warehouse:' || n);
        INSERT INTO platform.warehouse(tenant_id, company_id, id, code, name, org_unit_id, warehouse_type)
        VALUES (tid, cid, wh, 'KHO-' || n, 'Kho giả lập ' || n, pg_temp.seed_uuid(cid || ':org:' || n),
                (ARRAY['standard','transit','quarantine'])[n]);
        INSERT INTO platform.warehouse_location(tenant_id, company_id, id, warehouse_id, code, name, location_type)
        SELECT tid, cid, pg_temp.seed_uuid(wh || ':location:' || s), wh, 'VT-' || s, 'Vị trí giả lập ' || s,
               (ARRAY['storage','receiving','shipping'])[s] FROM generate_series(1,3) s;
      END LOOP;
      wh := pg_temp.seed_uuid(cid || ':warehouse:1');
      led := pg_temp.seed_uuid(cid || ':ledger');
      INSERT INTO finance.ledger(tenant_id, company_id, id, code, name, ledger_type, accounting_standard, functional_currency)
      VALUES (tid, cid, led, 'MAIN', 'Sổ giả lập - không xác nhận pháp lý', 'primary', regime, 'VND');
      FOR m IN 1..12 LOOP
        per := pg_temp.seed_uuid(cid || ':period:' || m);
        INSERT INTO finance.fiscal_period(tenant_id, company_id, id, ledger_id, fiscal_year, period_no, start_date, end_date)
        VALUES (tid, cid, per, led, 2026, m, make_date(2026,m,1), (make_date(2026,m,1) + interval '1 month - 1 day')::date);
        INSERT INTO finance.fiscal_period_subledger(tenant_id, company_id, fiscal_period_id, subledger)
        SELECT tid, cid, per, s FROM unnest(ARRAY['AR','AP','INV','CAS','AST']) s;
      END LOOP;
      per := pg_temp.seed_uuid(cid || ':period:12');
      -- Deliberately synthetic account codes: never activate a statutory CoA binding.
      FOR n IN 1..7 LOOP
        INSERT INTO finance.account(tenant_id, company_id, id, code, name, account_type, normal_side, effective_from)
        VALUES (tid, cid, pg_temp.seed_uuid(cid || ':account:' || n), 'SYN-' || n,
                (ARRAY['Tiền giả lập','Phải thu giả lập','Hàng tồn giả lập','Phải trả giả lập','Doanh thu giả lập','Chi phí giả lập','Tiền ngân hàng giả lập'])[n],
                (ARRAY['asset','asset','asset','liability','revenue','expense','asset'])[n],
                CASE WHEN n IN (4,5) THEN 'credit' ELSE 'debit' END, DATE '2026-01-01');
      END LOOP;
      debit_account := pg_temp.seed_uuid(cid || ':account:1'); credit_account := pg_temp.seed_uuid(cid || ':account:5');
      FOR n IN 1..6 LOOP
        journal := pg_temp.seed_uuid(cid || ':journal:' || n);
        journal_state := (ARRAY['draft','submitted','approved','rejected','cancelled','draft'])[n];
        amount := (ARRAY[1,1000,4999999,5000000,50000000,500000001]::numeric[])[n];
        INSERT INTO finance.journal(tenant_id, company_id, id, ledger_id, fiscal_period_id, posting_date, journal_type, state, description, functional_currency, functional_scale, policy_version, created_by, created_at, updated_at, approved_by, approved_at)
        VALUES (tid, cid, journal, led, per, DATE '2026-12-09', 'manual', journal_state, 'Bút toán giả lập ' || n,
                'VND', 0, 'synthetic-v1', maker, fixed_at, fixed_at,
                CASE WHEN journal_state = 'approved' THEN checker END, CASE WHEN journal_state = 'approved' THEN fixed_at END);
        INSERT INTO finance.journal_line(tenant_id, company_id, posting_date, journal_id, line_no, ledger_id, account_id, debit, credit, functional_scale, transaction_currency, transaction_debit, transaction_credit, transaction_scale, exchange_rate, rate_quote_basis, created_at)
        VALUES (tid,cid,DATE '2026-12-09',journal,1,led,debit_account,amount,0,0,'VND',amount,0,0,1,'per_unit_of_from',fixed_at),
               (tid,cid,DATE '2026-12-09',journal,2,led,credit_account,0,amount,0,'VND',0,amount,0,1,'per_unit_of_from',fixed_at);
      END LOOP;
      FOR n IN 1..12 LOOP
        INSERT INTO master.party_company_override(tenant_id, company_id, party_id, payment_term_id, credit_limit, currency_code)
        VALUES (tid, cid, pg_temp.seed_uuid(tid || ':party:' || n), pg_temp.seed_uuid(tid || ':term:' || (1 + (n - 1) % 3)), n * 50000000::numeric, 'VND');
      END LOOP;
      FOR n IN 1..3 LOOP
        INSERT INTO master.exchange_rate(tenant_id, company_id, id, rate_type, from_currency, to_currency, rate, effective_date, source_name, status, created_by, approved_by, approved_at)
        VALUES (tid,cid,pg_temp.seed_uuid(cid || ':fx:' || n),(ARRAY['spot','buy','closing'])[n],(ARRAY['USD','EUR','JPY'])[n],
                'VND',(ARRAY[25400.125,27500.5,165.25]::numeric[])[n],DATE '2026-12-09','SYNTHETIC - not bank quotes',
                CASE WHEN n = 3 THEN 'draft' ELSE 'approved' END,maker,CASE WHEN n < 3 THEN checker END,CASE WHEN n < 3 THEN fixed_at END);
        INSERT INTO tax.tax_code(tenant_id,company_id,id,code,name,tax_kind,rate,account_role,effective_from,legal_basis,status,created_by)
        VALUES (tid,cid,pg_temp.seed_uuid(cid || ':tax:' || n),'SYN-VAT-' || n,'Thuế giả lập ' || n,
                (ARRAY['vat_zero','vat_output','vat_input'])[n],(ARRAY[0,0.08,0.10]::numeric[])[n],
                'synthetic.tax',DATE '2026-01-01','SYNTHETIC ONLY - not a statutory binding','draft',maker);
      END LOOP;
      INSERT INTO seed_company VALUES (tid,cid,maker,checker,wh,led,per,
        pg_temp.seed_uuid(tid || ':party:1'), pg_temp.seed_uuid(tid || ':party:2'), pg_temp.seed_uuid(tid || ':item:1'),(t - 1) * 2 + c);
    END LOOP;
  END LOOP;
END $$;
