-- capability: IAM-03, OPS-01
-- V0002: hàm scope cho RLS và tạo partition. Chạy bằng erp_owner (runner SET ROLE).
-- Tenant context là GUC transaction-local do interceptor set bằng set_config(..., true) ngay sau BEGIN;
-- thiếu context → hàm trả NULL/mảng rỗng → policy false (fail-closed).

CREATE FUNCTION platform.current_tenant_id() RETURNS uuid
LANGUAGE sql STABLE PARALLEL SAFE
AS $$ SELECT nullif(current_setting('erp.tenant_id', true), '')::uuid $$;

CREATE FUNCTION platform.current_company_ids() RETURNS uuid[]
LANGUAGE sql STABLE PARALLEL SAFE
AS $$ SELECT coalesce(string_to_array(nullif(current_setting('erp.company_ids', true), ''), ',')::uuid[], '{}'::uuid[]) $$;

CREATE FUNCTION platform.current_principal() RETURNS text
LANGUAGE sql STABLE PARALLEL SAFE
AS $$ SELECT nullif(current_setting('erp.principal', true), '') $$;

-- Bảng tenant-shared: chỉ cần tenant khớp context.
CREATE FUNCTION platform.tenant_visible(p_tenant_id uuid) RETURNS boolean
LANGUAGE sql STABLE PARALLEL SAFE
AS $$ SELECT p_tenant_id IS NOT NULL AND p_tenant_id = platform.current_tenant_id() $$;

-- Bảng company-scoped: tenant khớp và company nằm trong danh sách company được phép của transaction.
CREATE FUNCTION platform.company_visible(p_tenant_id uuid, p_company_id uuid) RETURNS boolean
LANGUAGE sql STABLE PARALLEL SAFE
AS $$ SELECT platform.tenant_visible(p_tenant_id) AND p_company_id = ANY (platform.current_company_ids()) $$;

-- Tạo trước partition tháng cho bảng partition theo date (journal_line, stock_movement). Partition con không cấp quyền
-- cho role runtime: truy cập trực tiếp child sẽ bỏ qua policy của bảng cha (ARCH §3.4).
CREATE FUNCTION platform.ensure_monthly_date_partitions(p_parent regclass, p_from date, p_months bigint) RETURNS void
LANGUAGE plpgsql
SET search_path = pg_catalog
AS $$
DECLARE
  v_schema text;
  v_table text;
  v_start date := date_trunc('month', p_from)::date;
  v_lower date;
  v_upper date;
  v_child text;
  i bigint;
BEGIN
  SELECT n.nspname, c.relname INTO STRICT v_schema, v_table
  FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
  WHERE c.oid = p_parent;
  FOR i IN 0 .. p_months - 1 LOOP
    v_lower := (v_start + make_interval(months => i::int))::date;
    v_upper := (v_start + make_interval(months => i::int + 1))::date;
    v_child := format('%s_p%s', v_table, to_char(v_lower, 'YYYYMM'));
    EXECUTE format('CREATE TABLE IF NOT EXISTS %I.%I PARTITION OF %I.%I FOR VALUES FROM (%L) TO (%L)',
                   v_schema, v_child, v_schema, v_table, v_lower, v_upper);
    EXECUTE format('REVOKE ALL ON %I.%I FROM PUBLIC, erp_app, erp_worker, erp_report', v_schema, v_child);
  END LOOP;
END
$$;

-- Tương tự cho bảng partition theo created_at timestamptz; biên tháng tính theo UTC, không theo TimeZone của session.
CREATE FUNCTION platform.ensure_monthly_timestamptz_partitions(p_parent regclass, p_from date, p_months bigint) RETURNS void
LANGUAGE plpgsql
SET search_path = pg_catalog
AS $$
DECLARE
  v_schema text;
  v_table text;
  v_start date := date_trunc('month', p_from)::date;
  v_lower timestamptz;
  v_upper timestamptz;
  v_child text;
  i bigint;
BEGIN
  SELECT n.nspname, c.relname INTO STRICT v_schema, v_table
  FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
  WHERE c.oid = p_parent;
  FOR i IN 0 .. p_months - 1 LOOP
    v_lower := (v_start + make_interval(months => i::int))::timestamp AT TIME ZONE 'UTC';
    v_upper := (v_start + make_interval(months => i::int + 1))::timestamp AT TIME ZONE 'UTC';
    v_child := format('%s_p%s', v_table, to_char(v_start + make_interval(months => i::int), 'YYYYMM'));
    EXECUTE format('CREATE TABLE IF NOT EXISTS %I.%I PARTITION OF %I.%I FOR VALUES FROM (%L) TO (%L)',
                   v_schema, v_child, v_schema, v_table, v_lower, v_upper);
    EXECUTE format('REVOKE ALL ON %I.%I FROM PUBLIC, erp_app, erp_worker, erp_report', v_schema, v_child);
  END LOOP;
END
$$;

REVOKE ALL ON ALL FUNCTIONS IN SCHEMA platform FROM PUBLIC;
GRANT EXECUTE ON FUNCTION platform.current_tenant_id(), platform.current_company_ids(), platform.current_principal(),
  platform.tenant_visible(uuid), platform.company_visible(uuid, uuid) TO erp_app, erp_report;
