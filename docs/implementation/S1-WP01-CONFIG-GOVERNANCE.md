# WP-01 — bản chụp chính sách và quản trị tham chiếu bí mật (CFG-11, CFG-13)

Ngày 08/12/2026, Asia/Saigon. Scope: `CFG-11` (bản chụp chính sách cấu hình bất biến và di trú chứng từ đang xử lý `draft`/`submitted`), `CFG-13` (metadata tham chiếu bí mật trong Vault/KMS/HSM, xoay vòng, thu hồi và break-glass reveal có step-up tối đa 15 phút theo D8/SOD-13), hoàn thiện nốt nhóm quyền `CFG-03` (`cfg.schema.validate`, `cfg.merge_policy.view`). Không tác động bút toán kế toán, không lưu plaintext secret trong DB/log/UI và chưa chạy runtime verification theo SEQ-01.

## Quyết định trước implementation

- **CFG-11 (`configuration.policy_snapshot`, `configuration.inflight_migration`)**: company-scoped, `FORCE RLS` (`company_visible`). Chụp toàn bộ giá trị hiệu lực của `ConfigCatalog` kèm SHA-256 checksum bất biến (chỉ `GRANT SELECT, INSERT`, không `UPDATE`/`DELETE`). Migrate in-flight yêu cầu `cfg.snapshot.migrate_inflight`, **chặn tuyệt đối chứng từ `posted`** cả ở Core (`cfg.snapshot.posted_immutable`) lẫn DB CHECK (`document_state IN ('draft', 'submitted')`).
- **CFG-13 (`configuration.secret_reference`, `configuration.secret_access_event`)**: tenant-shared, `FORCE RLS`. Chỉ lưu metadata và Vault URI (`^(vault|kms|hsm|env)://[A-Za-z0-9._:/-]+$`), chặn tuyệt đối plaintext secret/token nhập vào DB; hỗ trợ xoay vòng tăng `key_version` và thu hồi (`If-Match`, `Idempotency-Key`). Break-glass reveal yêu cầu quyền riêng `cfg.secret.reveal` + **Step-up MFA** + `ticketRef` + `reason` + thời hạn `1..15` phút (`D8`), ghi append-only `secret_access_event` và audit `CFG-13`.

## Code, UI và Deferred Policy Checks

- Migration: `V0015__config_snapshots_and_secrets.sql` (4 bảng, FORCE RLS), `V0008__permission_registry.sql` (73 explicit keys).
- Backend: `ConfigPermissions`, `ConfigGovernanceContracts`, `ConfigSnapshotAdministration`, `SecretReferenceAdministration` (Core); `ConfigGovernanceStore` (Infrastructure); `ConfigGovernanceEndpoints` (API).
- Deferred suite: `tests/Erp.Configuration.Checks/ConfigGovernanceChecks.cs` (chụp snapshot, chặn migrate `posted`, migrate `draft`, chặn plaintext URI, xoay vòng tăng `key_version`, chặn lease > 15 phút và yêu cầu step-up khi break-glass reveal).
- Web: `PolicySnapshotsPage` (`configuration/snapshots`), `SecretReferencesPage` (`configuration/secrets`) và nối trọn toàn bộ 7 route `configuration/*` trong `router.tsx` (không còn route placeholder nào trong WP-01 cho FND/IAM/GRC-02/CFG). UX-01..05 vẫn chờ human formative G0-ux.

## Bằng chứng kiểm tra tĩnh ngày 08/12/2026

| Check | Kết quả |
|---|---|
| `dotnet build src/backend/Erp.slnx -c Release --no-restore` | Exit 0, 6 project, 0 warning/error |
| Compile `tests/Erp.Configuration.Checks` Release | Exit 0, 0 warning/error; chỉ compile, không chạy Main/assertions |
| `dotnet format --verify-no-changes` (solution & suite) | Cả hai exit 0 |
| Web `tsc --noEmit`, `eslint`, `vite build` | Đều exit 0; `PolicySnapshotsPage` gzip 0,76 KB, `SecretReferencesPage` gzip 1,97 KB, entry gzip 219,08 KB; Vite còn cảnh báo chunk >500 KB |
| `check-permission-seed.mjs` | Exit 0, 73 explicit registered keys; chỉ metadata, không tạo user/role/grant |
| `check-migrations.mjs` | Exit 0, 15 migration/60 bảng/0 lỗi; Squawk skipped, chưa PostgreSQL parse/apply |
| `check-workflows.mjs` | Exit 0, không có bước runtime test |
| `traceability.mjs --release S1` | Exit 0, 31/123 ID có code/schema reference (247 file quét), 92 thiếu; không phải capability accepted |

## Phần còn lại

- WP-01 nền tảng (`FND-01..06`, `IAM-01..06`, `GRC-02` lát S1, `CFG-01/02/03/07/08/11/13`) đã hoàn tất giai đoạn coding tĩnh (`implemented_tests_pending`). Runtime verification (SQL/RLS/triggers/Keycloak/UI/a11y) giữ nguyên tại WP-10 sau toàn S1 code complete.
- Chuyển sang **WP-02**: Master data (`MDM-01..06`, `MDM-08` lát S1), fiscal calendar, ledger, CoA, tax codes, exchange rates và hoàn thiện outbox/jobs/workflow nền. Giữ S1 112 full + 11 slices, `code_complete=false`, `runtime_tests_allowed=false`, `production_authorized=false`.
