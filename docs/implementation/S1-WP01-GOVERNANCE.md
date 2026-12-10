# WP-01 — lát S1 ABAC, che trường nhạy cảm, SoD và ngoại lệ CB (IAM-04/05/06, GRC-02)

Ngày 08/12/2026, Asia/Saigon. Scope lát S1: `IAM-04` (phạm vi dữ liệu chi nhánh/kho/own `B/O`), `IAM-05` (che trường nhạy cảm lương/TK ngân hàng/CCCD/MST cá nhân), `IAM-06` (quản trị 16 quy tắc `SOD-01..16` trong guardrail không tắt CC), `GRC-02` (đề xuất/duyệt độc lập/thu hồi ngoại lệ CB có hạn tối đa 90 ngày, cấm ngoại lệ CC). Không tác động kế toán/posting, không tạo user/role/grant thật và chưa chạy runtime verification theo SEQ-01.

## Quyết định trước implementation

- **IAM-04 (`identity.data_scope_grant`)**: bảng company-scoped có `FORCE RLS` (`company_visible`), composite FK tới `platform.org_unit` và `platform.warehouse` cùng `(tenant_id, company_id)`, chặn cấp trùng bằng partial unique index. `IAbacScopeEvaluator` (`AbacScopeEvaluator`) đã tích hợp vào `WarehouseAdministration.ListWarehousesAsync` để lọc đúng danh sách kho được cấp cho user kho A (không lộ kho B).
- **IAM-05 (`identity.field_masking_policy`)**: bảng tenant-shared có `FORCE RLS`, mặc định che `hr.salary.amount` (`full`), `party.bank.account_number` & `cas.account.number` (`last4`), `person.national_id` & `person.personal_tax_id` (`last4`). Không cho phép tắt che (`none`) hay gán wildcard key; giảm mức che (`full → last4`) yêu cầu `iam.field_policy.configure` + **Step-up MFA**. `IFieldMaskingService` cung cấp phép che deterministic dùng chung cho API/search/report/export.
- **IAM-06 (`identity.sod_rule_config`)**: danh mục chuẩn đủ 16 quy tắc `SOD-01..16` (`GovernanceCatalogs.BaselineSodRules`). Cả Core và DB CHECK (`sod_rule_cc_guard_ck`) khóa cứng 12 quy tắc CC không được tắt hoặc hạ xuống `warn`; tenant chỉ có thể siết quy tắc `CB` (`SOD-02/11/14/16`) lên `block` sau kiểm `iam.sod_rule.configure` + **Step-up MFA**.
- **GRC-02 (`identity.sod_exception`)**: bảng tenant-shared có `FORCE RLS` và trigger `iam_sod_exception_guard`. Cấm tuyệt đối tạo/duyệt ngoại lệ cho quy tắc `CC` (`sod_exception_cb_only_ck`); chỉ cho phép `CB` với thời hạn `1..90` ngày, bắt buộc ghi `compensating_control` + `reason`, duyệt bởi chủ rủi ro độc lập (`approved_by ≠ requested_by` và `≠ beneficiary`) kèm **Step-up MFA**.

## Code, UI và Deferred Policy Checks

- Migration: `V0014__iam_abac_masking_sod_grc.sql` (4 bảng, FORCE RLS, trigger `guard_sod_exception`), `V0008__permission_registry.sql` (64 explicit keys, bổ sung 9 key `iam.scope.*`, `iam.field_policy.*`, `iam.sod_rule.*`, `grc.sod_exception.*`).
- Backend: `GovernancePermissions`, `GovernanceContracts`, `GovernanceCatalogs`, `DataScopeAdministration`, `FieldMaskingAdministration`, `SodRuleAdministration`, `SodExceptionAdministration` (Core); `AbacScopeEvaluator`, `GovernanceStore` (Infrastructure); `GovernanceEndpoints` (API).
- Deferred suite: `tests/Erp.Configuration.Checks/GovernancePolicyChecks.cs` (masking deterministic/chặn tắt/step-up, đủ 16 quy tắc SOD, chặn tắt/hạ CC, siết CB, chặn ngoại lệ CC, chặn vượt 90 ngày, chặn tự duyệt, duyệt độc lập CB).
- Web: 4 màn hình lazy-loaded cho `iam/scopes`, `iam/field-policies`, `iam/sod-rules`, `governance/sod-exceptions`, đầy đủ i18n vi/en, permission gates, `DirtyGuard`, `If-Match` và `Idempotency-Key`. UX-01..05 vẫn chờ human formative G0-ux.

## Bằng chứng kiểm tra tĩnh ngày 08/12/2026

| Check | Kết quả |
|---|---|
| `dotnet build src/backend/Erp.slnx -c Release --no-restore` | Exit 0, 6 project, 0 warning/error |
| Compile `tests/Erp.Configuration.Checks` Release | Exit 0, 0 warning/error; chỉ compile, không chạy Main/assertions |
| `dotnet format --verify-no-changes` (solution & suite) | Cả hai exit 0 |
| Web `tsc --noEmit`, `eslint`, `vite build` | Đều exit 0; 4 màn hình Governance gzip 1,40–1,95 KB, entry gzip 218,63 KB; Vite còn cảnh báo chunk >500 KB |
| `check-permission-seed.mjs` | Exit 0, 64 explicit registered keys; chỉ metadata, không tạo user/role/grant |
| `check-migrations.mjs` | Exit 0, 14 migration/56 bảng/0 lỗi; Squawk skipped, chưa PostgreSQL parse/apply |
| `check-workflows.mjs` | Exit 0, không có bước runtime test |
| `traceability.mjs --release S1` | Exit 0, 29/123 ID có code/schema reference (238 file quét), 94 thiếu; không phải capability accepted |

## Phần còn lại

- Tích hợp `IAbacScopeEvaluator` và `IFieldMaskingService` vào toàn bộ query/export của các module WP-02..04 (`MDM`, `INV`, `SAL`, `PUR`, `AR`, `AP`, `CAS`, `TAX`).
- Hoàn thiện CFG-11/CFG-13 (snapshots/secrets) và chuyển sang WP-02 (`MDM-01..06/08`, fiscal calendar, ledger, CoA). Kiểm chứng runtime SQL/RLS/trigger/ABAC/masking/SoD tại WP-10 sau toàn S1 code complete. Giữ S1 112 full + 11 slices, `code_complete=false`, `runtime_tests_allowed=false`, `production_authorized=false`.
