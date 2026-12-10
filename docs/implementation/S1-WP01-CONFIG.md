# WP-01 — cấu hình có kiểm soát

Scope S1: CFG-01/03/07/08 và nền CFG-02; BP-13, ADR-011, SOD-12. Không triển khai CFG tier M/E, không coi engine hiện tại đã đủ sáu tầng inheritance. Không tác động journal/posted hoặc thay country-pack/legal binding.

Thiết kế: registry allowlist typed ở Core; key đầu tiên gồm default density/locale và ngưỡng duyệt N0/N1/N2 (decimal strings, N0 luôn 0). Company API chỉ sửa scope company hiện tại; tenant API resolve membership riêng trước sửa tenant scope. Ngưỡng duyệt company-only, cần người duyệt độc lập; không tự gán quyền. Key/value/scope/schema/effectivity/checksum/maker là bất biến sau đề xuất. Publish yêu cầu preview revision/checksum + If-Match, quyền hiện hành và revision mới nhất. Rollback tạo đề xuất mới qua cùng validation/approval.

Một head row theo tenant/key/scope serialize CAS; lock order idempotency → head → revision → outbox stream. Revision có row_version riêng, tránh approve/cancel/publish ghi đè. Đề xuất mới supersede các proposal/schedule cũ, giữ active hiện tại đến activation. Schedule ghi durable job cùng transaction; job chạy bằng actor lịch, kiểm lại quyền, approval và head trước activation. Thiếu quyền hoặc approval giữ fail-closed; không tự activate bằng đồng hồ phía client. Config đọc trực tiếp DB, chưa có cache; mọi transition có audit và outbox không chứa value/secret. Replay kiểm quyền hiện tại rồi reproject reference.

API target dưới company hoặc tenant base: `GET /configuration`, `GET /configuration/{key}/revisions`, `POST /configuration/{key}/revisions`, các command approve/publish/cancel/rollback theo revision. Input không nhận tenant/company tùy ý; mutation bắt buộc Idempotency-Key. Không có API nhận SQL/JS hay đăng ký key tùy ý. Secret reference lifecycle CFG-13 vẫn là workstream riêng.

| Query ID | Access path/cardinality | Index/budget thiết kế (chưa đo) |
|---|---|---|
| Q-CFG-01 | Effective value: một key, company → tenant → default | Existing scoped active index; tối đa 2 lookup/key, không resolve trong line loop |
| Q-CFG-02 | Head/CAS: một tenant/key/scope | Unique head key, một row lock; không giữ transaction khi gọi network |
| Q-CFG-03 | History: key+scope, revision DESC/cursor | Existing unique revision index; default 50/max100, không offset/unbounded export |
| Q-CFG-04 | Revision command/job: tenant + id + exact scope/key | PK revision + head lock, một row; no cross-company projection |

Verification runtime chỉ tại WP-10 sau toàn S1 code complete: two-writer CAS; maker/checker và revoke trước activation; immutable payload/checksum/scope/effectivity; cancelled/superseded job; repeated activation/replay; rollback approval; unknown/type/duplicate JSON/overflow; cross-tenant/company; rollback toàn bộ revision/audit/job/outbox khi lỗi. Build/format/analyzer/migration checks trong coding chỉ là static evidence.

## UI và role/task mapping

| Route private | Quyền và wireframe | State/hành vi |
|---|---|---|
| `configuration/registry` | `cfg.registry.view`, API tenant; header → các key đã đăng ký, owner/scope/schema/approval/replace policy | Chỉ đọc metadata; không trình sửa key/SQL/JS; loading/error/denied, không lấy giá trị riêng của company khác |
| `configuration/values` | `cfg.resolved.view`, company API; cột chọn nhóm → giá trị hiện tại/nguồn → form giá trị/lý do/lịch → lịch sử | Submit/approve/publish/cancel/rollback chỉ khi có quyền tương ứng; người lập không có nút tự duyệt, server vẫn kiểm |
| Review dialog | Company code/name → current/proposed values → effective time → reason → confirm | Checksum và If-Match theo revision đã xem; conflict không overwrite input; reload bỏ draft cần xác nhận |
| Shell defaults | `GET .../me/display-settings`, membership company đã xác minh; chỉ density/locale không nhạy cảm | Company default → tenant → platform default; refresh tối đa mỗi 60s phía client, không coi là propagation lag đã đo; nút density là override tạm trong bộ nhớ |

Mobile xếp các vùng theo chiều dọc, control/row tối thiểu 44px kể cả compact, dialog có scroll khi viewport/keyboard thấp. Dùng shared tokens/system font, border nhẹ, một màu nhấn, không dữ liệu/biểu đồ giả. Tiền giữ decimal string và format theo locale; không đi qua JS number. Thay cấu hình đang nhập/chuyển company/reload có dirty guard; kết quả mutation không rõ giữ nguyên payload và Idempotency-Key để retry. Các route trên không mở khóa UX-01..05.

## Đầu ra code và evidence ngày 07/12/2026

- Core: `ConfigCatalog`, typed registry/guardrails/owner/policies; `ConfigChangeHandler`, checksum binding, transaction-time SOD-12 và current permission checks; rollback tạo proposal mới.
- Infrastructure: `ConfigChangeStore`, đọc không cache, CAS head, strict scope; V0006 thêm head/revision lifecycle, company reference validation, FORCE RLS, immutable payload/approval/head, row_version và unique active index. Job `configuration.activate` giữ context actor, no-op khi đã active/cancelled/superseded; publish/revoke giữa node đi qua DB và durable outbox, chưa có cache ACL.
- API: tenant/company configuration routes, history keyset default50/max100, ETag/If-Match, idempotency; me/display-settings chỉ trả hai key appearance.
- Web: `ConfigurationRegistryPage`, `ConfigurationPage` lazy-loaded; trước/sau, lịch sử, duyệt/publish/cancel/rollback theo grant, giữ dữ liệu nhập khi lỗi; company locale/density defaults nối vào shell. Unknown outcome gồm cả JSON/schema response lỗi sau POST để tránh tạo intent mới vì client decode lỗi.
- Chuẩn bị `tests/Erp.Configuration.Checks`: schema/unknown key/duplicate JSON/N0/type/order; self-approval; independent approval; JSONB property order/checksum/scope tampering; stale version/cross-company; schedule/revoke/retry/cancel; sensitive rollback; replay reauthorization. Suite **chưa chạy**; TransactionStub/FakeStore chỉ nhằm policy unit cases, không chứng minh SQL/RLS/atomicity.

| Check đã thực hiện | Kết quả |
|---|---|
| Build solution Release, 6 project | Exit0, 0 warning/error |
| Build `tests/Erp.Configuration.Checks` Release | Exit0, 0 warning/error; chỉ compile, không gọi Main hoặc assertions |
| dotnet format verify solution và check project | Exit0 cho cả hai |
| Web build (gồm tsc app) và lint | Exit0; registry/settings có chunk riêng. Entry JS gzip209,08KB; Vite vẫn cảnh báo chunk minified >500KB |
| Workflow guard / migration static | Không có runtime-test step; 6 migration/34 bảng/0 lỗi; Squawk skipped |
| Traceability S1 | 123 ID; 23 có reference code/schema/test, 100 chưa có code reference. Không phải 23 capability hoàn tất |

SQL chưa apply/parse bằng PostgreSQL; không chạy unit/integration/contract/E2E/UX/a11y/load hoặc browser sản phẩm. Không có kết quả usability, runtime conformance, propagation/throughput hay gate pass.

## Giới hạn và phần còn lại trong S1

Cập nhật 08/12: shared navigation guard và config key hard lock khi pending/unknown được tích hợp trong [WP-01 membership/grant UI](S1-WP01-MEMBERS.md). Evidence mới nhất cho code tích hợp sau khi thêm session registry nằm tại [WP-01 sessions](S1-WP01-SESSIONS.md); assertions/runtime vẫn chưa chạy.

Đây là nền cấu hình có scope tenant/company và ba key đầu tiên; chưa đủ CFG-02 sáu tầng platform/country/tenant/group/company/branch. Các key nghiệp vụ còn lại, secret reference lifecycle CFG-13, policy snapshots/in-flight CFG-11, owner-specific impact counts trước publish và tích hợp tiêu thụ ngưỡng trong WFL/Finance vẫn phải hoàn thiện trong các WP S1. UI hiện có value comparison và lý do; chưa có evidence impact simulation trên chứng từ thực. IAM provisioning/grant-time SoD/step-up/MFA đầy đủ vẫn là phần nền phải tích hợp trước acceptance. Không coi metadata permission `Sensitive` hoặc suite compile là đã xác minh các control này.

Scope S1 giữ 112 full +11 slices; `code_complete=false`, `runtime_tests_allowed=false`, G0-ux và các release gates vẫn pending. Không commit/push/deploy hoặc thay source tham chiếu.
