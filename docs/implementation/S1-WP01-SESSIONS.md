# WP-01 — registry và quản trị session

Scope IAM-01 (một phần), REQ-ORG-03, REQ-BIZ-01/03/04/05, ARCH §3, ADR-016, permission matrix IAM-01, BP-13. Tenant/company scope giữ nguyên membership/placement server-side; không posting. S1 coding, chưa runtime verification; MFA/step-up/auth-policy configuration, IdP backchannel logout và quản trị các thiết bị global trước đây còn pending.

## Quyết định trước implementation

- `identity.auth_session` là control-plane theo cell: management UUID độc lập với secret 256-bit trong cookie bảo vệ bằng DataProtection. DB chỉ lưu SHA-256 secret, không cookie/token/raw UA/IP. Ràng buộc user issuer+subject, cell, immutable idle policy/absolute expiry; last_seen không đổi authority version. Đăng nhập OIDC mới thay mọi claim `erp_*` do IdP có thể trả về; cookie cũ thiếu registry phải đăng nhập lại. Không trust tenant/session ID do browser gửi để tạo scope.
- Cookie authentication tra registry mỗi protected request, user state và expiry fail-closed khi DB lỗi; unsafe request vẫn CSRF. Idle mặc định30 phút, absolute10 giờ, validate idle5..240 phút, absolute1..24 giờ và idle≤absolute. Policy được snapshot lúc issue; sliding cookie không kéo absolute DB. OIDC login/callback/signout không touch idle.
- `identity.session_tenant` là tenant binding có UUID riêng, FK session/user/cell và membership. Chỉ tạo/touch khi tenant/company resolution đã xác minh membership+placement+grant. Tenant lastSeen/idle deadline riêng, không lộ traffic tenant khác. Binding idle hết hạn hoặc revoked không sống lại; đăng nhập mới tạo session mới. Traffic B không kéo idle A. `/bff/session` chỉ kiểm tra hint, không tạo/touch binding và loại binding revoked/expired. Global logout ngăn mọi tenant của session đó; tenant revoke chỉ ngăn binding tenant hiện tại.
- Tenant admin đọc `iam.session.view`, revoke thêm `iam.session.revoke`. User xem/thu hồi binding remote của chính mình không cần quyền admin; server so owner từ scope đã xác minh. Mutation requires If-Match + reason + Idempotency-Key, lock policy IAM, reauthorize replay, audit/outbox cùng transaction. Timestamp activity không bump version; revoke có version. **Current binding không được revoke qua endpoint này**: trả409 `iam.session.current_requires_logout`. Dùng BFF logout global explicit cho current; tránh tự mất scope trước khi replay nếu response bị mất. Admin chỉ thu hồi tenant binding của session khác; không ảnh hưởng tenant khác.
- BFF logout revoke registry current session owned + append control-plane security event trong cùng transaction trước xóa cookie/IdP redirect. Security event không giả tenant scope; không dùng generic tenant audit/idempotency trên `/bff`. Logout là monotone/idempotent; chưa có endpoint owner quản trị global session cũ.
- Logout UI dùng native POST form `/bff/logout` để browser xử lý RP-initiated IdP302, không AJAX follow cross-origin. Hidden `__RequestVerificationToken` lấy signed XSRF-TOKEN; fallback form token chỉ exact logout route, form-urlencoded, Content-Length1..8192, một field. CSRF cookie/secret binding + Sec-Fetch-Site giữ nguyên; mọi API khác header-only.
- RLS session registry: bootstrap cell access chỉ với `erp.cell_id` transaction-local + service principal `bff`; tenant chỉ SELECT owner hoặc sessions đã binding trong tenant. Tenant binding RLS theo tenant; INSERT chỉ principal owner; UPDATE provenance/immutable guards. Chỉ API tenant-admin context thu hồi, không thêm wildcard/grant hoặc bootstrap actual user/role.

## HTTP contract

`GET {tenantBase}/iam/sessions?mine=true&afterId=<uuid>&limit=50` (`limit≤100`): `{items,nextCursor}`. `mine=false` cần quyền view; default owner-only.

Item: `id,userId,membershipId,displayName,createdAt,lastSeenAt,idleExpiresAt,absoluteExpiresAt,state,version,current,revokedAt,revokedBy,revokedReason`. ID là binding UUID; date ISO UTC; state `active|expired|revoked`; revoked fields nullable; không trả global session ID/hash/issuer/subject.

`POST {tenantBase}/iam/sessions/{id}/revoke`, body `{reason}`, quoted If-Match version + Idempotency-Key →200 item + ETag. Owner tự revoke remote hoặc admin view+revoke; `current=true` trả409 như trên. Không nhận user/tenant/cell trong body. `/bff/session` contract hiện có giữ nguyên.

## Query/verification

Q-IAM-08 global session validate theo PK+hash+cell+issuer/sub, 1row; Q-IAM-09 tenant binding lookup unique `(tenant_id,session_id)`, 1row; Q-IAM-10 list keyset `(tenant_id,id)` hoặc `(tenant_id,user_id,id)`, 50/max100. Không network call trong transaction. Các expiry/index/budget là thiết kế, chưa benchmark; auth validate write mỗi protected request cần workload verification tại WP-10.

Membership resolution dùng shared IAM policy lock (`FOR SHARE`) rồi kiểm lại membership; authority mutations dùng exclusive `FOR UPDATE`. Resolution giữa các user cùng tenant không lấy exclusive tenant lock; global session và binding touch vẫn serialize riêng theo session row. Bootstrap nội bộ tenant scope phục vụ policy lock, query company vẫn kiểm company parameter + grant cụ thể; không chuyển application scope thành tenant từ input browser.

Implementation: Core SessionAdministration/SessionContracts; infrastructure SessionRegistry/TenantSessionStore + V0010; BFF events/CSRF logout + tenant endpoints/DI; permissions registry metadata. Deferred policy cases đã thêm trong IamPolicyChecks (owner/admin/current/stale/replay/limit/lifetime). Root đã chạy checks tích hợp tĩnh bên dưới; chưa chạy assertions. Không coi IAM-01 hoàn tất.

Deferred checks: old/malformed/unknown secret; inactive issuer user; wrong cell/issuer; idle and absolute boundaries; global/logout vs tenant revoke; own vs admin/cross-tenant; stale version; replay permission recheck; tenant lastSeen privacy; policy-lock/rollback/audit/outbox; membership revoke concurrent session binding; pooling RLS and trigger invariants. SQL/runtime/browser/IdP không chạy trong coding theo SEQ. Migration initial release; rollout cookie cũ bắt login lại, không phải verified production upgrade. Chưa có credentials/vendor/legal/production authorization.

## UI và evidence tích hợp ngày 08/12/2026

`iam/sessions` lazy-loaded, mặc định chỉ phiên của mình, profile link cho user đã đăng nhập. Chế độ toàn tenant chỉ hiện theo quyền view và server kiểm lại; thu hồi user khác cần thêm revoke. Cursor UUID trên URL đã sanitize, thời gian theo locale vi/en; trạng thái active/expired/revoked, current marker và phạm vi tổ chức hiện rõ. Remote revoke có reason, version và Idempotency-Key; pending/unknown giữ nguyên payload/key và hard navigation guard. Current row dùng xác nhận logout toàn trình duyệt ở mọi tenant rồi native form POST có signed CSRF, không AJAX redirect IdP. Không hiển thị raw UA/IP, cookie, secret/hash hay global session ID.

| Check | Kết quả |
|---|---|
| Solution Release build 6 project | Exit0, 0 warning/error |
| Compile `tests/Erp.Configuration.Checks` Release | Exit0, 0 warning/error; Main/assertions không chạy |
| Format verify solution và deferred suite | Cả hai exit0 |
| Web typecheck, lint, build | Exit0; SessionsPage gzip2,32KB, entry gzip213,79KB; Vite còn cảnh báo minified chunk >500KB |
| Permission seed | Exit0, 36 explicit keys; chỉ metadata, không tạo user/role/grant/session |
| Migration static | Exit0, 10 migration/39 bảng/0 lỗi; Squawk skipped, chưa PostgreSQL parse/apply |
| Workflow guard | Exit0, không có bước runtime test |
| Traceability S1 | Exit0, 24/123 ID có reference, 99 thiếu; không phải capability accepted |

Lần kiểm tra đầu phát hiện ERP0004 do truyền SQL qua biến conditional, và hai marker control-plane không nằm vị trí harness nhận diện. Đã tách SQL compile-time constant tại mỗi nhánh và đặt marker đúng pattern; không nới analyzer/harness. Build và migration check chạy lại đạt kết quả trong bảng. V0010 cũng đã bổ sung `revoked_reason IS NOT NULL` để PostgreSQL CHECK không chấp nhận UNKNOWN cho provenance.

Review code độc lập bằng agent chưa thấy blocker trong phạm vi isolation/secret/revoke/CSRF/audit; đây không phải pentest hay runtime gate. Scope resolver commit trước handler transaction: request đã qua resolver có thể hoàn tất reduction/replay sau một revoke xảy ra đồng thời, đặc biệt nhánh self-service không gọi quyền admin. Request mới vẫn phải qua registry/binding. Cần review semantics và deferred concurrency case tại WP-10; chưa chứng minh thu hồi chặn mọi request đang xử lý.

MFA/step-up, auth-policy configuration, IdP disable/backchannel logout, global remote-device management, session/event retention cleanup và durable unknown-outcome reconciliation qua đóng cưỡng bức vẫn phải hoàn thiện trong S1. Cookie cũ bắt đăng nhập lại; shared DataProtection/IdP HA và handshake logout thực cần evidence theo gate. Không bootstrap identity/credentials hoặc chạy ứng dụng/SQL/IdP/browser trong lượt này.

Giữ S1 112 full +11 slices, `code_complete=false`, `runtime_tests_allowed=false`, `production_authorized=false`; UX-01..05 chờ human formative. Không commit/push/deploy, không tác động kế toán và không báo IAM-01 accepted.
