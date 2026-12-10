# Review độc lập điều kiện G0 — 07/12/2026

Phạm vi: P0 readiness cho Small Business S1 (112 capability đầy đủ + 11 lát S1), sau đó S2; không M/E/T. Traceability: REQ-SEQ-01, REQ-ORG-03/04, REQ-BIZ-01/04/11, IAM-01/03/05, FIN-03/04, INT-04/OPS-05, UX-01..05. Review chỉ đọc tài liệu và artifact hiện có, không chạy lại runtime hoặc test sản phẩm. Không đổi quyền, tenant/company, posting, state hoặc plan. Fixture spike là synthetic.

## Kết luận hiện tại

**Giữ G0 `evidence_pending`, chưa mở WP-00.** Reduced technical spikes và independent source/artifact review đã có; formative usability với người tham gia và quan sát/số đo thật chưa có trong artifact được review. Expert agent walkthrough có thể thêm evidence prototype, nhưng không được gắn nhãn human usability hoặc thay người tham gia bằng agent mà không ghi quyết định thay yêu cầu.

Không tìm thấy yêu cầu G0 phải có 5–8 người hoặc phải tuyển đủ từng role. Số đó thuộc **summative ở verification release**. Cũng không tìm thấy câu cho phép expert/automated evaluation thay toàn bộ formative usability test. Cách đọc trên giữ nghĩa trực tiếp của điều kiện hiện hành, không tạo yêu cầu sample mới.

## Căn cứ quyết định

- `plans/ERP-REQUIREMENTS.md:142`: P0 cần threat-model/spike/prototype evidence thật; danh sách ADR G0 chuẩn; không yêu cầu runtime của release sau. `:264`, `:276`: phải hoàn tất G0 trước WP-00.
- `plans/ERP-DECISIONS.md:119`: “Usability formative/prototype G0 và summative release theo EXPERIENCE/VERIFICATION; **chưa có người tham gia hoặc số đo thì ghi `not_run`**, không coi wireframe này là usability pass.” Đây là điều kiện chung ngay sau bảng năm task.
- `plans/ERP-EXPERIENCE.md:136`: formative usability test trên wireframe/prototype ở G0; **summative** mới nêu 5–8 người đại diện mỗi nhóm role, completion/median time/lỗi/company/state/phản hồi. Không suy tỷ lệ ≥90% hoặc human task time từ automated run.
- `plans/ERP-DECISIONS.md:156`: trình tự spike rồi formative năm task và ghi kết quả thật; local spike không thay production HA/DR. `:158`: chưa được product implementation trước exit G0; ủy quyền tự quyết không phải evidence đã chạy.
- `plans/ERP-VERIFICATION.md:7`, `:9`, `:215`, `:217`: chỉ ngoại lệ P0 spike/formative được chạy sớm; release runtime gates ở verification sau code complete. `:223` là bảng tối thiểu G0, không xóa điều kiện formative ở các tài liệu dẫn chiếu.
- `plans/ERP-IMPLEMENTATION-BLUEPRINT.md:9`, `:17`, `:19`, `:235`: giữ nguyên release/SEQ và G0 trước WP-00; build/design review không phải test pass.

## Checklist ADR G0 theo REQUIREMENTS §7

Mọi dòng dưới là **design/reduced-evidence readiness**, không phải release acceptance hoặc xác nhận production. Các quyết định nằm tại DECISIONS §2 và ARCHITECTURE §9; threat model tại DECISIONS §9.1.

| ADR | Design/reference | Evidence hiện có và giới hạn |
|---|---|---|
| 001 | DECISIONS:19; ARCHITECTURE:230; BUSINESS-PRACTICES | Build ERP, trade/distribution và reference ERP đã chọn theo ủy quyền; không yêu cầu mua vendor/TCO quote để code. |
| 002 | DECISIONS:20; ARCHITECTURE:9–11,231 | .NET10 đã accepted; inventory SDK được ghi tại DECISIONS §9.2. DB PG17/18 spike hỗ trợ compatibility pattern, không chứng minh EF/Npgsql/.NET arithmetic; pin support/security ở WP-00, runtime integration ở WP-10. Không mở lại Java POC. |
| 003 | DECISIONS:21; ARCHITECTURE:87–99,232 | `p0-database/evidence/evidence.json` và race evidence: FORCE RLS, missing context, tenant/company, physical-session transaction-local reuse. Actual Npgsql/EF/PgBouncer pooling chưa chạy, giữ G1 verification; không gọi psql reuse là full pool test. |
| 004 | DECISIONS:22, §4 Q1..Q18; ARCHITECTURE:233 | DB numeric/balance/immutable/lock/idempotency reduced checks có thật. .NET intermediate arithmetic, multicurrency, numbering/account/dimension/ORM và statutory conformance còn WP-10/external gate; không suy SQL numeric là .NET decimal proof. |
| 005 | DECISIONS:23, §3; ARCHITECTURE:234 | PG17.12/18.7 + local dump/restore fingerprint có thật. FPT/PG18/CNPG là design; PITR/HA/multi-AZ/DR/KMS/failure-domain/vendor contracts chưa verified, được DECISIONS:156 dành gate tương ứng trước production. Không cần mua provider để hoàn tất local spike. |
| 006 | DECISIONS:24,134; ARCHITECTURE §5.1,235 | Outbox late commit, per-stream lease/order, stale token, inbox/checkpoint/gap/dedup reduced checks có thật; .NET worker/provider effects, cleanup/retention và full recovery ở verification. |
| 007 | DECISIONS:25, §3; ARCHITECTURE:236 | Reduced partition PK/FK/parent RLS/child restriction có thật. Full journal partition/migration/pruning/registry contract ở implementation/verification; không đòi multi-cell/sharding E/T tại S1 G0. |
| 009 | DECISIONS:27; COUNTRY-PACK-VN; POSTING-MATRIX; ARCHITECTURE:238 | TT99/133/58 giữ nguyên scope, provider VNPT Invoice/SmartCA và bank file được chọn. Legal binding, schema/vendor docs/sandbox/cert/credential cần evidence thật trước activation/adapter acceptance; không được mock-only để kết luận code complete. |
| 010 | DECISIONS:28, §7; EXPERIENCE §7; ARCHITECTURE:239 | Stack/routes/five task fixtures đã chọn; prototype và static independent review có. **Formative participant/measurement evidence chưa có: blocker G0 hiện tại**. Agent expert interaction là bổ sung, không human metric. |
| 011 | DECISIONS:29; EXPERIENCE §8; ARCHITECTURE:240 | Typed/versioned/CAS policy, bound approval và deny-wins đã chốt; threat model có. Config publish/revoke/SoD runtime kiểm ở release verification. |
| 013 | DECISIONS:31; BLUEPRINT; ARCHITECTURE:242 | Modular monolith/UoW/UUIDv7 ở app/API decimal string/idempotency baseline có; reduced transaction proof có. Full contracts/query/index/lock detail phải xong DoR trước code từng ID, không coi manifest chung là endpoint spec. |
| 014 | DECISIONS:32; ARCHITECTURE:243 | S1 chỉ một home cell/tenant; federation cross-residency là E/T. Design boundary explicit đủ G0 scope S1, không yêu cầu triển khai hoặc test federation ngay. |
| 015 | DECISIONS:33; PERMISSION-MATRIX; ARCHITECTURE:244 | Internal .NET policy selected, grant/transaction SoD, deny-by-default/revocation thiết kế có; full policy/property/deny tests ở verification. Reduced OIDC membership/projection proof không thay full policy. |
| 016 | DECISIONS:34; ARCHITECTURE:245 | `p0-identity/evidence/result.json`: 16 reduced checks, real Keycloak discovery/JWKS/client-credentials; issuer/audience/signature/context/revoke. Chưa user login/PKCE/MFA/logout/TLS/distributed invalidation; giữ release verification, không gọi service identity là browser-auth proof. |

## Evidence đã xem và điều kiện còn mở

`spikes/p0-review/evidence.json` ghi independent review reconcile source hashes: 142 main DB checks + 30 supplemental, 0 fail; 140 SQL JSONL records + 2 restore fingerprints chỉ ở summary; OIDC 16 checks/0 fail. Review đó không tự kết luận G0 pass, ghi `wp00_allowed=false`. Review hiện tại **không rerun hoặc tự tái xác minh các con số runtime**; dùng artifact đã được independent reconciliation.

Các giới hạn kỹ thuật đã ghi trong `p0-database/README.md` và `p0-identity/README.md` phù hợp phạm vi reduced spike tại DECISIONS §9.2. Không thấy thêm MUST G0 đòi chạy actual product/full HA/PITR/PKCE/.NET arithmetic trước code complete. Các phần đó vẫn là nghĩa vụ implementation/verification/external activation, không được xóa khỏi gate sau.

Readiness khác có design references: requirements/domain/context tại REQUIREMENTS/ARCHITECTURE/BUSINESS-PRACTICES; posting/permission/country matrix có file riêng; OQ tại DECISIONS §6; workload target tại `plans/workload-manifest.json`; scope tại `plans/release-manifest.json`; all-VN residency, retention và budget tại DECISIONS §3/6, legal register tại COUNTRY-PACK-VN. Đây là references thiết kế, không phải legal/production sign-off.

Việc còn lại để khuyến nghị mở G0 theo văn bản hiện hành: formative năm task có người tham gia cùng quan sát/số đo thật, xử lý finding blocking, và gate assessment tổng hợp. Có thể dùng expert walkthrough để sửa prototype/chuẩn bị session và giảm việc người dùng cần làm. Không có cơ sở tạo human participants, completion rates hoặc task times. Nếu muốn thay loại evidence, cần ghi rõ amendment có thẩm quyền; không tự sửa `not_run` thành `passed`.
