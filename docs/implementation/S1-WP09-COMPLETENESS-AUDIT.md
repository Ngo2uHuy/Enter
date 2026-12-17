# WP-08 & WP-09 — Hoàn thiện hạ tầng/runbooks & Kiểm toán tĩnh toàn bộ Release S1

Ngày 08/12/2026; cập nhật audit 09/12/2026, Asia/Saigon. Phạm vi: **123 ID mục tiêu Release S1** (`112 full + 11 slice` theo `plans/release-manifest.json`), WP-08/09 và bộ kiểm thử chuẩn bị cho WP-10. Trạng thái hiện tại: `wp09_remediation_in_progress`, `code_complete=false`, `runtime_tests_allowed=false` theo `SEQ-03`.

## 1. Hạng mục WP-08 đã hoàn thiện

- **IaC & Kubernetes templates (chưa apply/deploy, không chứa credentials — AGENTS #9)**:
  - `deploy/iac/cell-s1.tf`: hợp đồng cell S1 FPT Cloud VN (`vn-hn` primary / `vn-hcm` DR), ràng buộc PostgreSQL 18 + `minSyncReplicas >= 1`, chính sách lưu trữ 35 ngày PITR / 13 bản tháng / 10 năm sổ đã đóng, và phân bổ trần kế hoạch 200 triệu VND/tháng.
  - `deploy/k8s/cnpg-postgres18-ha.yaml`: CloudNativePG 3 node đồng bộ đa AZ (`synchronous_commit=remote_apply`, `dataDurability: required`), Barman Cloud WAL + base backup hằng ngày, `PgBouncer` transaction mode (`max_prepared_statements: 100`), và cụm DR replica TP.HCM.
  - `deploy/k8s/erp-workloads.yaml`: `Deployment` non-root read-only filesystem cho `erp-api` (3×4vCPU/8GiB) và `erp-worker` (2×4vCPU/8GiB), `PodDisruptionBudget`, và `NetworkPolicy` cô lập DB nội bộ.
- **ADR & Runbooks vận hành**:
  - `docs/adr/README.md`: tổng hợp chính thức `ADR-001..016` (owner, trạng thái `design_selected`, quyết định và evidence còn thu).
  - `docs/runbooks/S1-HA-DR-FAILOVER.md` (OPS-06, V-DR-01, L8).
  - `docs/runbooks/S1-SINGLE-TENANT-PITR-RESTORE.md` (OPS-03, V-DR-02 — khôi phục 1 tenant ở sandbox và đối chiếu bằng bút toán điều chỉnh).
  - `docs/runbooks/S1-TENANT-MOVE-AND-ARCHIVE.md` (V-ARC-02 state inventory + lưu trữ 10 năm sổ đã đóng có legal-hold).
  - `docs/runbooks/S1-OBSERVABILITY-AND-COST-MODEL.md` (OPS-02/04 metrics/alerts không PII/secret và input chi phí S1).
- **Tối ưu đóng gói Frontend (`UXD-11`)**:
  - `src/web/erp/vite.config.ts`: tách 4 vendor chunks (`vendor-react`, `vendor-query`, `vendor-i18n-zod`, `vendor-icons`), đưa `index` xuống `240,01 kB` (gzip `79,47 kB`) và **loại bỏ hoàn toàn cảnh báo Vite chunk > 500 kB**.

## 2. Bộ kiểm chứng WP-10 đã chuẩn bị (chưa chạy theo `SEQ-01`)

- `tests/Erp.Configuration.Checks/GoldenFinancialFixtureChecks.cs`: mã hóa bộ golden financial fixtures `VN-F01..07` (`ERP-COUNTRY-PACK-VN.md`) và `VERIFICATION §4.1` (A–F), đã compile trong deferred suite.
- `tests/integration/verify-sql-invariants.sql`: script kiểm tra `FORCE RLS` mọi bảng tenant/company, bảng phân vùng `journal_line`/`stock_movement`/`audit_event`/`outbox`, quyền tối thiểu của `erp_app` (không `UPDATE`/`DELETE` trên bảng bất biến, không `SUPERUSER`/`BYPASSRLS`).
- `tests/performance/s1-workload-k6.mjs`: script k6 khớp `plans/workload-manifest.json` (`S1 L1..L7`, 90% read / 10% mutation, `Idempotency-Key`, threshold `http_req_failed < 0.1%`).
- `tests/e2e/s1-uat-matrix.json`: ma trận liên kết đầy đủ `UAT-01`, `UAT-02a`, `UAT-03..08`, `UAT-09a`, `UAT-10`, `UAT-11`, `UAT-17..20` và `V-ACC..V-ARC`.
- `tools/harness/audit-s1-completeness.mjs`: script kiểm toán tự động WP-09.

## 3. Bằng chứng kiểm tra tĩnh tổng hợp

Các dòng build/check sau là snapshot ngày 08/12/2026, trước thay đổi UX-01..05; không chứng minh code hiện tại vẫn pass. Audit route cuối bảng được chạy lại ngày 09/12/2026.

| Kiểm tra | Kết quả |
|---|---|
| `dotnet build src/backend/Erp.slnx -c Release --no-restore` | Exit 0 — 6 project, 0 warning, 0 error |
| `dotnet build tests/Erp.Configuration.Checks/Erp.Configuration.Checks.csproj -c Release --no-restore` | Exit 0 — 0 warning, 0 error (chỉ compile, chưa chạy assertions) |
| `dotnet format --verify-no-changes` (`Erp.slnx` & `Erp.Configuration.Checks`) | Cả hai Exit 0 |
| Web `npm run typecheck`, `npm run lint`, `npm run build` | Đều Exit 0; built trong 953ms; **0 cảnh báo Vite chunk** (`index` gzip 79,47 kB, `vendor-react` gzip 123,40 kB) |
| `node tools/harness/check-migrations.mjs` (`H1-06`) | Exit 0 — **30 migration, 157 bảng, 0 lỗi** (`squawk=skipped`) |
| `node tools/harness/check-permission-seed.mjs` | Exit 0 — **485 explicit registered keys**, không wildcard/role grant |
| `node tools/harness/check-workflows.mjs` (`H1-09`) | Exit 0 — không có bước chạy runtime test |
| `node tools/harness/traceability.mjs --release S1 --require-complete` (`H1-08`) | Exit 0 — **123/123 ID S1** (112 full + 11 slice, 0 thiếu, 578 file quét) |
| `node tools/harness/audit-s1-completeness.mjs` (WP-09), 08/12 | Exit 0 — **115 route wired, 5 blocked, 534 file `src/`**; snapshot trước amendment §9.4 |
| Cùng script, 09/12 | Exit 0 — **120 route wired, 0 blocked, 539 file `src/`, 0 problem**; chỉ xác minh route/stub/artifact, không xác minh hợp đồng nghiệp vụ `SEQ-03` |

## 4. Amendment UX và remediation trước WP-10

`plans/ERP-DECISIONS.md` §9.4 cho phép code `UX-01..05` và WP-10 **sau khi toàn S1 code complete**; human formative/summative vẫn `not_run`/`pending_before_production`. Năm route đã nối các page thực, nhưng audit tĩnh chỉ tìm route string, stub và artifact. Rà source theo wireframe §7 và `ERP-FUNCTION-CATALOG.md` phát hiện khoảng trống bắt buộc:

| ID | Khoảng trống cần xử lý trong WP-09 |
|---|---|
| UX-01 / SAL-02 | `NewSalesOrderPage.tsx`: form một item, thiếu nhiều line/UOM/delivery date/dimensions, tổng cộng và Save/Submit riêng; chưa hiện credit/stock/price warning và giữ draft khi đổi company. |
| UX-02 / PUR-04 | Đã có [actual UOM/preview](S1-WP09-RECEIPT-UOM.md), [PO source lines](S1-WP09-PURCHASE-LINES.md), [receipt nhiều dòng nguyên tử/replay/warehouse ABAC](S1-WP09-ATOMIC-RECEIPTS.md). Còn service acceptance và nghiệm thu SQL/runtime/browser; chưa coi UX-02/PUR-04 được accepted. |
| UX-03 / PUR-05 | Đã chọn PO line/receipt, kiểm nguồn AP theo scope/supplier/currency/net amount tại server và giữ retry intent. Còn phân bổ AP invoice nhiều dòng, downstream match/hold→post/payment và variance reason/evidence đầy đủ cho reviewer; chưa nghiệm thu runtime. |
| UX-04 / WFL-01 | `ApprovalInboxPage.tsx`: thiếu deadline, beneficiary/impact, snapshot chi tiết và luồng step-up khi policy yêu cầu. |
| UX-05 / FIN-07 | `TrialBalancePage.tsx`: thiếu period/as-of filter, scoped async export; drill-down chỉ tới danh sách journals thay vì account → journal → source/attachments theo cutoff/ACL. |

Vì `SEQ-03` yêu cầu UI/API/schema của mọi ID trong scope hoàn chỉnh, **rút lại claim `code_complete=true`** và giữ `runtime_tests_allowed=false` tới khi sửa các khoảng trống, đối chiếu contracts và kiểm toán lại toàn S1. Static route pass không phải capability acceptance. Sau code complete mới chạy WP-10 theo dependency: focused runtime suite, PostgreSQL migrations/RLS/posting, UI/a11y, synthetic diverse fixtures, load/HA/DR; G1/G2/G6/G7 vẫn `not_run`.

Trước activation/phát hành vẫn cần human usability evidence thật, đối chiếu PDF gốc TT99/TT133 và statutory bindings TT58 (hiện fail-closed `LEGAL_BINDING_NOT_APPROVED`) có chuyên gia ký, sandbox/chứng thư/hợp đồng vendor, multi-AZ/DR/KMS và operational sign-off. Không giả lập evidence hoặc cấp quyền production.
