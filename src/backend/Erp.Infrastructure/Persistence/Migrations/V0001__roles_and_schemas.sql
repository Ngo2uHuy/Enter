-- capability: OPS-01, IAM-03
-- run-as: bootstrap
-- V0001: role và schema nền (BLUEPRINT §6 Roles). Chạy bằng login bootstrap có CREATEROLE + quyền CREATE trên database;
-- production nên khai báo role qua IaC/CloudNativePG managed roles, khối DO dưới đây khi đó chỉ xác nhận tồn tại.
-- Role ứng dụng NOLOGIN, NOSUPERUSER, NOBYPASSRLS; login thật được GRANT role này ngoài repo (không có mật khẩu trong migration).
-- Tương thích PostgreSQL 17 và 18.

DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'erp_owner') THEN
    CREATE ROLE erp_owner NOLOGIN NOSUPERUSER NOBYPASSRLS NOCREATEROLE NOCREATEDB;
  END IF;
  IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'erp_app') THEN
    CREATE ROLE erp_app NOLOGIN NOSUPERUSER NOBYPASSRLS NOCREATEROLE NOCREATEDB;
  END IF;
  IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'erp_worker') THEN
    CREATE ROLE erp_worker NOLOGIN NOSUPERUSER NOBYPASSRLS NOCREATEROLE NOCREATEDB;
  END IF;
  IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'erp_report') THEN
    CREATE ROLE erp_report NOLOGIN NOSUPERUSER NOBYPASSRLS NOCREATEROLE NOCREATEDB;
  END IF;
END
$$;

-- Fail-closed nếu role đã tồn tại nhưng bị cấp quyền vượt mức.
DO $$
BEGIN
  IF EXISTS (
    SELECT 1 FROM pg_roles
    WHERE rolname IN ('erp_owner', 'erp_app', 'erp_worker', 'erp_report') AND (rolsuper OR rolbypassrls)
  ) THEN
    RAISE EXCEPTION 'erp roles must be NOSUPERUSER NOBYPASSRLS';
  END IF;
END
$$;

-- Worker chạy cùng command/handler với app (job, consumer) nên kế thừa quyền app, không thêm quyền bypass.
GRANT erp_app TO erp_worker;

DO $$
BEGIN
  EXECUTE format('GRANT CREATE, CONNECT ON DATABASE %I TO erp_owner', current_database());
  EXECUTE format('GRANT CONNECT ON DATABASE %I TO erp_app, erp_worker, erp_report', current_database());
  EXECUTE format('REVOKE CREATE ON SCHEMA public FROM PUBLIC');
END
$$;

CREATE SCHEMA IF NOT EXISTS platform AUTHORIZATION erp_owner;
CREATE SCHEMA IF NOT EXISTS identity AUTHORIZATION erp_owner;
CREATE SCHEMA IF NOT EXISTS configuration AUTHORIZATION erp_owner;
CREATE SCHEMA IF NOT EXISTS integration AUTHORIZATION erp_owner;
CREATE SCHEMA IF NOT EXISTS finance AUTHORIZATION erp_owner;

GRANT USAGE ON SCHEMA platform, identity, configuration, integration, finance TO erp_app, erp_report;
