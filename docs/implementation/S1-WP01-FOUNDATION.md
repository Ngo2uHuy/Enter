# WP-01 — nền tảng tổ chức, pháp nhân, cây tổ chức, kho và hạn mức (FND-01..06)

Ngày 08/12/2026, Asia/Saigon. Scope: toàn bộ 6 capability S1 của module FND (`FND-01`, `FND-02`, `FND-03`, `FND-04`, `FND-05`, `FND-06`), `REQ-ORG-01..05`, `REQ-BIZ-01/03/04/05`, `ADR-003`, `ADR-013`, `ADR-015`, `D9`. Không tác động bút toán kế toán; không tạo tenant/user/grant thật và chưa chạy runtime verification theo SEQ-01.

## Quyết định trước implementation

- **FND-01 (Tenant provisioning idempotent)**: `platform.tenant_provisioning_log` (control-plane, FORCE RLS cho principal `platform`) khóa theo `provisioning_key` (8..128 ký tự). Retry cùng `provisioning_key` trả đúng tenant đã tạo, không tạo tenant/database thứ hai. Route `/api/v1/platform/tenants*` tách biệt hẳn khỏi mọi role tenant, yêu cầu claim `erp_platform_role = PlatformOperator` (`D9`).
- **FND-02 (Group & Legal Entity)**: `platform.entity_group` và `platform.company` (tenant-shared, FORCE RLS). Đổi `functional_currency` hoặc `accounting_regime` (`TT99`/`TT133`/`TT58`) sau khi công ty đã có bút toán `posted` trong `finance.journal` bị chặn cứng cả ở Core lẫn DB trigger `platform.guard_company_posted()`. Mọi thay đổi thông tin pháp lý nhạy cảm đi qua `platform.company_change_request` (maker/checker: `approved_by ≠ proposed_by`, kiểm checksum và `If-Match`).
- **FND-03 (Org Unit Hierarchy)**: `platform.org_unit` (company-scoped, FORCE RLS `company_visible`) hỗ trợ `branch`/`site`/`department`/`cost_center` với ngày hiệu lực `effective_from`/`effective_to`. Chặn vòng lặp `parent_id` cả ở Core (`WouldCreateOrgCycleAsync`) lẫn DB trigger đệ quy `platform.guard_org_unit_cycle()` (giới hạn độ sâu 32). Không cấp quyền `DELETE` để bảo toàn lịch sử báo cáo đúng kỳ.
- **FND-04 (Warehouse & Location)**: `platform.warehouse` và `platform.warehouse_location` (company-scoped, FORCE RLS `company_visible`), composite FK `(tenant_id, company_id, org_unit_id)` bảo đảm không bao giờ gắn nhầm kho vào pháp nhân khác; mặc định `allow_negative_stock = false`. Sẵn sàng kết hợp phạm vi kho `IAM-04`.
- **FND-05 (Company Memberships)**: danh sách thành viên đang hoạt động có quyền hiệu lực trên công ty hiện tại (`/foundation/memberships`) bổ trợ cho context switcher đã xây ở `CompanySelector` và `MembershipResolver`.
- **FND-06 (Entitlements & Grace Policy)**: `platform.tenant_entitlement` bật FORCE RLS chỉ cho tenant `SELECT` và chỉ principal `platform` được `INSERT`/`UPDATE` (ADM không tự nâng entitlement). Quota kiểm tại ranh giới tạo mới (như tạo pháp nhân), tôn trọng trạng thái `grace` và không làm dở dang transaction đã tiếp nhận.

## Code, UI và Deferred Policy Checks

- Migration: `V0013__foundation_core.sql` (7 bảng/mở rộng, FORCE RLS, triggers `guard_company_posted` & `guard_org_unit_cycle`), `V0008__permission_registry.sql` (55 explicit keys, bổ sung 17 key `fnd.*`).
- Backend: `FoundationPermissions`, `FoundationContracts`, `FoundationStorePorts`, `TenantAdministration`, `LegalEntityAdministration`, `OrgUnitAdministration`, `WarehouseAdministration` (Core); `FoundationTenantStore`, `LegalEntityStore`, `OrgStructureStore` (Infrastructure); `FoundationEndpoints`, `FoundationCompanyEndpoints` (API).
- Deferred suite: `tests/Erp.Configuration.Checks/FoundationPolicyChecks.cs` (idempotent provisioning retry, khóa currency sau posting, maker/checker legal entity, quota company limit, chặn vòng lặp & ngày hiệu lực org unit, kiểm thuộc company cho warehouse).
- Web: 6 màn hình lazy-loaded cho cả 6 route FND trong `routeRegistry` (`TenantOverviewPage`, `EntitlementsPage`, `LegalEntitiesPage`, `OrgUnitsPage`, `WarehousesPage`, `CompanyMembershipsPage`), đầy đủ i18n vi/en, permission gate, `DirtyGuard` và `Idempotency-Key`. UX-01..05 vẫn chờ human formative G0-ux.

## Bằng chứng kiểm tra tĩnh ngày 08/12/2026

| Check | Kết quả |
|---|---|
| `dotnet build src/backend/Erp.slnx -c Release --no-restore` | Exit 0, 6 project, 0 warning/error |
| Compile `tests/Erp.Configuration.Checks` Release | Exit 0, 0 warning/error; chỉ compile, không chạy Main/assertions |
| `dotnet format --verify-no-changes` (solution & suite) | Cả hai exit 0 |
| Web `tsc --noEmit`, `eslint`, `vite build` | Đều exit 0; 6 màn hình FND gzip 0,87–1,87 KB, entry gzip 217,49 KB; Vite còn cảnh báo chunk >500 KB |
| `check-permission-seed.mjs` | Exit 0, 55 explicit registered keys; chỉ metadata, không tạo user/role/grant |
| `check-migrations.mjs` | Exit 0, 13 migration/52 bảng/0 lỗi; Squawk skipped, chưa PostgreSQL parse/apply |
| `check-workflows.mjs` | Exit 0, không có bước runtime test |
| `traceability.mjs --release S1` | Exit 0, 26/123 ID có code/schema reference (221 file quét), 97 thiếu; không phải capability accepted |

## Phần còn lại

- Runtime verification tại WP-10 cho SQL triggers (`guard_company_posted`, `guard_org_unit_cycle`), FORCE RLS platform/tenant/company isolation, idempotent provisioning race và UI/a11y/mobile.
- Tiếp tục WP-01: lát S1 `IAM-04` (ABAC scope theo chi nhánh/kho/own), `IAM-05` (field masking policy), `IAM-06` & `GRC-02` (SoD rule config & CB exceptions), `CFG-11`/`CFG-13` (snapshots/secrets), sau đó chuyển sang WP-02 (MDM-01..06/08, calendar, ledger, CoA). Giữ S1 112 full + 11 slices, `code_complete=false`, `runtime_tests_allowed=false`, `production_authorized=false`.
