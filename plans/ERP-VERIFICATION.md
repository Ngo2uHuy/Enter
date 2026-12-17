# Verification và Definition of Done bắt buộc

Phiên bản 1.4.1 ngày 07/12/2026. Đây là **kế hoạch kiểm chứng**, không phải báo cáo test đã chạy. Đọc [yêu cầu](ERP-REQUIREMENTS.md), [catalog](ERP-FUNCTION-CATALOG.md), [kiến trúc](ERP-ARCHITECTURE.md), [blueprint](ERP-IMPLEMENTATION-BLUEPRINT.md), [experience](ERP-EXPERIENCE.md) và [algorithms](ERP-ALGORITHMS.md) trước khi áp dụng.

## 0. Sequencing bắt buộc — code hết rồi mới test

Theo yêu cầu trực tiếp của người dùng và SEQ-01 (định nghĩa lại ở v1.3), “phạm vi được giao” là một **release theo tier**: **Release S1** = P1 + phần lõi P2 (mọi ID tier S trừ CRM, WEB, BIA, PAY-09) + lát S1 ghi trong catalog của OPS-06, IAM-04/05/06, WFL-02/04, INT-04, OPS-05, CAS-06, MDM-08, GRC-02 (định nghĩa ở REQUIREMENTS §7) → G1, G2 (phần S1) + G6 ở quy mô target của S + checklist release G7 → pilot S1; **Release S2** = phần tier S còn lại → G2 phần còn lại (CRM, X-09 SEO, BIA, PAY-09) + regression G1–G2 + checklist G7; **Release M** = P3 → G3 (+ regression G1–G2, G6 quy mô M); **Release E** = P4+P5 → G4, G5; **Release T** = P6+P7 → G6 đầy đủ, G7 đầy đủ. MUST hoàn tất **toàn bộ code của release** trước khi chạy test tập trung; không chia nhỏ hơn release. Trong coding được review code/design, formatter/lint/type-check/build cần thiết và viết fixtures/test scripts; không chạy unit/integration/contract/E2E/visual/a11y/usability/load/chaos/benchmark/POC evaluation. G0/spec/ADR review vẫn thực hiện; G1–G6 của release ghi pending tới đợt verification của chính release đó.

Ngoại lệ trước code complete (chỉ bốn loại): (i) spike/POC kiến trúc ở P0/đầu P1, code bỏ đi trong `spikes/`, quy mô thu nhỏ, chỉ là evidence cho ADR, không thay gate; (ii) usability formative trên wireframe/prototype ở G0; (iii) static checks trong CI: build/format/lint/type-check, SAST/SCA/secret scan/container scan/SBOM/license (không chạy code sản phẩm); (iv) nâng cấp runtime/bản vá bảo mật trên release đã phát hành, verification riêng theo BLUEPRINT §10. Contract tests chạy trong verification của release; trước merge tích hợp chỉ cần compatibility evidence (version/docs).

Mốc code complete theo blueprint SEQ/WP-09: không stub/TODO blocker; UI/API/job/schema/policy/audit/config/integration của mọi ID scope đã có. Sau đó chạy checks theo dependency (architecture/unit → integration/contract → E2E/security/UX/config/SEO → load/DR), sửa lỗi và rerun phần ảnh hưởng. Không pilot production hoặc cutover của một release trước khi gate của release đó đạt. `Implemented — tests pending` khác `DONE — accepted`.

Đây là quy tắc timing, không bỏ bất kỳ nghiệm thu nào. Kiểm tra Markdown/link/ID khi soạn plan không là chạy test phần mềm ERP. Nếu code complete phát hiện không đúng thì tiếp tục coding, không báo finished để được chạy test sớm.

**Cập nhật theo ủy quyền 07/12/2026:** lựa chọn thiết kế đã chốt tại [ERP-DECISIONS](ERP-DECISIONS.md), scope/workload trong [release manifest](release-manifest.json) và [workload manifest](workload-manifest.json). Các câu hỏi lựa chọn cũ tham chiếu quyết định này; evidence/legal/vendor/runtime chưa có vẫn pending, không tự pass G0/gate hoặc cấp quyền production. S1 là release bắt đầu; không đổi SEQ hay thu nhỏ scope.

## 1. Definition of Ready cho một chức năng

Agent MUST hoàn tất các mục sau trước coding phần ảnh hưởng nghiệp vụ:

1. ID catalog/tier/release và owner; dependency, scope không bao gồm gì.
2. Actor, quyền theo action/company/field; precondition; trigger; main flow và exception.
3. Fields, type/precision, mandatory/uniqueness, date/effective date; state transitions và version conflict.
4. API/job/event contract của đúng version; idempotency, retry, timeout và audit contract.
5. Posting/tax/stock/cost effects hoặc xác nhận không có; mapping do domain owner duyệt khi cần.
6. Acceptance examples: input → state/output/journal/stock delta; failure → rollback hoặc pending/compensation cụ thể.
7. Data migration/backfill, compatibility, rollback/cutover và quyền production nếu có.
8. Với luồng tham khảo VErp/web: BP-ID, nguồn L/B/C, phần áp dụng/khác biệt và expected result; phân biệt `documented_only`, `observed_in_code`, `verified_runtime` theo [ERP-BUSINESS-PRACTICES](ERP-BUSINESS-PRACTICES.md). Case marketing, method hoặc file test hiện hữu không là bằng chứng target đã chạy đúng.

Không có đủ input thì tiếp tục các phần độc lập; chỉ hỏi owner phần quyết định ảnh hưởng đáng kể, không tự đặt luật kế toán/thuế. Không hỏi lại những lựa chọn triển khai thông thường đã được baseline cho phép.

## 2. Definition of Done cho một ID

| Nhóm | Điều kiện MUST |
|---|---|
| Chức năng | Happy path, state machine, exception và nghiệm thu riêng của catalog pass |
| Isolation | Allow/deny test tenant/company/action/field qua UI/API/job/report/export liên quan |
| Dữ liệu | Constraints, precision, concurrency, transaction, migration/backfill có kiểm chứng |
| Retry | Idempotency, duplicate, timeout và uncertain outcome được xử lý nếu có side effect |
| Tài chính | Balanced posting; source trace; subledger/stock/GL reconcile; kỳ khóa/reversal đúng |
| Audit | Actor/scope/reason/correlation, masking và retention; privileged changes truy vết được |
| Hiệu năng | Query/page/job budget đúng trên dataset phù hợp; không thêm unbounded query/N+1 |
| UX | Validation/error, loading/empty/conflict, localization và accessibility của luồng được thay đổi |
| Vận hành | Telemetry, runbook/recovery cho tính năng mới có failure mode; secret không vào log |
| Bằng chứng | Test command, version/input/environment, exit code, artifact và giới hạn; docs cập nhật |

Thay đổi tài liệu đơn giản chỉ cần kiểm tra nội dung/link/ID. Bug hành vi SHOULD có regression test trực tiếp failure mode. Không viết test hình thức chỉ lặp implementation, không coi mock của bank là bằng chứng bank production đã settled.

## 3. Bất biến phải kiểm chứng

- **V-ACC-01:** từng journal book/company có tổng debit = credit **tuyệt đối** trong functional currency của company, không có dung sai; chênh lệch làm tròn phải là dòng riêng vào tài khoản rounding; lỗi ở bất kỳ line làm transaction rollback.
- **V-ACC-02:** một nguồn/phiên bản nghiệp vụ chỉ posted một lần; cùng idempotency key + payload khác (request hash lệch) phải trả `422`.
- **V-ACC-03:** số dư opening + movements = closing; GL control accounts = subledger; inventory quantity/value = movements/cost layer theo cutoff.
- **V-ACC-04:** journal đã posted giữ nguyên; reversal/adjustment có link, reason, approver và kỳ hợp lệ.
- **V-ACC-05:** đọc as-of không bị giao dịch ngày sau làm thay đổi sai; cấu hình/rate/master mới không rewrite snapshot lịch sử.
- **V-SEC-01:** identity A không đọc/ghi/tìm/đếm/export/download dữ liệu B trái quyền, kể cả biết UUID hoặc đoán sequence.
- **V-SEC-02:** thiếu tenant/company context fail-closed; connection reuse và pooled transactions không leak context.
- **V-STK-01:** reserve/issue không vượt available khi policy cấm negative stock; cạnh tranh ghi không làm mất quantity.
- **V-EVT-01:** commit nguồn rồi crash trước publish không mất event; duplicate/out-of-order event không nhân business side effect.
- **V-DR-01:** failover không có hai writer; dữ liệu acknowledged phù hợp RPO; PITR phục hồi được cả journal và source state nhất quán.

V-EVT-01 phải có case transaction được mở trước lookback, commit sau khi relay đã đi qua watermark; event vẫn được tìm/phát. Thử hai worker cùng stream, stale lease worker gửi trễ, 0/nhiều event cho một aggregate_version, consumer bỏ qua type theo contract và gap recovery; không skip head, double-apply hoặc advance checkpoint khi thiếu event cần áp dụng. Replay idempotency trong V-SEC-01/UAT-17 phải thử revoke sensitive-field view trong khi action vẫn được phép: body hiện tại bị mask, không lấy snapshot response cũ; mất company/warehouse scope thì deny đúng disclosure policy. Thử cleanup eligibility race với writer commit muộn; fence/recheck phải giữ event hoặc rollback toàn transaction nguồn, không làm mất event đã commit.

### 3.1 Bất biến và bộ kiểm thử bổ sung (v1.3)

| ID | Kiểm thử bắt buộc |
|---|---|
| V-NUM-01 | Số chứng từ/số HĐĐT liên tục, không trùng, không nhảy số khi đồng thời/rollback DB trước reserve commit, retry và failover; pending/unknown/rejected sau gửi provider được quản lý theo ARCH §4.2, không tái sử dụng số; khoảng trống nếu pháp luật cho phép phải có lý do/trạng thái hủy truy vết được |
| V-ACC-06 | Idempotency theo ARCH-TXN-06: N request cùng key → một nghiệp vụ, các response là `409` + `Retry-After` hoặc replay. Claim wait bị chặn ở timeout đã chốt; payload khác ở mọi trạng thái → `422`. Thử worker chết **và worker chỉ tạm dừng rồi chạy lại sau reclaim**; lease hết giữa transaction, token cũ, cleanup đến muộn, commit-ack mất, terminal failed replay, TTL và tenant-scoped company NULL. Không stale owner nào commit side effect/ghi đè kết quả; business uniqueness chống lặp qua hai principal/key khác nhau |
| V-ACC-07 | Race đóng kỳ vs posting: posting đang chạy lúc khóa kỳ không lọt vào kỳ đã khóa; không journal mồ côi, không số dư đóng sai |
| V-TAX-01..05 | Bộ pháp lý HĐĐT/thuế: XML đúng XSD theo QĐ1233/QĐ-CT (V-TAX-01); ký số và mã CQT (V-TAX-02); sai sót: điều chỉnh/thay thế theo NĐ254/2026 + TT91/2026, không hủy, các lần sửa sau giữ cùng phương thức, HĐ máy tính tiền/tài sản đăng ký bắt buộc thay thế (V-TAX-03); tờ khai và đối chiếu sổ (V-TAX-04); golden set do tax owner ký xác nhận, gắn legal register (V-TAX-05). Case bổ sung: HĐ máy tính tiền (không bắt buộc ký số, có hình thức thanh toán), chứng từ khấu trừ TNCN điện tử gửi trong ngày lập, ngưỡng không tiền mặt 5 triệu (gồm thuế) cộng dồn trong ngày cùng người bán (AP-10). Golden payroll: giảm trừ 15,5/6,2 triệu, biểu 5 bậc, trần BHXH theo ngày (46,8 → 50,6 triệu từ 01/7/2026), trần BHTN theo lương tối thiểu vùng. Tất cả theo RESEARCH §5.1 — chờ chuyên gia ký |
| V-SCM-01 | Supply chain: SAST/SCA/secret/container scan, SBOM, ký artifact và verify khi deploy, license gate; finding vượt ngưỡng chặn release |
| V-DR-02 | Restore **một tenant** từ PITR vào môi trường tách, đối soát với production, lập bút toán điều chỉnh (không ghi đè dữ liệu đã posted); đo thời gian và rủi ro cross-tenant |
| V-MIG-01 | Migration: profiling chất lượng dữ liệu legacy, parallel run ≥1 kỳ có đối soát, đo downtime cutover và rollback |
| V-PRV-01 | Privacy: DPIA hoàn tất; quyền chủ thể dữ liệu so với nghĩa vụ lưu chứng từ (xóa/ẩn danh có chọn lọc); masking dữ liệu lương ở non-prod; không PII thật ngoài production |
| V-CHA-01 | Chaos dependency: IdP, KMS, object storage, provider HĐĐT/bank ngừng kéo dài; clock skew; degraded mode đúng, không mất/nhân side effect tài chính |
| V-ARC-01 | Ràng buộc DB: deferred balance check khi seal/post (journal lớn không O(n²)); chặn INSERT header đã posted, INSERT/UPDATE/DELETE line của journal posted, đổi parent line và race append vs seal. Thử cả thêm cặp line vẫn cân và transaction nhiều statement. Runtime role/function không bypass scope/RLS; không truy cập thẳng partition con; company RLS bảng nhạy cảm; PgBouncer + prepared statements không rò context. SQL trực tiếp/import/job không né được controls |
| V-ARC-02 | Tenant move: chuyển đủ state (counter số chứng từ, outbox/inbox chưa phát, idempotency, object storage, index search/OLAP, cache, Kafka key); schema hai cell cùng version; số dư/số chứng từ đối soát trước-sau khớp 100% |

Property-based/concurrency tests SHOULD dùng cho các bất biến tiền, số lượng và retry; golden dataset dùng cho tax/FX/costing/consolidation. Không chỉ so response HTTP 200.

## 4. Bộ nghiệp vụ end-to-end tối thiểu

Các test dưới đây là bắt buộc khi module liên quan nằm trong release; release S không bắt chạy use case thuộc vertical/T chưa chọn; UAT gắn gate theo §8.1. ID test giữ ổn định và map tới ID catalog trong test manifest.

| Test | Kịch bản | Kết quả phải chứng minh |
|---|---|---|
| UAT-01 | Quote → SO → partial ship → invoice → partial receipt → bank match | Revenue/tax/AR/COGS/stock/cash đúng; remaining quantity và debt đúng |
| UAT-02 | PR → approved PO → partial receipt → supplier invoice → payment | 3-way match, GRNI/AP/input tax, budget commitment và cash reconcile (G3) |
| UAT-02a | P2P không budget (PUR-01/03/04/05, AP-01, CAS-02): PR → approved PO → partial receipt → supplier invoice → payment | 3-way match, GRNI/AP/input tax và cash reconcile; G2 của S1 |
| UAT-03 | Sales return sau invoice/receipt một phần | Credit note, stock/cost, tax và allocation không vượt nguồn |
| UAT-04 | Purchase return sau payment một phần | Inventory/AP/tax/supplier refund hoặc credit balance chính xác |
| UAT-05 | Stock transfer, count, adjustment và concurrent reservation | Không double count/oversell; hai đầu transfer và GL khớp |
| UAT-06 | Journal fail giữa chừng, retry và reversal | Không partial posting; retry không nhân line; audit đầy đủ |
| UAT-07 | FX invoice, partial settlement, revaluation và xử lý đầu kỳ sau theo quyết định Q3 của ERP-POSTING-MATRIX (mặc định VN: không đảo đầu kỳ sau) | Realized/unrealized gain không double count; đảo/không đảo đầu kỳ sau đúng tham số Q3; functional balance đúng |
| UAT-08 | Period close, late transaction, reopen có approval | Kỳ khóa chặn tất cả đường ghi; adjustments đúng policy |
| UAT-09 | Asset purchase → depreciation → transfer → disposal | Asset book/GL, residual/NBV/gain-loss và schedule reconcile (G3) |
| UAT-09a | Vòng đời TSCĐ không chuyển tài sản (AST-02/03/04/06): purchase → depreciation → disposal | Asset book/GL, residual/NBV/gain-loss và schedule reconcile; G2 của S1 |
| UAT-10 | E-invoice timeout, callback trùng và adjustment | Một hóa đơn pháp lý; trạng thái không chắc chắn được đối soát |
| UAT-11 | Bank send timeout, retry callback và reconciliation | Không trả hai lần; accepted/settled/failed/unknown phân biệt |
| UAT-12 | MRP → production → issue → scrap/rework → finish → cost close | Material balance, yield, WIP/FG, variances và genealogy khớp |
| UAT-13 | Timesheet/leave → payroll → approval → GL/payout proposal | Proration/tax/BHXH country pack đúng, lương giữ confidentiality |
| UAT-14 | Project T&M/fixed price, expenses, billing và close | Billable quantity, margin, WIP/revenue và GL reconcile |
| UAT-15 | Hai company intercompany, FX và một bên lỗi | Chứng từ liên kết, retry/pending/reversal rõ; due-to/from reconcile |
| UAT-16 | Multi-level ownership, FX translation, eliminations và NCI | Consolidated BS/P&L/cash flow tie-out package; policy được duyệt |
| UAT-17 | User đa tenant, revoke role lúc report/job đang chờ | Không leak dữ liệu, quyền kiểm tra lại khi chạy/tải |
| UAT-18 | Migration opening balances + open AR/AP + stock + assets | Count/hash/tổng tiền/quantity khớp nguồn và ký đối soát |
| UAT-19 | 1 tenant hot, async export lớn, queue backlog | Tenant khác không mất isolation/SLO; quota/backpressure đúng |
| UAT-20 | Primary/AZ failure, region DR, PITR và tenant move | Đạt RPO/RTO đã chốt; no split-brain; journal/source nhất quán |
| UAT-21 | [S2] CRM-01..04: lead → convert party → opportunity/activity, opt-out, duplicate và company scope | Không nhân party/chia sẻ trái quyền; consent và reminder theo scope/timezone; không phụ thuộc CRM nâng cao |
| UAT-22 | [S2] BIA-01/02: report/dashboard as-of, drill-down/export, thay quyền khi job đang chờ | Số liệu tie-out nguồn cùng cutoff/watermark; field/company ACL giữ qua widget/query/export; thu hồi quyền có hiệu lực |
| UAT-23 | [S2] PAY-09: import input người tham gia/lương/BH đã duyệt → khai/duyệt → xuất file → reconcile FIN-03 | Không cần payroll engine M; input version/SoD/PII/hiệu lực rule đúng, retry không nhân hồ sơ; tiền/file khớp nguồn được duyệt |

### 4.1 Golden fixture tài chính tối thiểu

Fixture dưới đây dùng một functional currency, không FX, không phí, cùng kỳ mở. **Thuế 10% chỉ là input synthetic để kiểm tra phép tính, không tuyên bố là thuế suất áp dụng thực tế.** Chart/tax policy thật phải được owner duyệt. Bỏ qua account name cụ thể và dùng posting role để country pack map.

| Bước | Giao dịch | Expected journal / số liệu |
|---|---|---|
| A | Nhận 100 units, unit cost 60 | Dr inventory 6.000; Cr GRNI 6.000; tồn 100 |
| B | Nhận supplier invoice net 6.000, input tax 600 | Dr GRNI 6.000 + Dr input tax 600; Cr AP 6.600 |
| C | Giao và bill 40 units, net unit price 100, output tax 10% | Dr AR 4.400; Cr sales 4.000 + Cr output tax 400; Dr COGS 2.400 / Cr inventory 2.400 |
| D | Thu ngân hàng 2.200 và allocate vào invoice | Dr bank 2.200 / Cr AR 2.200; AR còn 2.200 |
| E | Nhận lại 10 units và credit note net 1.000 + tax 100 | Dr sales returns 1.000 + Dr output tax 100 / Cr AR 1.100; Dr inventory 600 / Cr COGS 600 |
| F | Reconcile cùng cutoff | Tồn 70 units/value 4.200; AR 1.100; AP 6.600; bank 2.200; net sales 3.000; COGS 1.800; output tax 300; input tax 600 |

Chạy lại B/C/D/E với cùng business reference/idempotency key không thay các kết quả F. Fail bất kỳ journal line ở C phải giữ source chưa posted và không làm giảm tồn. Hai user đồng thời allocate receipt D không được tạo allocation tổng vượt 2.200.

Fixture hợp nhất đơn giản: A bán nội bộ cho B toàn bộ 20 units ở giá 150, group cost 100/unit; B chưa bán ra ngoài, ownership 100%, cùng currency, bỏ qua thuế/FX. Sau loại trừ theo policy: group inventory = 2.000, intercompany AR/AP = 0, group revenue/profit từ giao dịch này = 0. Mức tăng inventory nội bộ 1.000 phải được eliminate; chỉ cộng hai trial balance sẽ sai. Trường hợp B bán một phần, kỳ sau realization, FX, NCI và đổi ownership cần golden fixtures riêng được chuyên gia duyệt.

## 5. Security và isolation test matrix

MUST kiểm tra ít nhất hai tenant; tenant A có hai company; một user thuộc cả A/B nhưng khác role. Thêm actor disabled/revoked, partner credential và operator support tạm thời.

| Attack/path | Kiểm tra bắt buộc |
|---|---|
| IDOR/BOLA | Thay ID/header/path/query tenant/company trên read/write/bulk/history/download |
| Function/field authorization | Gọi approve/post/pay/export trực tiếp; mass assignment field bị cấm |
| RLS và pooling | Missing context, context rollback, connection reuse, app-owner/BYPASSRLS misconfiguration |
| FK/unique side channels | Constraint errors không tiết lộ customer/item/reference khác tenant |
| Async jobs | Job giả scope, stale role, replay message và report link sau revoke |
| Cache/search/BI | Key collision, filter bypass, snippet/aggregation leak, BI row/column policies |
| Files/webhooks | Expired URL, content spoof, malware, SSRF, signature/replay/secret rotation |
| Workflow/SoD | Tự duyệt qua role khác/delegate; đổi amount sau duyệt; bank detail + payment conflict |
| Session/federation | MFA/session revoke, token audience/issuer, disabled IdP user, SCIM deprovision |
| Extension/AI | Tenant script escaping sandbox, prompt injection, retrieval ACL và provider exfiltration |

Threat model và ASVS requirement mapping phải có trước release chứa auth/payment/extension; threat model + pentest độc lập MUST hoàn tất trước **mọi pilot production, kể cả release S**, theo scope release. Findings critical/high không được bỏ qua chỉ để đạt deadline; rủi ro còn lại có owner và xử lý cụ thể.

## 6. Performance workload và dữ liệu

### 6.1 Dataset mục tiêu

Dataset builder MUST deterministic, có seed, version và manifest. Dùng synthetic data; không copy PII production. Ví dụ phân bố dưới đây tổng đúng 1 tỷ dòng và cần P0 điều chỉnh theo ngành; không phải số liệu đã tạo trong phiên lập plan.

| Nhóm bảng | Số dòng giả định |
|---|---:|
| Journal lines | 320.000.000 |
| Stock movements/cost layers | 220.000.000 |
| Commercial document lines | 200.000.000 |
| Journal/document headers | 120.000.000 |
| Open items/payment allocations/tax facts | 100.000.000 |
| Masters, membership, prices, rates và business history | 40.000.000 |
| **Tổng** | **1.000.000.000** |

1 triệu account và 10.000 tenant/20.000 company nằm trong cardinality của dataset; không cộng lại count user thành load đồng thời. Event transport/audit security/telemetry/file payload có dataset riêng. Lịch sử nhiều kỳ, company/currency/account/item phân bố lệch; có active/inactive, closed/open periods, lỗi và tenant hot. Các bảng header/line phải liên kết có nghĩa, journal cân bằng và stock ledger đối soát được.

Tách ba lớp: developer fixtures nhỏ, integration/staging representative, full-scale environment. Dữ liệu ngẫu nhiên không có quan hệ hoặc một bảng nhân lặp không đủ chứng minh ERP 1 tỷ records. Công bố index/partition/stats/analyze/vacuum, cache state và độ đầy đĩa.

### 6.2 Load profile

| Profile | Tải/thời gian đề xuất | Acceptance |
|---|---|---|
| L1 — Normal | Workload approved trong 8 giờ, nguồn là dữ liệu hệ thống legacy/khảo sát P0 (trước pilot chưa có pilot trace; pilot trace dùng để hiệu chỉnh cho release sau) | Không leak memory/pool, reconcile trước/sau |
| L2 — Peak | 50.000 active, 10.000 API RPS, 90/10 read/mutation trong 60 phút | SLO §4.1; lỗi unexpected < 0,1%; không mất/nhân financial mutation |
| L3 — Burst | 30.000 RPS trong 15 phút, mix có nhãn | Admission/429/degrade theo policy; phục hồi backlog theo budget, không giấu rejection |
| L4 — Financial | Tải posting theo manifest release; full target T: 100 posting/s trong burst 5–10 phút, trung bình 6 lines; steady và batch close riêng | Commit durable, balances đúng và p95/p99 mục tiêu; không tự kéo peak ngắn thành 60 phút hoặc sản lượng ngày |
| L5 — Noisy neighbor | 1 tenant chiếm 15% request, 10× export so bình thường | Quota giữ SLO tenant còn lại; không phá transaction đang commit |
| L6 — Maintenance | Peak + backup + replica catch-up + online migration representative | Lock/IO/lag trong budget; không làm blocking DDL ngoài cửa sổ |
| L7 — Soak | Approved steady load 48–72 giờ | Không tăng backlog/bloat/resource vô hạn; correctness giữ nguyên |
| L8 — Recovery | Kill writer/AZ, failover/DR dưới tải theo scope | RPO/RTO và fencing đạt; error/latency lúc sự cố được báo riêng |

Các tỷ lệ lỗi không bao gồm “đã lọc bỏ” lỗi client; báo **tất cả** 2xx/4xx/5xx/timeout/retry/rejected với định nghĩa expected business rejection riêng. L2 không được đạt bằng cách trả 429 nhiều nhưng đo latency request còn lại. L3 có thể shed load theo policy; báo successful business throughput và queue recovery time, không dùng offered RPS làm completed RPS.

100 posting/s là phần con của mutation profile khi chạy tích hợp; không cộng lặp trừ khi manifest ghi test độc lập. Journal >100 lines, batch payroll/depreciation/close và report nhiều năm có workload riêng. T1 “một triệu simultaneous user” nếu được chốt phải xây profile mới; L2 không chứng minh kịch bản đó.

**Manifest tải theo release.** Trước coding/G0 của release, chốt cardinality account/tenant/company/rows, tỷ trọng hot và tenant lớn, steady/peak/burst/posting rate + thời gian, SLO/queue recovery, topology và budget. S1/S2/M/E chạy L1–L8 theo quy mô đã duyệt và chức năng hiện có; không chờ release T mới kiểm financial load, maintenance, soak hay recovery. S2 có thể dùng evidence baseline S1 nếu build/input/môi trường liên quan không đổi và impact review có căn cứ; thay đổi ảnh hưởng tải phải đo lại phần ảnh hưởng. Tenant move chỉ từ E; multi-cell và dataset 1 tỷ/1 triệu account đầy đủ ở T. Mọi N/A phải có lý do scope; không dùng N/A để bỏ HA/DR/posting bắt buộc. Chưa chốt manifest S/M/E thì G0 tương ứng pending; không tự lấy workload laptop làm target release, không hạ mục tiêu sau đo.

### 6.3 Phương pháp đo bắt buộc

MAY chọn k6/Gatling/Locust theo đội ngũ; giữ script/manifest và versions trong repo. Load generator không cùng node với DB/API; đo network latency/rate thật và bảo đảm generator không bottleneck. Dùng open arrival-rate khi đo RPS để tránh coordinated omission; user-journey test dùng think time riêng.

Công bố p50/p95/p99, request và business transaction throughput, error/status mix, CPU/memory/IOPS/network, DB/lock/pool wait, replica/outbox lag, cache hit, queue age, dataset rows/bytes, topology/AZ/provider/region và chi phí. Test một cell chỉ cho phép công bố sức tải một cell. Muốn suy hệ thống nhiều cell MUST test gateway/control plane/hot-tenant/distributed consumers ở topology mục tiêu; không chỉ nhân tuyến tính kết quả.

MUST kiểm tra invariants và reconciliation sau load, không chỉ response latency. Nếu chạy ít dòng hoặc ít phút hơn profile, ghi “partial benchmark”, không báo đạt scale requirement. Tối ưu rồi chỉ rerun profile bị ảnh hưởng và dependent checks cần thiết; không chạy vô hạn test đã pass khi không có thay đổi liên quan.

## 7. HA/DR và dữ liệu

Runbook MUST bao gồm: trigger/owner, fencing, backup/KMS access, failover route, degraded mode, kiểm tra ledger/source/outbox, external payment/e-invoice reconciliation, communication và rollback/failback. System restore không được tự phát lại mọi payment/webhook mà không kiểm tra side effect ngoài hệ thống.

| Scenario | Evidence |
|---|---|
| Process/node/primary crash | Commit acknowledgement trước/sau, writer election, data check và RTO |
| Mất một AZ | Quorum/fencing, replica positions, lỗi/thời gian phục hồi và RPO |
| Mất region | Thời điểm failover, replication lag thực, residency và failback |
| Logical corruption | Restore PITR vào môi trường cô lập, xác định cutoff và reconcile |
| Ransomware/credential loss | Immutable backup/off-account access, KMS recovery và quyền truy cập |
| Tenant relocation | Snapshot/catch-up/freeze/cutover/routing version và no old-writer writes |
| Bad deploy/schema | Mixed-version compatibility, rollback rehearsal (mọi release), canary rollback (từ E/T) và backfill resume |

RPO đo bằng acknowledged business commits/watermark, không chỉ thời điểm file backup. RTO đo tới khi nghiệp vụ đã xác minh sử dụng được, không chỉ process khởi động. Mục tiêu exercise theo cadence do BIA chốt; đề xuất restore mẫu hàng tháng, failover hàng quý, region DR tối thiểu mỗi 6 tháng hoặc sau thay đổi lớn, tùy scope/hợp đồng.

## 8. Release gates và traceability

Scope và tải đã được agent chọn theo ủy quyền tại [release manifest](release-manifest.json), [workload manifest](workload-manifest.json) và [ERP-DECISIONS](ERP-DECISIONS.md). Code/test/evidence của manifest đều planned/not_run tại thời điểm lập plan. G0 giữ pending tới review/spike/formative thật; chuyên môn pháp lý phải xác minh trước statutory activation/phát hành. Không kéo thiếu credential hoặc chưa có khách pilot thành lý do yêu cầu người dùng chọn lại toàn bộ nghiệp vụ, cũng không dùng ủy quyền để tự ký kết quả chưa có.

G0 là readiness/design review. G1–G6 dưới đây là acceptance criteria được tích lũy và **chỉ thực thi/đánh giá sau code complete của release tương ứng** (§0), không là yêu cầu chạy test giữa chừng trong một release. G7 tổng hợp kết quả và quyết định readiness, không tự cấp quyền deploy.

Gate mapping tích lũy và regression/G6/G7 cho mọi release theo REQUIREMENTS §7; phần G2 S2 bao gồm UAT-21..23 và WEB tier S, không chỉ SEO. Mọi check X-01..17/ALG/V-* áp dụng trong scope phải có gate/owner trong test manifest; các ID được nêu tại §8.1 là tập tối thiểu, không thay nghiệm thu riêng của từng catalog ID.

| Gate | Owner phê duyệt chuyên môn | Bằng chứng tối thiểu |
|---|---|---|
| G0 — Discovery | Product/domain/finance/security/platform | OQ chốt cho scope đầu; ADR; process/posting/country matrix |
| G1 — Foundation | Tech lead/security/finance | Tenant escape, RLS/pooling, transaction/idempotency, backup restore |
| G2 — Small | Pilot owner/chief accountant/tax | UAT-01, 02a, 03–08, 09a, 10, 11 phần trong scope (§8.1), INT-11 (số dư đầu kỳ/cutover SME), opening balances và close sign-off |
| G3 — Mid-market | Vertical owner/controller/QA | UAT-02 đầy đủ (budget), UAT-09 đầy đủ (chuyển tài sản), MRP/cost/project/HR/payroll UAT theo scope, reconciliation |
| G4 — Enterprise | Group controller/security/localization | ICO/CON golden dataset, ownership/FX/SoD/country sign-off |
| G5 — Data/integration | Integration/data owners | Contract/replay/CDC tests, source-target reconcile, migration rehearsal |
| G6 — Scale/resilience | SRE/DBA/security/product | Full dataset/load/soak, noisy neighbor, cost và HA/DR evidence |
| G7 — Tier 1/release | Program owner + các owner chuyên môn | UAT scope, audit gaps, upgrade/cutover/rollback, on-call/support |

### 8.1 Exit criteria, severity, waiver và evidence

Gate pass chỉ khi mọi tiêu chí MUST dưới đây đạt trên **build/version/data manifest đã ghi**; không đổi ngưỡng sau khi đo để hợp thức hóa. Nhãn `[S1]/[S2]/[M]/[E]` là release chứa capability của check: check chỉ bắt ở gate của release đó (và regression ở release sau), không bắt ở release sớm hơn.

| Gate | Test/UAT/check gắn | Exit criteria đo được |
|---|---|---|
| G1 | [S1] V-SEC-01/02, V-ACC-01/02/06/07, V-ARC-01, V-EVT-01, UAT-06, UAT-17; X-01, X-03, X-05, X-06, X-10, X-12, X-13, X-17 (shell, keyboard, a11y, config isolation); V-SCM-01. [M] X-08 (CFG-09 tier M; không bắt ở G1 của S) | 0 Sev1/Sev2 mở; 100% tenant-escape/IDOR case pass; 100% V-ACC/V-SEC pass; backup restore thành công và đối soát khớp; X-03 và config isolation (X-06) không Sev1/Sev2 |
| G2 | [S1] UAT-01, 02a, 03–08, 09a, 10; UAT-11 phần xuất file thanh toán ngân hàng (lát S1 CAS-06); INT-11; V-NUM-01, V-TAX-01..05, V-PRV-01; X-02, X-04, X-15 (UX task completion); G6 ở quy mô target của S. [S2] UAT-21..23 (CRM/BIA/BHXH), X-09 và nghiệm thu mọi WEB tier S. [M] UAT-11 phần gửi/callback/uncertain outcome (CAS-06/07 ngoài lát S1); X-07 (CFG-04/05); X-16 (WMS-02/SVC-05/RET-05) | 100% V-ACC và UAT trong scope pass; golden fixtures §4.1 khớp tuyệt đối; V-TAX do tax owner ký; opening balance khớp count/hash/tổng tiền; X-02 completion ≥90%, 0 lỗi wrong-company/money; 0 Sev1/Sev2 mở |
| G3 | [M] UAT-02, 09 (đầy đủ), 12–14; V-ACC regression; G1–G2 regression; G6 quy mô M | 0 Sev1/Sev2 mở; 100% UAT trong scope pass; reconcile GL = subledger/stock/asset; không regression G1–G2; SLO đạt ở L1–L3 cho quy mô M |
| G4 | UAT-15, 16; ICO/CON golden; V-CHA-01 (nếu có provider ngoài) | 0 Sev1/Sev2 mở; golden dataset hợp nhất khớp, được group controller ký; SoD/FX/ownership case pass; country sign-off của chuyên gia |
| G5 | UAT-18; V-MIG-01; contract/replay/CDC tests; V-DR-02 | 0 Sev1/Sev2 mở; source-target reconcile 100% (count/hash/tổng); parallel run ≥1 kỳ chênh lệch được giải thích; cutover downtime ≤ mục tiêu được chốt (mặc định đề xuất: SME ≤ 8 giờ ngoài giờ làm việc, E ≤ 24 giờ cuối tuần); contract tests pass ở version pin |
| G6 | [mọi release, theo manifest §6.2] UAT-19; L1–L8 theo scope; V-DR-01/02; V-CHA-01; UAT-20 phần primary/AZ/region/PITR. [E] UAT-20 phần tenant move, V-ARC-02 | 0 Sev1/Sev2 mở; đạt acceptance L1–L8 áp dụng theo manifest release; HA/DR đạt RPO/RTO §4.1 REQUIREMENTS hoặc BIA chặt hơn từ S1; reconcile đúng sau load, không split-brain. Thiếu profile bắt buộc → pending/failed, nhãn partial không cho pass; full-scale 1 tỷ rows/1 triệu account ở T |
| G7 | Tổng hợp G1–G6 của release; X-11 (ALG theo scope), X-14; threat model + pentest độc lập; rollback rehearsal; canary | 0 Sev1/Sev2 mở (Sev3 có waiver); **rollback rehearsal bắt buộc mọi release**; canary bắt buộc từ release E/T (OPS-09 tier T); runbook/on-call/support sẵn sàng; pentest finding critical/high đã xử lý |

**Severity.** Sev1: sai tiền/số liệu posted, leak tenant/company, mất dữ liệu, split-brain, không phục hồi được. Sev2: chức năng chính của scope hỏng hoặc sai không có workaround, vi phạm bất biến V-*, SLO gate không đạt. Sev3: lỗi có workaround an toàn, không ảnh hưởng tiền/quyền/dữ liệu. Sev4: cosmetic/tài liệu.

**Waiver.** Sev1/Sev2 không được waiver để pass gate. Sev3 và gap không bắt buộc cần waiver có: mô tả rủi ro, owner xử lý, hạn xử lý cụ thể, ký chấp nhận rủi ro bởi owner chuyên môn của gate **và** security/finance owner khi chạm quyền/tiền, ghi vào evidence. Waiver hết hạn tự động thành blocker của release kế tiếp.

**Evidence.** Lưu trong kho evidence bất biến/có kiểm soát truy cập của tổ chức, gắn release/build/manifest/ID; chứa log kiểm thử đã lọc secret/PII, báo cáo, ảnh chụp có version, ký duyệt. Thời hạn giữ: tối thiểu theo thời hạn lưu chứng từ kế toán áp dụng cho evidence gắn dữ liệu tài chính (chuyên gia pháp chế xác nhận) và ≥3 năm cho evidence kỹ thuật khác — đề xuất, chưa phải quy định đã xác minh.

Một owner có thể phụ trách nhiều gate trong tổ chức nhỏ nhưng không được bỏ SoD quan trọng. “Sign-off” ở đây là kiểm soát sản phẩm/nghiệp vụ khi triển khai, không yêu cầu người dùng duyệt lại mọi thao tác lập tài liệu trong phiên này.

Mỗi release có bảng traceability dưới đây; agent tạo các dòng cho **mọi ID trong scope**, không để ví dụ dưới đây như evidence đã hoàn thành:

| Requirement/ID | Release/task | Design/ADR | Code/migration | Tests | Evidence | Owner/status |
|---|---|---|---|---|---|---|
| Ví dụ FIN-04 | Chưa triển khai | ADR-004 pending | Chưa có | V-ACC-01/02, UAT-01/06 | Chưa chạy | Finance/engineering — planned |

### 8.2 Test manifest và coverage hai chiều

Test manifest là file có phiên bản trong repo, mỗi dòng: `test_id`, `loại` (unit/integration/contract/E2E/security/perf/UAT/X-check), `ID catalog/requirement/V-*/UAT-* được phủ`, `release`, `gate`, `lệnh/môi trường`, `owner`. Báo cáo coverage **hai chiều**: (1) ID scope chưa có test/evidence nghiệm thu bắt buộc → blocker gate, không waiver để bỏ MUST; (2) test chưa map ID → map về requirement/harness/constraint có ý nghĩa hoặc ghi lý do helper. Không đòi mỗi helper test một capability giả, không dùng test rỗng để lấp coverage.

Trong giai đoạn coding, tiến độ đo bằng “**code complete + test prepared**” theo từng ID (không dùng số test đã chạy); trạng thái `Implemented — tests pending` khác `DONE — accepted`.

## 9. Template handoff cho agent

```text
Task: <tên và ID catalog>
Release/tier/phase: <scope đã giao>
Đọc bắt buộc: <đoạn requirements, architecture, catalog, verification>
Được sửa: <file/module>; không sửa: <phạm vi khác>
Input/precondition/actor: <nghiệp vụ và quyền>
Flow/states/errors: <happy path + ngoại lệ>
Data/contract: <schema, precision, API/event version>
Effects: <journal/stock/tax/external; invariant>
Acceptance: <input → kết quả cụ thể + deny/concurrency/retry cases>
Checks: <lệnh và môi trường phù hợp>
Migration/rollback: <nếu có>
Sequencing: code complete toàn bộ release → test tập trung; không test sớm (ngoại lệ §0).
Trả về: diff summary, file/vị trí, check thực chạy, exit code, evidence, gap.
```

Agent MUST kiểm tra trạng thái repo trước sửa và giữ thay đổi không liên quan của người dùng. Chỉ giao subagent khi có phần độc lập đủ lớn và runtime/chỉ dẫn cho phép; truyền tối thiểu context, scope file và yêu cầu nguồn. Không dùng báo cáo agent khác làm bằng chứng test nếu chưa đối chiếu artifact/kết quả thực.

## 10. Trạng thái hiện tại

Tại thời điểm phát hành bộ plan: chỉ hoàn thành tài liệu và research công khai. Chưa có schema/app/API, customer discovery, benchmark, pentest, legal sign-off hoặc DR exercise. Các kiểm tra nội dung/link/ID của tài liệu được báo riêng trong phản hồi bàn giao; chúng không chứng minh phần mềm ERP đã đáp ứng các gate.

## 11. Final checks bổ sung cho UI/UX, config, SEO và maintainability

Chạy tại đợt verification của release. Map từng check đến UXD/CFG/WEB và capability nghiệp vụ liên quan; không cộng các check này vào feature count.

| Check | Điều kiện bắt buộc |
|---|---|
| X-01 — Visual | 1440/1024/390px, Vietnamese long labels, dense/comfortable, tiền lớn/âm/zero, states hover/focus/error/disabled; design tokens thống nhất |
| X-02 — Usability | 5 task chuẩn, nhóm role đại diện; completion ≥90% target, ghi thời gian/lỗi và 0 critical wrong-company/money action; không chỉ survey “đẹp” |
| X-03 — Accessibility | Keyboard/screen reader/focus/contrast/zoom/reduced-motion và virtualized grid fallback; automated scanner không thay manual task checks. Ma trận tối thiểu: Chrome/Edge/Firefox/Safari bản hỗ trợ; desktop, tablet, điện thoại iOS/Android đại diện; assistive tech NVDA (Windows), JAWS (Windows), VoiceOver (macOS/iOS); máy quét barcode (HID keyboard-wedge và camera) cho WMS/POS khi trong scope |
| X-04 — UI speed | p75 LCP/INP/CLS theo budget; warm/cold route, typing, 100 rows/100 lines, bundle/DOM/network; field/lab phân biệt |
| X-05 — State safety | Save/approve/post/payment timeout/unknown, double-click, back/forward/company switch và conflicting edits; không optimistic financial success |
| X-06 — Config | Scope/precedence/guardrails, schema/domain errors, concurrent publish, maker/checker, approval bound checksum/scope/effectivity và sửa sau duyệt buộc duyệt lại, scheduled effective date, cache invalidation, rollback mới và historical snapshot |
| X-07 — Dynamic field/rule | Custom field type migration/index quota, hidden required fields, restricted data, sandbox/no-eval/time limits và client/server consistency |
| X-08 — Flags | Sticky rollout, kill switch propagation, flag bật không bypass permission/entitlement; secret không client/export/log |
| X-09 — SEO | Crawl public HTML/status/canonical/hreflang/sitemap/metadata/schema; noindex/robots interaction đúng, preview/search private không được publish |
| X-10 — Cache boundary | Authenticated → anonymous, tenant A→B, host/locale/preview/download/CDN/static payload; không private bytes/metadata vào public cache |
| X-11 — Algorithms | ALG-01..32 theo scope: golden/boundary/concurrency/deterministic replay, full-vs-incremental; solver/forecast so baseline và fallback |
| X-12 — Code architecture | Dependency direction, circular namespaces/module access, no controller business logic, no generic abstraction bypassing auth/state, OpenAPI compatibility |
| X-13 — DB configuration | Roles/RLS/pooling scope, TLS/secret/timeouts/durability/vacuum/WAL/slots/index/partition/migration/backup; measured limits, no blanket tuning values |
| X-14 — Completeness | 378 capability/39 module catalog tổng; release manifest chỉ scope được giao (manifest S1 MUST gồm lát S1 của OPS-06, IAM-04/05/06, WFL-02/04, INT-04, OPS-05, CAS-06, MDM-08, GRC-02); từng ID có code/schema/UI/API/job/policy/test/evidence hoặc not-in-scope rõ |
| X-15 — Đa ngôn ngữ vi/ja/zh-TW/ko/en, nhập liệu và in ấn | Đủ 5 locale từ S1, mặc định vi; key/placeholder/plural/select đầy đủ; menu/route/breadcrumb/form/error/a11y và `html.lang` đúng locale, không key thô hoặc fallback che bản dịch thiếu; zh-TW phồn thể Đài Loan. Định dạng/parse số/ngày/tiền theo locale, cảnh báo nhập nhằng; chuyển locale giữ giá trị decimal/ISO/currency/draft, company switch lấy đúng locale/scope; font CJK/Unicode và IME Việt/Nhật/phồn thể/Hàn không bị shortcut chặn; lập chứng từ 10 dòng không dùng chuột. Giữ kiểm số tiền bằng chữ VN, tìm không dấu/collation và PDF A4/A5 font nhúng/template version theo country pack VN (EXPERIENCE §6.1–6.4) |
| X-16 — Offline | WMS-02/SVC-05/RET-05: dữ liệu/khóa tối thiểu, logout/đổi company xóa scope; revoke online chặn sync ngay, offline chỉ nhận khi kết nối lại. Thử lease hết hạn khi mất mạng, mất khóa/restart/clock tampering; không tuyên bố remote wipe tức thời offline; conflict/stock-risk và quyền server khi sync (EXPERIENCE §6.5) |
| X-17 — Harness | H1-01..09 (BLUEPRINT §8.1) bật trên CI và agent; mỗi rule có case vi phạm mẫu bị chặn; không rule nào bị tắt/allowlist mà thiếu ADR hoặc quyết định người dùng; báo cáo traceability H1-08 không còn ID mồ côi |

Khi baseline UX/performance chưa đạt, ghi gap và sửa theo priority, không đổi threshold sau đo để hợp thức hóa. Các screenshot/evidence phải chỉ rõ build/version/data/context; không dùng ảnh mockup làm bằng chứng chức năng chạy.

**X-15 bổ sung 15/12/2026:** trong coding chỉ kiểm tra tĩnh resource key/placeholder coverage, mã locale/allowlist server-client-config và hardcoded label; không chạy sản phẩm để kiểm dịch. Sau code complete toàn release tại WP-10, chạy ma trận `vi/ja/zh-TW/ko/en` trên UI của capability thuộc scope: chọn/lưu cấu hình đúng quyền, reload/chuyển company, route/workspace/validation, số/ngày/tiền (0/âm/lớn/decimal chính xác), đổi locale khi draft đang nhập, fallback, IME, keyboard/screen reader và viewport 390/1024/1440px. Evidence ghi build, capability/flow, locale, dataset và kết quả từng check; review chất lượng bản dịch bởi người đọc được ngôn ngữ tương ứng, chuỗi pháp lý cần owner duyệt. Chưa có evidence thì ghi pending/not_run; không dùng build pass thay nghiệm thu. Public WEB-07 kiểm theo tier/release riêng.
