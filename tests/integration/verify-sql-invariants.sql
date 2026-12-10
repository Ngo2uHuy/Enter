-- WP-10 prepared SQL verification script (V-ARC-01, V-SEC-01/02, V-ACC-01/04).
-- KHÔNG chạy trước code_complete=true (SEQ-01); chạy trên PostgreSQL 17 và 18 sau khi apply đủ V0001..V0030.

DO $$
DECLARE
  v_missing_rls integer;
  v_missing_names text;
  v_bad_part integer;
  v_priv_leak integer;
  v_bad_role integer;
BEGIN
  -- 1. Mọi bảng nghiệp vụ có cột tenant_id (trừ partition con và danh sách control-plane tường minh) phải bật ENABLE + FORCE RLS.
  SELECT count(*), string_agg(n.nspname || '.' || c.relname, ', ') INTO v_missing_rls, v_missing_names
  FROM pg_class c
  JOIN pg_namespace n ON n.oid = c.relnamespace
  JOIN information_schema.columns col ON col.table_schema = n.nspname AND col.table_name = c.relname AND col.column_name = 'tenant_id'
  WHERE c.relkind IN ('r', 'p')
    AND NOT c.relispartition
    AND n.nspname NOT IN ('pg_catalog', 'information_schema')
    AND (n.nspname || '.' || c.relname) NOT IN (
      'platform.tenant_placement',
      'platform.tenant_provisioning_log',
      'identity.membership_directory',
      'identity.invitation_directory',
      'identity.session_security_event',
      'identity.auth_security_event'
    )
    AND (NOT c.relrowsecurity OR NOT c.relforcerowsecurity);
  IF v_missing_rls > 0 THEN
    RAISE EXCEPTION 'V-SEC-02 FAIL: % tenant tables missing ENABLE/FORCE RLS: %', v_missing_rls, v_missing_names;
  END IF;

  -- 2. Các bảng bắt buộc partition phải là partitioned table (relkind = 'p').
  SELECT count(*) INTO v_bad_part
  FROM (VALUES ('finance', 'journal_line'), ('inventory', 'stock_movement'), ('platform', 'audit_event'), ('platform', 'outbox')) AS req(s, t)
  LEFT JOIN pg_namespace n ON n.nspname = req.s
  LEFT JOIN pg_class c ON c.relnamespace = n.oid AND c.relname = req.t
  WHERE c.oid IS NULL OR c.relkind <> 'p';
  IF v_bad_part > 0 THEN
    RAISE EXCEPTION 'V-ARC-01 FAIL: % mandatory partitioned tables missing or unpartitioned', v_bad_part;
  END IF;

  -- 3. Role runtime erp_app không được có UPDATE/DELETE trên các bảng append-only, và không có DELETE trên finance.journal.
  SELECT count(*) INTO v_priv_leak
  FROM (VALUES ('finance.ledger_balance_delta'), ('finance.posting_source_registry'), ('inventory.stock_movement'), ('platform.audit_event')) AS tbl(fq)
  WHERE has_table_privilege('erp_app', tbl.fq, 'UPDATE') OR has_table_privilege('erp_app', tbl.fq, 'DELETE');
  IF v_priv_leak > 0 OR has_table_privilege('erp_app', 'finance.journal', 'DELETE') THEN
    RAISE EXCEPTION 'V-ACC-04 FAIL: erp_app has forbidden UPDATE/DELETE privilege on immutable tables';
  END IF;

  -- 4. Role runtime không được là superuser hoặc BYPASSRLS.
  SELECT count(*) INTO v_bad_role
  FROM pg_roles
  WHERE rolname IN ('erp_app', 'erp_worker', 'erp_report') AND (rolsuper OR rolbypassrls);
  IF v_bad_role > 0 THEN
    RAISE EXCEPTION 'V-SEC-02 FAIL: runtime role has SUPERUSER or BYPASSRLS';
  END IF;

  RAISE NOTICE 'WP-10 SQL static/schema invariants PASSED.';
END $$;
