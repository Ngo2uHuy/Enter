# WP-01 — quản lý membership và grant UI

Scope IAM-02/03, nền IAM-06; REQ-BIZ-01/03/04/05, ADR-015/016, BP-13. Chỉ tenant-admin context đã xác minh; không khóa global IdP user, không tạo hay gửi email/invitation, không posting hoặc cấp quyền production.

`iam.user.suspend` khóa membership trong tenant, `iam.membership.end` kết thúc membership. Hai quyền riêng, cần `iam.user.view` để review; không tự khóa/kết thúc membership của caller. Lock/end yêu cầu If-Match + reason + Idempotency-Key. Policy gate cùng IAM serialize với role/grant changes; revoke mọi active/pending grant trước đổi membership, audit/outbox cùng transaction. Per-grant lưu revoked_by/at/reason để bulk event vẫn truy được từng thay đổi. Global user state và membership state là hai trường riêng; user bị khóa toàn cục không nhận grant mới. Không có shortcut unlock/reactivate làm sống lại grant cũ; recovery/invitation mới vẫn là workstream tiếp theo, không giả lập đã xong IAM-02.

UI/route: `iam/users` (member list/name/state/user-state/effectivity → lock/end review); `iam/grants` (grant list → member/role/policy/scope/dates/reason → propose → independent approve/revoke). Không dùng route IAM-04 B/O cho grant T/C. Tenant name hiển thị cả page và dialog; company grant hiện code/name, tenant grant phải chọn rõ phạm vi rộng. Lists/candidate lookups keyset50/max100 có pager, không tải toàn bộ tenant. Actor không thấy nút tự gán/tự duyệt; server vẫn kiểm. Chỉ một primary action/vùng, neutral tokens, responsive labels, keyboard/dirty/error/conflict/unknown outcome giữ cùng intent key. UX-01..05 vẫn bị gate human formative.

Query IDs: Q-IAM-05 member PK/version + set-based revoke theo `(tenant_id,membership_id,state)`; Q-IAM-06 grant page UUID cursor + scope metadata; Q-IAM-07 member/role pickers dùng existing keyset queries. Không network call trong transaction, không unbounded grant-ID collection; bulk revoke trả count, từng row có actor/time/reason. Các budget/index là thiết kế, chưa benchmark.

Regression chuẩn bị: stale member version, self lock/end, global locked user, lock/end atomic revoke, rollback khi state update lỗi, replay không audit/event lặp, different tenants, grant create/approve cạnh membership end, immutable revocation metadata, old grants không được restore. Chỉ compile/static trong coding; assertions/SQL/HTTP/UX thực thi tại WP-10 sau toàn S1 code complete.

## Implementation ngày 08/12/2026

- Core/store/API đã có member detail, lock/end, membership version precondition và bulk revoke active/pending grants trước đổi state. Membership audit mang `IAM-02`; role/grant vẫn `IAM-03`. V0009 thêm actor/time/reason cho membership reduction và từng revoked grant; chưa apply migration.
- Grant proposal bind cả membership version và role policy version. Grant projection join tên member/role/company và revocation provenance trong query phân trang, không N+1. Display labels không tham gia authority checksum. Emergency revoke không recheck checksum legacy sau ghi state; approval vẫn kiểm integrity.
- `MembersPage` tại `iam/users`: hiển thị riêng membership/global user state, scope, identity và effectivity; lock chỉ active, end active/invited/locked, không có self-action. Không có invitation hoặc global user lock.
- `GrantsPage` tại `iam/grants`: gán/duyệt/thu hồi, pickers keyset, company hiện tại mặc định và tenant-wide chọn rõ; reason, dates, phiên bản và người nhận hiển thị trước xác nhận. Pending grant có role policy cũ bị chặn duyệt, không tự thay policy. Cursor trang chính là UUID đã sanitize trên URL, giữ pagination qua Back/Forward. Ngày theo locale; input theo múi giờ thiết bị và gửi UTC.
- Shared navigation guard chặn SPA links/Back/Forward/đổi company khi form pending hoặc unknown; dirty chưa gửi có discard/stay. Config key switch cũng giữ hard lock. Cache company cũ chỉ bị dọn sau navigation commit, không xóa khi guard còn chặn hoặc do StrictMode replay. Các mutation giữ payload/Idempotency-Key khi unknown, khóa chỉnh sửa/đóng dialog; retry không bị chặn do thời gian hiện tại hoặc company picker refresh.
- UI dùng neutral tokens, một màu nhấn, bản dịch vi/en, selected/empty/loading/error/conflict states và dialog xác nhận giảm quyền. Đây là code review/static evidence, chưa phải visual/a11y/usability pass.

## Bằng chứng kiểm tra tĩnh

| Check | Kết quả |
|---|---|
| `dotnet build src/backend/Erp.slnx -c Release --no-restore` | Exit0, 6 project, 0 warning/error |
| Build `tests/Erp.Configuration.Checks` Release | Exit0, 0 warning/error; chỉ compile, không chạy Main/assertions |
| `dotnet format --verify-no-changes --no-restore` cho solution và suite | Cả hai exit0 |
| Web `npm.cmd run typecheck`, `lint`, `build` sau tích hợp guard | Cả ba exit0. Entry gzip212,96KB; MembersPage gzip1,84KB, GrantsPage gzip3,40KB. Vite còn cảnh báo minified chunk >500KB |
| `check-permission-seed.mjs` | Exit0, 34 explicit keys; chỉ seed metadata, không tạo user/role/grant |
| `check-migrations.mjs` | Exit0, 9 migration/36 bảng/0 lỗi; Squawk skipped, không PostgreSQL parse/apply |
| `check-workflows.mjs` | Exit0, không runtime-test step |
| `traceability.mjs --release S1` | Exit0, 24/123 ID có code/schema reference, 99 thiếu; không phải capability accepted |

Deferred regressions đã bổ sung cho membership version, global locked user, self lock/end, revoke-before-state, pending grant reduction, audit attribution `IAM-02/03` và replay không lặp audit/outbox. Legacy checksum revoke case đã có được giữ lại. Fake store không chứng minh SQL atomicity/RLS/trigger/concurrency.

## Phần còn lại

Cập nhật tiếp theo: [IAM-01 session registry và UI](S1-WP01-SESSIONS.md) đã code phần registry/expiry/list/revoke/logout; chưa hoàn tất MFA/step-up hoặc nghiệm thu IAM-01. Evidence tích hợp mới nhất nằm tại tài liệu đó (36 key/10 migration).

Provisioning/owner bootstrap, invitation một lần/expiry/đúng người nhận, acceptance/recovery, IAM-01 session/MFA/step-up, ABAC/field masking và đầy đủ SoD/GRC vẫn còn trong WP-01/S1. Không mở lại membership/grant cũ bằng shortcut. Thông báo qua outbox chưa có runtime delivery/invalidation evidence.

Reload/đóng tab dùng native `beforeunload`; trình duyệt vẫn cho người dùng quyết định rời trang. Retry intent hiện được giữ trong form đang sống, chưa có durable reconciliation qua đóng cưỡng bức/reload; phần này còn phải hoàn thiện trong S1. Guard điều hướng, SQL rollback/race/RLS và UI/keyboard/mobile cần kiểm chứng thật tại WP-10. Không chạy sản phẩm, assertions, SQL apply hoặc browser trong lượt này; không có benchmark/gate pass.

Giữ toàn S1 112 full +11 slices; `code_complete=false`, `runtime_tests_allowed=false`, `production_authorized=false`. UX-01..05 chờ human formative. Không tác động kế toán, không commit/push/deploy, không tạo identity hay quyền thực tế.
