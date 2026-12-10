# WP-06..08 S1 Completion & WP-09 Static Audit (GRC-09, INT-01, OPS-02/03/04/06/08, UXD-01..05/08..12)

Ngày 08/12/2026, Asia/Saigon. Scope: hoàn tất 17 ID còn lại của release S1 gồm bảo vệ dữ liệu cá nhân (`GRC-09`), import/export template & dry-run (`INT-01`, cùng UI outbox `INT-04`), vận hành nền tảng (`OPS-01..06/08`) và nền tảng trải nghiệm/workspace (`UXD-01..05`, `UXD-08..12`), đồng thời rà soát tĩnh WP-09 cho đủ **123/123 ID mục tiêu S1**.

**Ràng buộc giữ nguyên:** 5 màn hình `UX-01..05` (`/sales/orders/new`, `/purchasing/receipts/new`, `/payables/invoices/:invoiceId/matching`, `/approvals/inbox`, `/finance/trial-balance`) vẫn đang ở trạng thái `blockedBy: 'G0-ux'` chờ bằng chứng human formative theo `ERP-DECISIONS.md` §9.3; vì vậy `code_complete=false`, `runtime_tests_allowed=false`, `production_authorized=false`, và chưa chạy runtime verification WP-10 theo `SEQ-01`.

## Quyết định trước implementation

- **GRC-09 (`governance.privacy_consent`, `privacy_dsr`, `privacy_breach`, `privacy_dpa`)**: tenant-scoped có `FORCE RLS` (`platform.tenant_visible`). Consent lưu SHA-256 bằng chứng tại thời điểm đồng ý/rút lại; DSR luôn ép `preserves_statutory_finance = true` (DB CHECK + Core) để việc ẩn danh/xóa PII không phá lịch sử kế toán bắt buộc lưu trữ, kèm SLA và duyệt độc lập (`approved_by ≠ created_by`); vi phạm dữ liệu có mốc thông báo 72 giờ và tách người duyệt.
- **INT-01 & INT-04 (`integration.import_job`, `integration.outbox`)**: tenant-scoped có `FORCE RLS`. `DryRunAsync` lưu `source_sha256`, số dòng hợp lệ/lỗi và `errors_json` mà không ghi dữ liệu nghiệp vụ; `CommitAsync` chặn cứng (`int.import.has_errors`) khi `error_rows > 0` hoặc chưa qua `dry_run_ok`. UI quản trị `integration/imports` và `integration/outbox`.
- **OPS-01..06/08 (`platform.ops_alert_rule`, `ops_backup_restore`, `ops_quota_policy`, `ops_failover_drill`, `ops_security_evidence`)**: tenant-scoped có `FORCE RLS`. `OPS-03` tách hai người cho đề xuất và duyệt khôi phục PITR kèm checksum SHA-256 (`approved_by ≠ requested_by`, `executed_by ≠ requested_by`). `OPS-04` lưu chính sách RPM/burst/concurrency bảo vệ đa tenant. `OPS-06` (lát S1) ghi nhận diễn tập/failover HA đồng bộ đa AZ & DR khác vùng với `fencing_token` và duyệt độc lập. `OPS-08` quản lý bằng chứng SAST/SCA/secret/SBOM và ngoại lệ có thời hạn tối đa 30 ngày được duyệt độc lập.
- **UXD-01..05/08..12 (`platform.ux_workspace_preference`, `@erp/design-system/uxd/UxdFoundation`)**: `UXD-03`/`UXD-12` lọc toàn bộ danh sách tác vụ và bước onboarding theo quyền hiện hành (không lộ route/đếm ngoài quyền), lưu tùy chọn density/pinned/onboarding cá nhân hóa theo `(tenant, company, user)` có `FORCE RLS`. `DocumentFrame` (`UXD-05`), `ResponsiveTaskBar` (`UXD-08`), `recordUiTelemetry` hữu hạn không PII (`UXD-11`) và registry `uxdFoundationRegistry` chuẩn hóa liên kết cho toàn bộ `UXD-01/02/04/05/08/09/10/11`.

## Code, UI và Deferred Policy Checks

- Migration: `V0030__privacy_import_ops_uxd.sql` (11 bảng mới, `FORCE RLS`), `V0008__permission_registry.sql` (**485 explicit registered keys**, +44 key, không wildcard/role grant).
- Backend: `OperationsPermissions`, `OperationsPermissionModule`, `OperationsContracts`, `IOperationsStore`, `PrivacyGovernanceService*`, `DataImportAndOutboxService`, `PlatformBackupAndQuotaService`, `PlatformResilienceAndSecurityService`, `WorkspaceAndOnboardingService`, `OperationsStore*`, `TenantOperationsEndpoints`, `TenantOpsEndpoints`, `CompanyWorkspaceEndpoints`.
- Deferred suite: `tests/Erp.Configuration.Checks/OperationsPolicyChecks.cs` & `OperationsStoreStub.cs` nối vào `Program.cs` (chỉ compile).
- Web: 12 route lazy-loaded mới cho `workspace`, `workspace/onboarding`, `governance/privacy`, `integration/imports`, `integration/outbox` và 7 route `operations/*`, kèm `UxdFoundation.tsx` trong `@erp/design-system` và i18n `vi`/`en`. Toàn bộ route S1 đã có màn hình thực trừ đúng 5 route `UX-01..05` đang chờ `G0-ux`.

## Bằng chứng kiểm tra tĩnh ngày 08/12/2026

| Check | Kết quả |
|---|---|
| `dotnet build src/backend/Erp.slnx -c Release --no-restore` | Exit 0, 6 project, 0 warning/error |
| Compile `tests/Erp.Configuration.Checks` Release | Exit 0, 0 warning/error; chỉ compile, không chạy assertions |
| `dotnet format --verify-no-changes` (solution & suite) | Cả hai exit 0 |
| Web `tsc --noEmit`, `eslint`, `vite build` | Đều exit 0; built 1,01s; entry gzip 243,47 KB; Vite còn cảnh báo chunk >500 KB |
| `check-permission-seed.mjs` | Exit 0, 485 explicit registered keys |
| `check-migrations.mjs` | Exit 0, 30 migration/157 bảng/0 lỗi; Squawk skipped |
| `check-workflows.mjs` | Exit 0, không có bước runtime test |
| `traceability.mjs --release S1 --require-complete` | Exit 0, **123/123 ID mục tiêu S1** (112 full + 11 slice, 0 thiếu, 575 file quét); không phải capability accepted |

## Điều kiện mở mốc tiếp theo (WP-09 hoàn tất & WP-10)

1. Thu bằng chứng human formative thật cho 5 task `UX-01..05` tại `spikes/p0-formative/evidence/human-*.json` và xử lý finding blocking (`G0-ux`).
2. Triển khai 5 màn hình `UX-01..05` (`/sales/orders/new`, `/purchasing/receipts/new`, `/payables/invoices/:invoiceId/matching`, `/approvals/inbox`, `/finance/trial-balance`) rồi chốt `code_complete=true`.
3. Mở **WP-10** chạy toàn bộ runtime verification tập trung (SQL/RLS/triggers/posting/partitioning/Keycloak/worker/UI/a11y/load/HA/DR) cùng xác minh pháp lý TT99/TT133/TT58 và sandbox nhà cung cấp trước khi xét phát hành.
