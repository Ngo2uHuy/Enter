# Runbook S1 — Observability, Quotas & Cost Model Inputs (OPS-02, OPS-04, DECISIONS §3)

## 1. Telemetry & Bảo vệ PII/Secret (OPS-02)

- **Structured logs**: mang `correlationId`, `tenantId`, `companyId`, `actorId`, `errorCode`, `durationMs`; **cấm** ghi connection string, cookie, token OIDC, mật khẩu, số tài khoản ngân hàng chưa mask, CCCD/MST cá nhân chưa mask hoặc payload secret.
- **Health endpoints**: `/health/live` (process alive) và `/health/ready` (DB pool + IdP JWKS readiness); không lộ chi tiết nội bộ ra public.
- **Alert ownership tối thiểu**:
  - `db.sync_standby_lag_bytes` / `db.sync_standby_down` → SRE (Severity 1, chặn mất durability).
  - `outbox.oldest_pending_age_sec > 60` / `jobs.dlq_count > 0` → Integration On-call.
  - `api.5xx_rate > 0.1%` / `api.p95_latency_ms > 500` → Backend On-call.
  - `backup.base_backup_age_hours > 26` / `wal.archive_failed > 0` → DBA/SRE.

## 2. Quotas & Backpressure (OPS-04, ALG-08)

- Cấu hình per-tenant qua `platform.ops_quota_policy` (`rpm_limit`, `burst_limit`, `concurrency_limit`) cùng `platform.tenant_entitlement` (`max_users`, `max_companies`, `max_storage_gb`, `api_rpm_limit`).
- Quá tải trả HTTP `429` Problem Details kèm `Retry-After`; **không** làm dở dang giao dịch tài chính đã được tiếp nhận.

## 3. Input mô hình chi phí lập kế hoạch S1 (không phải báo giá hoặc quyền mua)

Nguồn: `plans/ERP-DECISIONS.md` §3 & `deploy/iac/cell-s1.tf` — trần lập kế hoạch **200.000.000 VND/tháng**:

| Hạng mục | Phân bổ tham khảo (VND/tháng) | Cấu hình ước tính cần benchmark |
|---|---|---|
| Compute (API + Worker + Keycloak) | 70.000.000 | API 3×(4 vCPU/8 GiB), Worker 2×(4 vCPU/8 GiB), Keycloak 2×HA |
| Database & Storage (PG18 CNPG) | 40.000.000 | 3×(8 vCPU/32 GiB), 500 GiB data + 150 GiB WAL mỗi node |
| Backup & DR khác vùng (HCM) | 40.000.000 | Barman Cloud S3 + DR standby HCM cùng cấu hình |
| Security & Observability | 20.000.000 | KMS/Vault, OTel metrics/logs/traces, SAST/SCA/SBOM |
| Non-prod (staging / verification) | 30.000.000 | Môi trường tách network/keys/dữ liệu synthetic |
| **Tổng trần kế hoạch S1** | **200.000.000** | Nếu báo giá/đo thực vượt trần → lập ADR điều chỉnh, không hạ bảo mật/durability |
