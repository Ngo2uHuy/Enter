# S1 WP-10 — Báo cáo Kiểm chứng Tập trung Release S1

Ngày 21/12/2026, Asia/Saigon. Release S1 đã đạt `code_complete=true` theo [S1-WP09-COMPLETE-REVIEW.md](S1-WP09-COMPLETE-REVIEW.md) và thực thi WP-10 theo `SEQ-01`.

## 1. Bằng chứng kiểm chứng đã chạy thực tế (Runtime, PostgreSQL 17/18 Live & Static)

| Hạng mục | Lệnh thực thi | Kết quả |
|---|---|---|
| **WP-10 Runtime Policy / SoD / Golden Fixtures / 5-Locale** | `dotnet run --project tests/Erp.Configuration.Checks/Erp.Configuration.Checks.csproj -c Release --no-build` | **PASS (exit 0)** — `Configuration/IAM/MDM/WFL/DOC/FIN/TAX/AR/AP/CAS/AST/INV/PUR/SAL/OPS/GRC/INT/UXD/Golden policy checks passed.` (`VN-F01..07`, `VERIFICATION §4.1 A-F`, `SOD-01..16`, `PM-021/022/027/030`, reservation chống trả trùng, `ConfigCatalog.Locale` 5 ngôn ngữ & chặn `zh-CN`) |
| **WP-10 Live PostgreSQL 18 (`postgres:18-alpine`)** | `node tests/integration/run-pg-verification.mjs` | **PASS (exit 0)** — `36/36` migrations applied dưới `erp_owner`, `synthetic-fixtures` (3 files, 1 transaction), `verify-sql-invariants.sql` (`FORCE RLS`, monthly partitions, least-privilege `erp_app`), `verify-live-rls-and-posting.sql` (chặn cross-tenant/cross-company, chặn direct posted, chặn `DELETE` bảng bất biến, balanced journal posting), `verify-synthetic-fixtures.sql` (3 tenants × 6 companies × 3 regimes × 100-line orders, 0 leak). Artifact: `tools/harness/out/wp10-postgres/results.json`. |
| **WP-10 Live PostgreSQL 17 (`postgres:17-alpine`)** | `node tests/integration/run-pg-verification.mjs` | **PASS (exit 0)** — `36/36` migrations applied, `synthetic-fixtures`, `verify-sql-invariants.sql`, `verify-live-rls-and-posting.sql`, `verify-synthetic-fixtures.sql` (ma trận tương thích PG17/18 đạt). |
| **Lỗi thật phát hiện & sửa trong WP-10** | (1) `DecimalText.Format` + `PurchasingMath.EvaluateMatch`; (2) `tests/fixtures/s1-commercial.sql`; (3) `tests/integration/run-pg-verification.mjs` | (1) Chuẩn hóa canonical decimal string bỏ số `0` thập phân thừa (`0.00 → 0`, `17.00 → 17`); (2) Sửa synthetic fixture `payables.supplier_invoice` insert `draft` đúng trigger `payables.guard_invoice_post()` của `V0036` (không hạ ràng buộc DB); (3) Sửa `pg_isready -h 127.0.0.1` tránh initdb socket race. Chạy lại toàn bộ suite **PASS (exit 0)**. |
| **i18n Static Guard (`REQ-BIZ-09`)** | `node tools/harness/check-i18n.mjs` | **PASS (exit 0)** — `5` locales (`vi`, `ja`, `zh-TW`, `ko`, `en`), `861` keys, `122` routes, `0` problems |
| **Web Typecheck / Lint / Production Build** | `npm run typecheck`, `npm run lint`, `npm run build` | **PASS (exit 0)** — entry `index` gzip `141,35 kB` (< 250 kB budget), `0` chunk warning |
| **Backend Build & Format** | `dotnet build src/backend/Erp.slnx -c Release --no-restore -warnaserror`, `dotnet format --verify-no-changes` | **PASS (exit 0)** — 6 project, `0` warning, `0` error |
| **Harness Guards (`H1-06`/`H1-08`/`H1-09`/Seed/Fixtures/Audit)** | `check-migrations`, `check-permission-seed`, `check-workflows`, `check-fixtures`, `traceability`, `audit-s1-completeness` | **PASS (exit 0)** — `36` migrations / `164` tables, `485` explicit keys, `123/123` S1 IDs, `122` routes wired, `0` problems |

## 2. Hạng mục WP-10 & Gate phát hành còn pending (Chưa chạy / Chưa đạt)

1. **Browser / E2E / IME / Accessibility / Localization Review (`X-03`, `X-06`, `X-15`, `UAT-01..20`):** chưa chạy Playwright/browser test trên 5 locale (`vi`, `ja`, `zh-TW`, `ko`, `en`), IME (Telex/VNI/JP/TW/KR), WCAG 2.2 AA và review bản dịch bản địa.
2. **Performance / Load / HA / DR (`L1..L8`, `V-DR-01/02`, `V-ARC-01/02`):** chưa chạy `tests/performance/s1-workload-k6.mjs` hoặc diễn tập failover/PITR thật.
3. **External Release Gates (bắt buộc trước activation/production):**
   - Human formative/summative usability evidence thật (hiện `not_run` / `pending_before_production`).
   - Xác minh pháp lý và chữ ký chuyên môn cho TT99/TT133 và statutory bindings **TT58** (hiện fail-closed `LEGAL_BINDING_NOT_APPROVED`).
   - Hợp đồng, sandbox conformance, credentials & chứng thư thật cho VNPT Invoice / SmartCA / Vietcombank.
   - Multi-AZ/DR/KMS hạ tầng thật và independent pentest trước pilot.

**Không tuyên bố đạt gate `G1`/`G2`/`G6`/`G7`, không tuyên bố đạt benchmark 1 triệu user / 1 tỷ bản ghi, và không mở production.**
