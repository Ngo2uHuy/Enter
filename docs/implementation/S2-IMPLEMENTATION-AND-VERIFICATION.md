# Release S2 — Hoàn tất toàn bộ Tier S (CRM, PAY-09, BIA, WEB)

Ngày 21/12/2026, Asia/Saigon. Phạm vi: **17 ID mục tiêu Release S2** (`CRM-01..04`, `PAY-09`, `BIA-01..02`, `WEB-01..06`, `WEB-08..10`, `WEB-12` theo `plans/release-manifest.json`), hoàn tất 100% capability tier S (`123 S1 + 17 S2 = 140` phạm vi S1/S2).

## 1. Phạm vi, Tenant/Company & Quyền

- **Migration:** `V0037__s2_crm_pay_bia_web.sql` (additive, 11 bảng mới trên 4 schema `crm`, `payroll`, `analytics`, `web`; toàn bộ bật `ENABLE` + `FORCE RLS`, cấp quyền tối thiểu `SELECT/INSERT/UPDATE` cho `erp_app`, không `DELETE`).
- **Quyền (`62` explicit keys mới, khớp `plans/ERP-PERMISSION-MATRIX.md` §4.5/4.15/4.18, không wildcard/role grant):**
  - `CRM-01..04` (`21` keys): `crm.lead.*`, `crm.account.*`, `crm.contact.*`, `crm.consent.edit`, `crm.opportunity.*`, `crm.activity.*`.
  - `PAY-09` (`6` keys): `pay.insurance.view`, `pay.insurance.sensitive.view`, `pay.insurance.declare`, `pay.insurance.approve`, `pay.insurance.export`, `pay.insurance.configure`.
  - `BIA-01..02` (`6` keys): `bia.report.*`, `bia.dashboard.*`.
  - `WEB-01..06/08..10/12` (`29` keys): `web.page.*`, `web.cms.*`, `web.preview.view`, `web.cache.purge`, `web.render.view`, `web.seo.metadata.*`, `web.redirect.*`, `web.url_policy.configure`, `web.sitemap.view`, `web.robots.configure`, `web.route_matrix.configure`, `web.structured_data.*`, `web.perf.view`, `web.docs.*`, `web.analytics.*`, `web.consent.configure`.
- **Tác động kế toán & ràng buộc nghiệp vụ:**
  - `CRM-01..04`: chống trùng email lead đang mở, `opt_out` luôn ghi đè `marketing_consent` (`GRC-09`), bắt buộc lý do đóng `won`/`lost`, lưu múi giờ nhắc việc. Không sinh bút toán trực tiếp.
  - `PAY-09` (`D13`): không phụ thuộc payroll engine tier M; trần BHXH/BHYT/BHTN đọc từ bảng tham số hiệu lực (không hardcode); dùng `EmployeeExternalRef` + `sourceBatchHash`; che lương/CCCD mặc định khi thiếu `pay.insurance.sensitive.view`; duyệt độc lập (`SOD-08`) và xuất file yêu cầu step-up MFA. Hạch toán chi phí lương/BH tại tier S tiếp tục đi qua `FIN-03` (`PM-097..100`).
  - `BIA-01..02`: báo cáo `as_of_mode` (`cutoff_date`/`fiscal_period`) và dashboard theo role có `freshness_sla_seconds` tường minh.
  - `WEB-01..06/08..10/12`: phạm vi tenant tách biệt dữ liệu tài chính private; bản nháp/lưu trữ luôn `indexable = false`; người biên tập không tự xuất bản (`created_by <> approved_by`); sitemap chỉ xuất canonical `published + indexable`; redirect chặn open-redirect (`//...`) và self-loop; lưu cấu hình `robots.txt`, `private_route_prefixes`, `cache_purged_at` và `analytics_consent_required`.
- **Frontend & Đa ngôn ngữ (`REQ-BIZ-09`):** bổ sung 10 route mới (`crm/*`, `payroll/insurance`, `analytics/*`, `web/*`) với lazy-loaded `S2Pages.tsx`, cập nhật đủ 5 locale (`vi`, `ja`, `zh-TW`, `ko`, `en`) cho toàn bộ `132` route và `886` leaf keys.

## 2. Kết quả kiểm chứng S2 (Static + Runtime + Live PostgreSQL 17/18)

### 2.1 Kiểm chứng tĩnh (trước khi mở runtime theo `SEQ-01`)
- `dotnet build src/backend/Erp.slnx -c Release --no-restore -warnaserror`: **PASS (0 warnings, 0 errors)**.
- `dotnet build tests/Erp.Configuration.Checks/Erp.Configuration.Checks.csproj -c Release --no-restore -warnaserror`: **PASS (0 warnings, 0 errors)** — `S2PolicyChecks` tổ chức đúng namespace biên module `Erp.Core.Modules.<Module>.Contracts` theo `H1-05`.
- `dotnet format src/backend/Erp.slnx --no-restore --verify-no-changes`: **PASS (exit 0)**.
- Web (`src/web`): `npm run typecheck`, `npm run lint`, `npm run build` đều **PASS (exit 0)**; entry gzip `146.12 kB` (`< 250 kB`), `0` chunk warning.
- `node tools/harness/check-migrations.mjs`: **PASS (exit 0)** — `37` migrations, `175` bảng, `0` lỗi (`H1-06` explicit `ENABLE`/`FORCE RLS` + policy trên toàn bộ 11 bảng S2).
- `node tools/harness/check-permission-seed.mjs`: **PASS (exit 0)** — `547` explicit registered keys (`485` S1 + `62` S2), không wildcard/role grant.
- `node tools/harness/check-i18n.mjs`: **PASS (exit 0)** — `5` locales (`vi`, `ja`, `zh-TW`, `ko`, `en`), `886` keys, `132` routes, `0` problems.
- `node tools/harness/check-workflows.mjs`: **PASS (exit 0)**.
- `node tools/harness/traceability.mjs --release S2 --require-complete`: **PASS (exit 0)** — `17/17` ID mục tiêu, `0` thiếu.
- `node tools/harness/traceability.mjs --release S1 --require-complete`: **PASS (exit 0)** — `123/123` ID mục tiêu, `0` thiếu.
- `node tools/harness/audit-s1-completeness.mjs`: **PASS (exit 0)** — `132` routes wired, `0` blocked, `0` problems.

### 2.2 Kiểm chứng runtime & Live PostgreSQL 18 / 17 Matrix (sau `code_complete=true`)
- `dotnet run --project tests/Erp.Configuration.Checks/Erp.Configuration.Checks.csproj -c Release --no-build`: **PASS (exit 0)** — chạy đủ bộ S1 + `S2PolicyChecks` (`CrmPolicyChecks`, `PayrollPolicyChecks` với trần ND161/2026 + `SOD-08` + PII mask + step-up export, `AnalyticsPolicyChecks`, `WebCmsPolicyChecks` với SoD xuất bản + sitemap + chặn open-redirect/loop) + Golden fixtures.
- `node tests/integration/run-pg-verification.mjs`: **PASS (exit 0)** trên cả hai image `postgres:18-alpine` và `postgres:17-alpine`:
  - Áp dụng thành công `37/37` migrations (`V0001..V0037`).
  - `verify-sql-invariants.sql`: **OK** (toàn bộ 175 bảng giữ tenant/company isolation, `ENABLE`/`FORCE RLS`, `NUMERIC`, không grant `DELETE` sai phạm).
  - `verify-live-rls-and-posting.sql`: **OK**.
  - `verify-synthetic-fixtures.sql`: **OK**.
  - Bằng chứng JSON lưu tại `tools/harness/out/wp10-postgres/results.json`.

### 2.3 Giới hạn ngoại vi chưa hoàn tất (giữ `pending_before_production`)
- Kiểm chứng trình duyệt E2E/a11y/IME 5 ngôn ngữ, rà soát bản địa hóa bản ngữ, kiểm thử tải k6, chứng nhận pháp lý TT99/TT133/TT58/BHXH, sandbox/chứng thư nhà cung cấp, multi-AZ/DR/KMS và pentest độc lập vẫn còn chờ ngoài phạm vi agent. Không báo đạt production hoặc legal sign-off.
