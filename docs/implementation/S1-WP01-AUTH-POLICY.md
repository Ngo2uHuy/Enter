# WP-01 — chính sách xác thực MFA/step-up và IdP backchannel logout

Ngày 08/12/2026, Asia/Saigon. Scope IAM-01 (cấu hình `iam.auth_policy.configure`, MFA/step-up verification, OIDC Back-Channel Logout 1.0), liên kết CFG-07/SOD-12, REQ-BIZ-01/03/04/05, ADR-015/016, D3/D7/D8. Không tác động kế toán/posting, không tạo user/role/grant/session thật và chưa chạy runtime verification theo SEQ-01.

## Quyết định trước implementation

- `identity.auth_policy` và `identity.auth_policy_revision` là bảng tenant-shared có `FORCE RLS`. Guardrail bắt buộc cố định `require_mfa_admin_finance = true` (kiểm cả ở Core và DB CHECK; tenant không thể tắt). Các tham số cho phép trong guardrail: `require_mfa_all_users` (mặc định `false`), `step_up_max_age_minutes` (1..30, mặc định 15), `session_idle_minutes` (5..240, mặc định 30), `session_absolute_hours` (1..24, mặc định 10, `idle <= absolute`).
- Maker/Checker (SOD-12): thay đổi chỉ siết chặt áp dụng ngay sau kiểm quyền `iam.auth_policy.configure` + step-up MFA; thay đổi nới lỏng bất kỳ tham số nào vào `pending_approval` chờ người độc lập (`≠ proposed_by`, có `iam.grant.approve_sensitive`) + step-up MFA duyệt. Trigger `iam_auth_policy_revision_guard` bảo vệ bất biến payload và tính độc lập của người duyệt.
- Trạng thái MFA/step-up được lưu trực tiếp trên `identity.auth_session` (`idp_sid`, `auth_time`, `mfa_verified`, `mfa_verified_at`, `revoked_reason`) với trigger `guard_auth_session` chỉ cho phép nâng cấp monotone (`mfa_verified` không hạ xuống `false`, `mfa_verified_at`/`auth_time` không lùi).
- `IStepUpVerifier` / `StepUpVerifier` kiểm trực tiếp `identity.auth_policy` và `identity.auth_session` hiện hành trong DB (không tin cookie claim cũ), từ chối fail-closed bằng `403 iam.mfa.required` hoặc `403 iam.step_up.required`.
- BFF cung cấp `GET /bff/step-up?returnUrl=...` (local path validated) phát OIDC challenge với `acr_values` và `max_age=0`, nâng cấp phiên hiện tại qua `ISessionRegistry.RecordStepUpAsync` và ghi `identity.auth_security_event ('step_up_verified')`.
- IdP Back-Channel Logout 1.0 tại `POST /bff/backchannel-logout`: `BackchannelLogoutValidator` xác thực chữ ký JWKS, `iss`, `aud`, `exp`, yêu cầu `events["http://schemas.openid.net/event/backchannel-logout"]`, `jti`, ít nhất `sid` hoặc `sub`, và **cấm `nonce`**. `identity.backchannel_logout_jti` (control-plane, FORCE RLS) chặn replay JTI; thu hồi tức thì mọi `auth_session` khớp trong cell và ghi `identity.auth_security_event ('idp_backchannel_logout')`.

## HTTP contract và Code đã bổ sung

- Tenant-admin (`/api/v1/tenants/{tenantId}/iam/auth-policy`): `GET` (`iam.session.view` hoặc `iam.auth_policy.configure`), `GET /changes` (keyset `beforeRevision`, max 100), `PUT` (`If-Match` + `Idempotency-Key`, `iam.auth_policy.configure` + step-up), `POST /changes/{changeId}/approve` (`If-Match` + `Idempotency-Key`, `iam.grant.approve_sensitive` + step-up).
- BFF: `GET /bff/step-up`, `POST /bff/backchannel-logout` (loại khỏi browser CSRF check, chỉ nhận `application/x-www-form-urlencoded` `<= 16384` bytes).
- Backend: `IamPermissions.AuthPolicyConfigure`, V0008 (38 explicit keys), V0012 (12 migrations / 45 tables), `AuthPolicyContracts`/`StepUpVerifier`/`AuthPolicyAdministration` (Core), `AuthPolicyStore`/`SessionRegistry` (Infrastructure), `BackchannelLogoutValidator`/`BffAuthentication`/`SessionEndpoints` (API).
- Deferred policy suite: `tests/Erp.Configuration.Checks/AuthPolicyChecks.cs` (guardrail MFA admin, bounds, thiếu/hết hạn step-up, siết chặt hiệu lực ngay, nới lỏng pending approval, chặn tự duyệt, duyệt độc lập).
- Web: tích hợp tab `Chính sách xác thực` (`AuthPolicyPanel`) và nút `Xác thực lại MFA (Step-up)` vào `iam/sessions` (`SessionsPage`), hỗ trợ `DirtyGuard`, `If-Match`, `Idempotency-Key` và unknown-outcome retry. UX-01..05 vẫn chờ human formative G0-ux.

## Bằng chứng kiểm tra tĩnh ngày 08/12/2026

| Check | Kết quả |
|---|---|
| `dotnet build src/backend/Erp.slnx -c Release --no-restore` | Exit 0, 6 project, 0 warning/error |
| Compile `tests/Erp.Configuration.Checks` Release | Exit 0, 0 warning/error; chỉ compile, không chạy Main/assertions |
| `dotnet format --verify-no-changes` (solution & suite) | Cả hai exit 0 |
| Web `tsc --noEmit`, `eslint`, `vite build` | Đều exit 0; `SessionsPage` gzip 3,96 KB, entry gzip 215,79 KB; Vite còn cảnh báo chunk >500 KB |
| `check-permission-seed.mjs` | Exit 0, 38 explicit registered keys; chỉ metadata, không tạo user/role/grant |
| `check-migrations.mjs` | Exit 0, 12 migration/45 bảng/0 lỗi; Squawk skipped, chưa PostgreSQL parse/apply |
| `check-workflows.mjs` | Exit 0, không có bước runtime test |
| `traceability.mjs --release S1` | Exit 0, 24/123 ID có code/schema reference (201 file quét), 99 thiếu; không phải capability accepted |

## Phần còn lại

- Runtime verification tại WP-10 với Keycloak thật (JWKS/OIDC Back-Channel Logout 1.0, `acr_values`/`max_age=0` step-up handshake, JTI replay, RLS/triggers/race condition, dọn dẹp retention `backchannel_logout_jti` và `auth_security_event`).
- Tiếp tục WP-01: FND-01..06 (provisioning/owner bootstrap, legal entity, org units, warehouses, entitlements), lát S1 IAM-04/05/06 & GRC-02, và các phần config/masters còn lại. Giữ S1 112 full + 11 slices, `code_complete=false`, `runtime_tests_allowed=false`, `production_authorized=false`.
