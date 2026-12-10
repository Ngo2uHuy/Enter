-- WP-10: deterministic relational fixtures, diversity, tenant/company isolation.
-- Execute only in the fresh local DB created by run-pg-verification.mjs.
CREATE TEMP TABLE fixture_coverage(table_name text PRIMARY KEY, row_count bigint NOT NULL);
DO $$
DECLARE r record; n bigint;
BEGIN
  FOR r IN
    SELECT n.nspname, c.relname FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
    WHERE c.relkind IN ('r','p') AND NOT c.relispartition
      AND n.nspname NOT IN ('pg_catalog','information_schema') AND n.nspname NOT LIKE 'pg_%'
    ORDER BY n.nspname, c.relname
  LOOP
    EXECUTE format('SELECT count(*) FROM %I.%I', r.nspname, r.relname) INTO n;
    INSERT INTO fixture_coverage VALUES (r.nspname || '.' || r.relname, n);
  END LOOP;
END $$;
TABLE fixture_coverage;
SELECT count(*) FILTER (WHERE row_count > 0) AS populated_tables,
       count(*) FILTER (WHERE row_count = 0) AS empty_tables,
       sum(row_count) AS rows_including_reference_catalogs
FROM fixture_coverage;

DO $$
DECLARE
  tid uuid := md5('erp-s1-fixture-v1:tenant:1')::uuid;
  cid uuid; n bigint; r record;
BEGIN
  cid := md5('erp-s1-fixture-v1:' || tid || ':company:1')::uuid;
  IF (SELECT count(*) FROM platform.tenant WHERE code LIKE 'SYNTH-%') <> 3 OR
     (SELECT count(*) FROM platform.company c JOIN platform.tenant t ON t.id = c.tenant_id WHERE t.code LIKE 'SYNTH-%') <> 6 THEN
    RAISE EXCEPTION 'Synthetic tenant/company cardinality mismatch';
  END IF;
  IF (SELECT count(DISTINCT accounting_regime) FROM platform.company WHERE tenant_id IN
      (SELECT id FROM platform.tenant WHERE code LIKE 'SYNTH-%')) <> 3 THEN
    RAISE EXCEPTION 'Fixtures must preserve all three regime profiles (not legal approval)';
  END IF;
  IF EXISTS (
    SELECT 1 FROM finance.journal_line l JOIN platform.tenant t ON t.id = l.tenant_id
    WHERE t.code LIKE 'SYNTH-%' GROUP BY l.tenant_id,l.company_id,l.journal_id HAVING sum(l.debit) <> sum(l.credit)
  ) THEN RAISE EXCEPTION 'Synthetic journal lines do not balance'; END IF;
  IF (SELECT count(DISTINCT j.state) FROM finance.journal j JOIN platform.tenant t ON t.id = j.tenant_id WHERE t.code LIKE 'SYNTH-%') < 5 THEN
    RAISE EXCEPTION 'Missing synthetic journal state diversity';
  END IF;
  IF EXISTS (SELECT 1 FROM master.exchange_rate WHERE approved_by = created_by) OR
     EXISTS (SELECT 1 FROM sales.sales_order WHERE approved_by = created_by) OR
     EXISTS (SELECT 1 FROM purchasing.purchase_order WHERE approved_by = created_by) THEN
    RAISE EXCEPTION 'Synthetic maker/checker actors must differ';
  END IF;
  IF EXISTS (
    SELECT 1 FROM sales.sales_order o JOIN platform.tenant t ON t.id = o.tenant_id
    LEFT JOIN sales.sales_order_line l ON l.tenant_id = o.tenant_id AND l.company_id = o.company_id AND l.sales_order_id = o.id
    WHERE t.code LIKE 'SYNTH-%'
    GROUP BY o.tenant_id,o.company_id,o.id,o.quantity,o.total_amount
    HAVING count(l.id) = 0 OR sum(l.quantity) <> o.quantity OR sum(l.total_amount) <> o.total_amount
  ) THEN RAISE EXCEPTION 'Synthetic order header/lines do not reconcile'; END IF;
  IF (SELECT count(*) FROM (SELECT sales_order_id FROM sales.sales_order_line
      GROUP BY tenant_id,company_id,sales_order_id HAVING count(*) = 100) hundred_line_orders) <> 6 THEN
    RAISE EXCEPTION 'Expected one 100-line order per synthetic company';
  END IF;

  -- Verify all readable populated tenant tables with the actual non-bypass runtime role.
  -- Tenant-shared tables intentionally expose both companies; company tables expose one.
  PERFORM set_config('erp.tenant_id', tid::text, true);
  PERFORM set_config('erp.company_ids', cid::text, true);
  FOR r IN
    SELECT col.table_schema, col.table_name,
      EXISTS (SELECT 1 FROM information_schema.columns c2 WHERE c2.table_schema = col.table_schema
        AND c2.table_name = col.table_name AND c2.column_name = 'company_id') AS company_scoped
    FROM information_schema.columns col
    JOIN pg_namespace ns ON ns.nspname = col.table_schema
    JOIN pg_class pc ON pc.relnamespace = ns.oid AND pc.relname = col.table_name
    WHERE col.column_name = 'tenant_id' AND pc.relkind IN ('r','p') AND NOT pc.relispartition
      AND pc.relrowsecurity AND pc.relforcerowsecurity
      AND has_table_privilege('erp_app', pc.oid, 'SELECT')
    ORDER BY col.table_schema,col.table_name
  LOOP
    SET LOCAL ROLE erp_app;
    EXECUTE format('SELECT count(*) FROM %I.%I WHERE tenant_id <> $1', r.table_schema, r.table_name) INTO n USING tid;
    IF n <> 0 THEN RAISE EXCEPTION 'Cross-tenant fixture leak: %.%',r.table_schema,r.table_name; END IF;
    IF r.company_scoped THEN
      EXECUTE format('SELECT count(*) FROM %I.%I WHERE company_id IS NOT NULL AND company_id <> $1', r.table_schema,r.table_name) INTO n USING cid;
      IF n <> 0 THEN RAISE EXCEPTION 'Cross-company fixture leak: %.%',r.table_schema,r.table_name; END IF;
    END IF;
    RESET ROLE;
  END LOOP;
  RAISE NOTICE 'Synthetic fixture diversity / balance / RLS checks passed (local only).';
END $$;
