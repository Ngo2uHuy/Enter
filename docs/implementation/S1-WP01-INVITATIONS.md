# WP-01 — lời mời thành viên, chấp nhận lời mời và khôi phục sạch

Ngày 08/12/2026, Asia/Saigon. Scope IAM-02 (mời user, kích hoạt/chấp nhận lời mời một lần có expiry và ràng buộc người nhận, khôi phục membership sạch không làm sống lại grant cũ), liên kết IAM-03/IAM-06 (kiểm SoD & SOD-15 cho vai trò ban đầu), FND-05 (`membership_directory`), REQ-BIZ-01/03/04/05, ADR-015/016, BP-13. Không tác động kế toán/posting, không tạo user/role/grant thật và chưa chạy runtime verification theo SEQ-01.

## Quyết định trước implementation

- `identity.invitation` là bảng tenant-shared có FORCE RLS (`tenant_id`), chỉ lưu SHA-256 `token_hash` (64 hex); **không lưu plaintext token** trong DB, audit log, outbox hay idempotency record. Plaintext token 256-bit chỉ trả một lần lúc `POST /iam/invitations` tạo mới; replay cùng `Idempotency-Key` trả metadata với `token = null`.
- `identity.invitation_directory` là bảng control-plane tối thiểu (`token_hash → tenant_id, invitation_id, cell_id, expires_at, state`) có FORCE RLS, không chứa email/role/PII, phục vụ tra cứu tenant tại `/bff/invitations/preview` và `/bff/invitations/accept` trước khi mở transaction tenant dưới FORCE RLS và `identity.policy_lock`.
- Ràng buộc người nhận: OIDC BFF bổ sung scope `email`, chỉ nhận `email` khi `email_verified = true`. Chấp nhận lời mời yêu cầu tài khoản `active`, `email_verified = true` khớp `recipient_email`, khớp `target_user_id` (khi mời khôi phục) và `accepted_by ≠ invited_by`. Preview không khớp người nhận trả `404` theo disclosure policy.
- Thời hạn lời mời 1..168 giờ (mặc định 72 giờ); partial unique index `(tenant_id, recipient_email) WHERE status = 'pending'` chặn tạo lời mời trùng đang chờ (admin thu hồi lời mời cũ/hết hạn trước khi mời lại). Trigger `iam_invitation_guard` khóa bất biến payload và trạng thái terminal `accepted`/`revoked`.
- Vai trò ban đầu & SOD-15: đính kèm `initialRoleId` yêu cầu thêm `iam.grant.assign` + `iam.grant.view`, kiểm `role.policy_version`, `company` active và SoD grant-time. Khi chấp nhận: role không nhạy cảm tạo grant `active`; role nhạy cảm tạo grant `pending_approval` (`granted_by = invited_by`) để người độc lập duyệt qua IAM-03 (SOD-15). Nếu `policy_version`/company/SoD đổi giữa lúc mời và chấp nhận, hệ thống vẫn kích hoạt membership sạch và bỏ qua tự gán (`skipped_policy_changed` / `skipped_company_inactive` / `skipped_sod_conflict`).
- Khôi phục membership sạch: trigger `identity.guard_membership_state()` chỉ cho phép `locked`/`ended` → `active` khi `last_invitation_id` khớp bản ghi `identity.invitation` đã `accepted` cho đúng `(tenant_id, user_id, membership_id)`. `iam_grant_guard` (V0007) vẫn chặn `revoked` → `active`, bảo đảm grant cũ không tự sống lại. `identity.membership_directory` bật FORCE RLS và đồng bộ `active`/`ended`.

## HTTP contract và Query IDs

- Tenant-admin (`/api/v1/tenants/{tenantId}/iam/invitations`, tenant scope): `GET /invitations?afterId=<uuid>&limit=50` (`iam.user.view`), `GET /invitations/{id}`, `POST /invitations` (`iam.user.invite` + `iam.user.view`, thêm `iam.grant.assign` + `iam.grant.view` khi có `initialRoleId`, `Idempotency-Key` → `201` `{invitation, token, acceptPath}`), `POST /invitations/{id}/revoke` (`If-Match` + `Idempotency-Key` → `200`).
- BFF authenticated (`/bff/invitations`, đăng nhập OIDC + CSRF, không cần membership tenant trước đó): `POST /bff/invitations/preview` và `POST /bff/invitations/accept`.
- Query IDs (thiết kế, chưa benchmark): `Q-IAM-11` list keyset `(tenant_id, id)` 50/max100; `Q-IAM-12` PK lookup `invitation_directory(token_hash)` + `invitation(tenant_id, id)`; `Q-IAM-13` duplicate pending check theo partial unique index `(tenant_id, recipient_email) WHERE status = 'pending'`.

## Code và UI đã bổ sung

- Backend: `IamPermissions.UserInvite` (`iam.user.invite`), V0008 (37 explicit keys), V0011 (`user_account.email`, `membership.last_invitation_id`, `invitation`, `invitation_directory`, FORCE RLS + triggers), `InvitationContracts`/`InvitationIntegrity`/`InvitationAdministration`/`InvitationAcceptance` (Core), `InvitationStore`/`InvitationAcceptanceStore` (Infrastructure), `InvitationEndpoints` & `BffAuthentication` OIDC `email` scope (API).
- Deferred policy suite: `tests/Erp.Configuration.Checks/InvitationPolicyChecks.cs` (token hash/replay/duplicate/expiry/self-invite/recovery mismatch/SOD-15 pending approval/policy-changed skip/clean recovery); chỉ compile, chưa chạy runtime.
- Web: nâng cấp `iam/users` (`MembersPage`) thành hai tab Thành viên / Lời mời với nút **Mời người dùng**, **Mời khôi phục** cho member `locked`/`ended`, dialog liên kết dùng một lần (`OneTimeLinkDialog`), thu hồi lời mời (`RevokeInvitationDialog`), giữ `DirtyGuard` và unknown-outcome retry; thêm route `/invitations/accept` (`AcceptInvitationPage`) tự xóa `?token=` khỏi URL lịch sử trình duyệt sau khi đọc. UX-01..05 vẫn bị chặn chờ human formative G0-ux.

## Bằng chứng kiểm tra tĩnh ngày 08/12/2026

| Check | Kết quả |
|---|---|
| `dotnet build src/backend/Erp.slnx -c Release --no-restore` | Exit 0, 6 project, 0 warning/error |
| Compile `tests/Erp.Configuration.Checks` Release | Exit 0, 0 warning/error; chỉ compile, không chạy Main/assertions |
| `dotnet format --verify-no-changes` (solution & suite) | Cả hai exit 0 |
| Web `tsc --noEmit`, `eslint`, `vite build` | Đều exit 0; `AcceptInvitationPage` gzip 1,46 KB, `MembersPage` gzip 4,30 KB, entry gzip 215,13 KB; Vite còn cảnh báo chunk >500 KB |
| `check-permission-seed.mjs` | Exit 0, 37 explicit registered keys; chỉ metadata, không tạo user/role/grant |
| `check-migrations.mjs` | Exit 0, 11 migration/41 bảng/0 lỗi; Squawk skipped, chưa PostgreSQL parse/apply |
| `check-workflows.mjs` | Exit 0, không có bước runtime test |
| `traceability.mjs --release S1` | Exit 0, 24/123 ID có code/schema reference (193 file quét), 99 thiếu; không phải capability accepted |

## Phần còn lại

- Gửi email/thông báo lời mời thực tế qua outbox worker/provider adapter (hiện outbox ghi sự kiện `iam.invitation_changed`, admin sao chép liên kết một lần).
- Kiểm chứng runtime SQL/RLS/trigger/race condition (accept đồng thời, accept vs revoke, recovery không mở lại grant cũ), OIDC `email_verified` thực với Keycloak và UI/a11y/mobile tại WP-10 sau toàn S1 code complete.
- Tiếp tục WP-01: IAM-01 MFA/step-up/auth-policy/IdP backchannel logout, FND-01..06 provisioning/legal entity/org unit/warehouse/entitlement, IAM-04/05/06 nâng cao và các phần config/masters còn lại. Giữ S1 112 full + 11 slices, `code_complete=false`, `runtime_tests_allowed=false`, `production_authorized=false`.
