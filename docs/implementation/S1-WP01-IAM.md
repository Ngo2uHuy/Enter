# WP-01 — role và cấp/thu hồi quyền

Cập nhật tiếp theo: [membership reduction và grant UI](S1-WP01-MEMBERS.md) đã bổ sung lock/end, trang thành viên/cấp quyền và shared navigation guard; [session registry](S1-WP01-SESSIONS.md) bổ sung BFF registry và quản trị phiên. Evidence tích hợp mới nhất: 36 permission key, 10 migration; các số 32 key/8 migration và phần chưa code bên dưới là snapshot của lượt role UI trước đó, không phải trạng thái hiện tại.

Ngày 08/12/2026, Asia/Saigon. Scope IAM-03, nền IAM-06 lát S1; lookup membership dùng `iam.user.view` (không đồng nghĩa IAM-02 đã hoàn tất). REQ-BIZ-01/03/04/05, ADR-015/016, BP-13; không posting/kế toán, không cấp quyền production hoặc tạo identity giả.

Tenant-admin API resolve identity/membership server-side, không nhận tenant từ body; grant chỉ tenant hoặc company được kiểm ownership. Company-only admin chưa được dùng API quản trị toàn tenant. Role permissions dùng key allowlist do code/release đăng ký, không wildcard. Role change payload là name + key set đã sort + base policy/version + checksum + reason, bất biến sau đề xuất. Sensitive additions chỉ áp dụng sau người độc lập duyệt; thay đổi role đang được sử dụng kiểm SoD cho toàn bộ assignee, không leo thang qua role.edit. Bỏ quyền/retire/revoke có hiệu lực ngay. Yêu cầu vừa thêm vừa bỏ key bị chặn để thao tác giảm quyền không phải chờ duyệt cấp thêm.

Lựa chọn theo ủy quyền: không tự assign cho chính mình; approver không trùng proposer hoặc beneficiary của grant. Approve mở rộng role không được làm tăng quyền của chính approver đang giữ role đó. Thiếu người độc lập giữ pending; không dùng delay hoặc tài khoản agent giả làm approver. Thêm quyền vào role của chính người đề xuất luôn cần approval kể cả read-only. Đây là kiểm soát thực thi SOD-05/15, không thay phép override CC.

Grant pending bind role policy version, scope và effectivity; role đổi trước approval → conflict, cần đề xuất mới. Kiểm effective interval, membership/user/company active và overlapping duplicate grants. PermissionService đọc DB hiện hành; không cache allow decision. Mọi thay đổi có audit/outbox, browser cache nhận permissionVersion mới; không giả vờ đã có global session revocation/push invalidation khi IAM-01 còn đang triển khai.

Một policy lock row/tenant serialize role/grant mutations: idempotency → tenant policy gate → role/membership/assignment → outbox. Grant-time SoD so cả role mới và các role hiện có, phạm vi tenant/company chồng nhau và thời gian hiệu lực giao nhau; role edit chạy set-based cho assignee thay vì tải toàn bộ user vào process. Rule Block chặn; Warn cần GRC review thực trước cho phép, chưa được mặc nhiên pass. SQL/runtime concurrency/isolation checks chỉ tại WP-10.

| Query ID | Access path và budget thiết kế, chưa đo |
|---|---|
| Q-IAM-01 | Role list keyset code; default50/max100; PK/unique tenant+code; projection permission array indexed |
| Q-IAM-02 | Mutation một tenant gate + role/revision/membership/grant theo PK; không giữ transaction khi gọi mạng |
| Q-IAM-03 | SoD set-based permission pairs × affected assignments; lọc tenant/state/interval, chỉ trả tối đa20 conflict references |
| Q-IAM-04 | Grant/member lists keyset UUID; default50/max100; tenant/membership/role/state indexes |

UI target: `iam/roles` (role list → detail keys → đề xuất name/keys/reason → review/retire), grant panel riêng IAM-03 (membership/scope/dates → assign → approve/revoke). Không dùng `iam/scopes` của IAM-04 B/O làm UI grant T/C. Tối đa một primary action/vùng, checkbox key có label và sensitive marker; scope tổ chức rõ, pending/active/retired/conflict/unknown outcome không báo thành công giả. Không triển khai năm luồng UX-01..05 đang chờ human formative. Unit/contract fixtures được viết và compile, chưa chạy trước S1 code complete.

## Code đã bổ sung

- `IamAdministration`/`IIamAdministrationStore`: role catalog/list/detail/history, create/edit/approve/retire; membership lookup; grant list/detail/propose/approve/revoke. Caller xác minh scope tenant trước mutation; quyền kiểm lại sau policy lock. Grant đề xuất bind policy version người gửi đã xem, không tự lấy policy mới để cấp quyền âm thầm.
- `IamAdministrationStore`: raw SQL parameterized, bounded keyset pages, scoped PK và set-based SoD. Role/grant operations chỉ ghi projection và source revision trong cùng transaction với audit/outbox. Event invalidation chỉ chứa resource ID/version/action, không chuyển key list hoặc PII dư thừa.
- V0007: FORCE RLS cho policy gate/revision, chỉ tenant context ghi role; role/grant payload bất biến; current role header và permission projection bind revision được duyệt bằng deferred seal. Grant approval/receiver/membership/interval/sensitivity/duplicate checks, role/member/assignment optimistic versions. Thu hồi giảm quyền vẫn thực hiện được khi member bị khóa hoặc record legacy/checksum lỗi; replay vẫn reauthorize.
- V0008 + `check-permission-seed.mjs`: 32 permission key explicit được đồng bộ tĩnh từ Core vào registry SQL. CI so source/SQL, không load assembly hoặc chạy ERP. **Không tạo role, membership, user hoặc grant.** Đây là artifact pre-release S1; sau khi migration được phát hành phải thêm migration mới, không regenerate file đã áp dụng.
- `RolesPage` lazy-loaded: scoped tenant label, role/policy/version/status; form checkbox có label/search không dấu; review hiện name/permission delta và reason; retire warning, dirty guard và giữ Idempotency-Key khi outcome không rõ. Trang quản trị grant riêng chưa được code trong lượt này, API đã có.

## Sửa tích hợp config/Finance

Registry ở lượt trước thiếu key `finance.journal.number_series` mà PostingService đang dùng. Đã chuyển key vào Finance public Contracts, thêm `IConfigModule`/`FinanceConfigurationModule` và compose vào ConfigCatalog qua DI, không tạo dependency ngược từ platform sang Finance Application. Registry hiện có bốn key; string editor hỗ trợ series và metadata có bản dịch. Thêm regression đăng ký key Finance vào deferred suite. Giữ nguyên default `BT`, validator ASCII 1..10, approval và phân biệt internal series với legal invoice number/provider (POSTING-MATRIX Q18); không đổi posting matrix hoặc số tiền.

## Bằng chứng static ngày 08/12/2026

| Check | Kết quả |
|---|---|
| Build Release solution 6 project | Exit0, 0 warning/error |
| Compile `Erp.Configuration.Checks` | Exit0, 0 warning/error; Main/assertions chưa chạy |
| dotnet format verify solution + check project | Exit0 cho cả hai |
| Web typecheck; lint; build gồm tsc | Exit0; đã sửa lỗi label a11y do lint phát hiện. RolesPage là chunk riêng, gzip4,03KB; entry gzip210,21KB. Vite còn cảnh báo chunk minified >500KB, không có benchmark/UX pass |
| Permission seed / migration static / workflow guard | 32 explicit keys; 8 migration/36 bảng/0 lỗi; Squawk skipped; workflow không chạy runtime-test step |
| Traceability S1 | 24/123 ID có reference, 99 chưa có code reference; không phải 24 capability đã nghiệm thu |

`IamPolicyChecks` chuẩn bị self-assign/proposer/beneficiary denial, role policy mismatch, pending activation, independent approval, owned-role read expansion, mixed revoke/add, wildcard/scope/hash/replay và emergency revoke. Test doubles không chứng minh SQL scope/time-overlap, deferred constraint, race, transaction atomicity hoặc runtime authorization. Toàn suite chờ WP-10; V0007/V0008 chưa apply và SQL/trigger chưa được PostgreSQL validate trong lượt này.

## Phần còn lại, không tự đánh dấu accepted

- Provisioning/owner bootstrap, invitation acceptance và membership lock/end của IAM-02; session/revocation/MFA/step-up IAM-01; ABAC B/O, field masking và các rule/waiver GRC còn lại theo lát S1.
- UI grant/member management và push/session invalidation giữa browser/node. Quyết định quyền backend hiện đọc DB mỗi request; đường ghi outbox invalidation đã code nhưng chưa chạy, không coi là đã có event delivery/browser push hoặc đã đo revocation lag.
- SoD SQL/time/scope overlap, two-writer grant vs role edit, projection seal, side-effect rollback, source/approval tampering, pending grant khi role policy đổi, PG17/18/pool context, security/UX/a11y/load cần verification thật. Schema này là pre-first-release S1, chưa là migration upgrade production/legacy đã được kiểm chứng.
- Không bootstrap account/approver giả, không thao tác production hoặc coi permission flag Sensitive là evidence step-up/MFA đã hoàn tất. Giữ toàn S1 112 full +11 slices và các gate pending; UX-01..05 vẫn chờ actual human formative.
