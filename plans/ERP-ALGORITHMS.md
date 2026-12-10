# Required specification — thuật toán và chính sách tối ưu ERP

Phiên bản 1.3.1, 07/12/2026. Mục đích: chọn thuật toán đơn giản có thể giải thích và kiểm chứng cho đúng nghiệp vụ. Không có thuật toán “hay nhất” cho mọi ERP; tối ưu MUST giữ invariant tài chính/isolation và được đo sau khi code xong toàn bộ release được giao (SEQ-01 của blueprint) theo [verification](ERP-VERIFICATION.md). Bộ yêu cầu gồm ALG-01..32.

Mỗi thuật toán có ID, mapping catalog, input/output, deterministic tie-break, exception, complexity/budget, policy version và dataset đối chiếu. Chức năng chưa nằm trong scope không tự kích hoạt dependency/model/solver. Toàn bộ bảng là **thiết kế đề xuất phải hiện thực theo gate**, chưa có performance evidence.

## 1. Thuật toán nền và đường nóng

| ID / chức năng | Baseline thuật toán và dữ liệu | Điều kiện/budget và nghiệm thu ở verification release |
|---|---|---|
| ALG-01 — FIN-03/04, CAS-07 | ACID + idempotency theo **toàn bộ ARCH-TXN-06**: claim transaction riêng, hash ở mọi trạng thái, owner token + lease, business transaction giữ khóa idempotency row tới commit; terminal response và business uniqueness độc lập TTL | Claim wait bounded, duplicate đang xử lý → `409` + `Retry-After`; stale owner không tạo/commit side effect, cleanup không ghi đè completed/claim mới; lease hết giữa transaction không tạo hai worker; commit unknown phải query status; cùng key khác payload → `422` |
| ALG-02 — INV-01/02, SAL-05 | Atomic compare-and-update hoặc row locks theo thứ tự stable: loại resource cố định (ARCH-TXN-05) rồi id tăng dần; optimistic version cho draft | Không oversell khi policy cấm; lock order cố định, bounded retry/backoff; không lock toàn tenant |
| ALG-03 — INV-06 | FIFO cost layers theo ordering key `(posting_date, seq)` (seq tăng đơn điệu cấp lúc post trong item/site); consume từng layer, audit lineage | Mỗi issue chạm k layers cần dùng, tránh scan toàn lịch sử. Chứng từ lùi ngày hoặc âm kho được bù: **recost forward** từ mốc `(posting_date, seq)` bị ảnh hưởng, tính lại tiêu hao các movement sau mốc theo thứ tự key, chênh lệch giá vốn ghi adjustment movement/journal ở kỳ đang mở (không sửa posted cost kỳ đã đóng); O(số movement sau mốc) cho item/site; checkpoint + idempotent rerun |
| ALG-04 — INV-06 | Bình quân theo phương pháp owner chọn cho mỗi cost book: **bình quân di động** (perpetual, cập nhật đơn giá sau mỗi nhập, cùng ordering key ALG-03), **bình quân gia quyền cuối kỳ** (periodic, tính đơn giá khi đóng kỳ kho rồi định giá xuất trong kỳ), hoặc **đích danh** (specific identification theo lot/serial, giá vốn = giá layer của lot/serial xuất); decimal numerator/denominator | Zero quantity/negative stock/return/FX/rounding có golden cases; backdate với bình quân di động dùng recost forward như ALG-03; không trộn hai phương pháp trong một cost book; đổi phương pháp chỉ từ kỳ mới theo policy |
| ALG-05 — WMS-04 | FEFO theo expiry → receipt date → stable ID; FIFO khi policy cho phép/no expiry | Exclude expired/hold; strict FEFO không bỏ layer bị lock để lấy layer mới mà thiếu exception policy |
| ALG-06 — FIN-10, CST-05, PUR-09 | Proportional allocation bằng decimal; largest remainder trên minor units khi phù hợp | Tổng allocation = nguồn; stable tie-break, negative amounts/zero drivers xử lý riêng; không dồn sai số âm tùy ý vào dòng cuối |
| ALG-07 — BIA-01, INT-02 | Keyset pagination trên scope + sort tuple unique/stable, cursor signed/scope-bound | Index theo query, tie-break ID, version/cutoff cho snapshot khi cần; không promise exactly-once browsing trên dữ liệu live đang đổi |
| ALG-08 — OPS-04 | Token bucket bounded + per-tenant concurrency semaphore và queue admission | Atomic distributed state khi chạy nhiều node; không dùng local limit giả là quota toàn hệ thống; 429/retry-after rõ |
| ALG-09 — OPS-05, INT-04 | Exponential backoff + jitter, lease/heartbeat, dead-letter và dedup/inbox | Retry budget theo operation; payment unknown phải query/reconcile trước resend; poison job không chiếm hết worker |
| ALG-10 — FND-08, OPS-07 | Tenant placement registry + weighted rendezvous hash MAY hỗ trợ gợi ý placement | Residency/capacity/override là ràng buộc; đổi hash không tự migrate/dual-write DB; routing có version/fencing |
| ALG-11 — BIA-02, EXT-06 | Cache-aside, TTL jitter, single-flight/request coalescing, bounded eviction | Key đầy đủ scope/policy version; chống stampede; số dư authoritative/permissions không phục vụ stale ngoài policy |
| ALG-12 — WFL-07, EXT-02 | DAG dependency/topological validation, typed side-effect-free rule evaluation | Cycle bị reject; O(V+E) chỉ áp dụng bước kiểm tra/sắp thứ tự DAG, không gán cho toàn bộ workflow engine |

## 2. Kế toán, thuế/lương, matching và khóa sổ

| ID / chức năng | Baseline | Giới hạn và nghiệm thu |
|---|---|---|
| ALG-13 — CAS-05, AR-02 | Matching bank theo currency + exact amount/reference/date window; chỉ auto-match khi unique và rule cho phép | One-to-one trước; ambiguous/fuzzy đưa suggestion. Split/many-to-many có bounded candidates và review, không brute-force mọi subset |
| ALG-14 — AR-04, AP-05 | Aging theo due date và as-of cutoff, fold opening + dated movements/allocations | Payment sau cutoff không sửa aging cũ; bucket boundary/timezone/unapplied cash có fixtures |
| ALG-15 — FIN-09/14, FIN-20 | FX conversion/revaluation theo account/transaction rate policy, decimal rounding (mặc định half-up, pack MAY override) và reversal/settlement deltas. Quy đổi từng dòng sang functional currency rồi round theo minor unit; journal MUST cân tuyệt đối trong functional currency theo từng company — chênh lệch làm tròn ghi một dòng vào tài khoản rounding cấu hình (Q8, PM-124); chênh lệch đánh giá lại cuối kỳ cấu hình ghi qua 413 rồi kết chuyển (PM-112/113) hoặc ghi thẳng 515/635 (PM-114, TT99), mặc định theo ERP-POSTING-MATRIX.md (Q4); journal đa tiền tệ không bắt buộc cân theo transaction currency, journal đơn tiền tệ thì bắt buộc (ADR-004) | Lưu source rate/type/date/version và quote basis/direction; realized/unrealized không tính trùng; không dùng rate hiện tại để rewrite quá khứ; dòng rounding có ngưỡng cảnh báo (vượt ngưỡng là lỗi rate/policy, không tự hấp thụ) |
| ALG-16 — CON-01/09 | Ownership graph versioned + cycle validation, consolidation order theo policy/structure | Ownership gián tiếp/cross-holding/NCI không chỉ nhân phần trăm tùy ý; chuyên gia xác nhận method và fixtures |
| ALG-17 — CON-05/06 | Partner matching, elimination rules và unrealized-profit roll-forward theo nguồn | Không chỉ sum trial balance; rerun idempotent, realized/unrealized/FX/residual có version và reconciliation |
| ALG-18 — FIN-11, CST-08 | Close dependency DAG + checkpointed batches + deterministic reconciliation | Không bypass blocking exceptions; incremental/batch result bằng full recomputation trên golden dataset |
| ALG-29 — TAX-01/02, SAL-06, AP-10 | Tính VAT theo dòng: giá chưa thuế (base × rate) hoặc giá gồm thuế (tax = gross × rate / (1 + rate), base = gross − tax); chiết khấu dòng/chứng từ giảm base trước thuế theo policy (chiết khấu chứng từ phân bổ về dòng bằng ALG-06 theo base); làm tròn **theo dòng** hoặc **theo chứng từ** (tổng base theo tax_code × rate rồi round, chênh lệch phân bổ về dòng bằng largest remainder) do country pack chọn | Tổng dòng = tổng chứng từ sau rounding; nhiều thuế suất/không chịu thuế/0% tách nhóm; rate theo ngày hiệu lực (TAX-01; VN: NQ204/2025 thuế suất 8% đến 31/12/2026 — theo RESEARCH §5.1 — chờ chuyên gia ký); golden cases pack VN được chuyên gia duyệt; không tự suy thuế suất |
| ALG-30 — AST-03/04, AST-09 | Khấu hao: đường thẳng; số dư giảm dần có điều chỉnh (hệ số theo thời gian sử dụng, chuyển sang đường thẳng khi khấu hao đường thẳng trên giá trị còn lại ≥ số dư giảm dần); theo sản lượng; tính theo ngày (số ngày sử dụng trong kỳ/số ngày kỳ) cho tăng/giảm giữa kỳ. Phân bổ CCDC/242 dùng đường thẳng theo kỳ | Lũy kế không vượt nguyên giá − giá trị thu hồi; kỳ cuối nhận phần còn lại; thay đổi useful life/giá trị tính tiếp từ kỳ thay đổi (prospective), không sửa kỳ đã đóng; rerun idempotent (AST-04) |
| ALG-31 — PAY-03, PAY-09, TAX-11 | TNCN biểu lũy tiến từng phần (VN: biểu 5 bậc theo Luật 109/2025, áp dụng cả năm 2026): thu nhập tính thuế = thu nhập chịu thuế − giảm trừ gia cảnh (bản thân 15,5 triệu, người phụ thuộc 6,2 triệu/tháng) − BHXH/BHYT/BHTN bắt buộc; thuế = Σ (phần thu nhập trong bậc × thuế suất bậc). BHXH/BHYT = min(lương đóng, 20 × lương cơ sở hiệu lực theo ngày: 46,8 triệu trước 01/7/2026, 50,6 triệu từ 01/7/2026 theo NĐ161/2026) × tỷ lệ; BHTN = min(lương đóng, 20 × lương tối thiểu vùng, NĐ293/2025) × tỷ lệ; tỷ lệ đóng chi tiết chưa xác minh; mọi bậc/tỷ lệ/trần/giảm trừ lấy từ rule pack có hiệu lực theo kỳ, không hardcode — theo RESEARCH §5.1 — chờ chuyên gia ký | Golden cases ranh giới bậc, đổi mức trần/giảm trừ giữa năm, quyết toán năm (TAX-11) khớp tổng khấu trừ tháng; rounding theo pack; không hardcode bậc/tỷ lệ; chuyên gia xác nhận |
| ALG-32 — CST-05, FIN-10 | Phân bổ chi phí bộ phận phục vụ: **bậc thang** (step-down, thứ tự bộ phận cấu hình, bộ phận đã phân bổ không nhận lại) hoặc **reciprocal** (giải hệ phương trình tuyến tính tổng chi phí sau trao đổi qua lại, Gauss/LU decimal hoặc lặp tới hội tụ có ngưỡng) rồi phân bổ ra bộ phận sản xuất bằng ALG-06 | Tổng phân bổ = tổng nguồn trên minor units; ma trận suy biến/không hội tụ báo lỗi, không tự chọn; simulation không ghi sổ (CST-05); kết quả deterministic theo policy version |

Ví dụ largest remainder: nguồn 100 minor units, ba driver bằng nhau → 34/33/33 theo stable tie-break; không 33/33/33 làm mất một đơn vị. Trường hợp source âm phải có symmetric allocation policy và proof tổng; không giả mọi khoản đều dương. Thuật toán không quyết định thuế suất hoặc chính sách kế toán.

## 3. Planning, forecast và scheduling

| ID / chức năng | Baseline | Điều kiện nâng cấp |
|---|---|---|
| ALG-19 — PLN-03, CST-03 | BOM DAG explosion + low-level codes/netting (on-hand + scheduled receipts − allocations − safety stock)/lead-time offset/lot-sizing theo calendar. Chế độ regenerative (tính lại toàn bộ) và net-change (chỉ item có thay đổi từ lần chạy trước và các cấp dưới) | Kiểm tra cycle, alternate, effectivity, multi-UOM; pegging đầy đủ. Chạy trên snapshot nhất quán (một transaction snapshot/as-of watermark) để giao dịch song song không làm lệch kết quả; net-change định kỳ đối chiếu với regenerative trên golden dataset. Không coi BOM traversal là toàn bộ MRP |
| ALG-20 — PLN-01, EPM-01 | Seasonal naive làm baseline; ETS/Holt-Winters cho chuỗi phù hợp [T26] | Rolling-origin backtest, tránh leakage; MASE/WAPE hoặc metric hợp lệ khi denominator zero; benchmark theo SKU/site/horizon |
| ALG-21 — PLN-06, MFG-02 | Earliest-due-date/priority heuristic với resource/calendar/setup/precedence constraints | Không hứa lịch tối ưu. Chỉ thêm CP-SAT/OR-Tools [T25] khi heuristic không đạt KPI; đặt time/memory limit và optimality gap/status |
| ALG-22 — PLN-08, SCM-08 | Rule-based shortage allocation theo priority/commitment/date và explicit fairness | Không vi phạm contract/ownership; tie-break và giải thích được; optimizer nâng cao cần objective/constraints được owner duyệt |
| ALG-23 — SCM-01, SVC-04 | Dispatch theo skill/region/time windows, earliest feasible assignment | Routing/VRP solver chỉ khi scope có logistics tối ưu; công bố feasible/optimal/infeasible/time-limit, không tự thay cam kết khách |
| ALG-24 — INV-05, WMS-06 | ABC theo annual usage value, kết hợp risk/criticality/expiry để xếp cycle count | Threshold cấu hình/versioned; vật tư critical không bị bỏ vì giá trị thấp; không suy ABC từ doanh thu nếu policy khác |

Forecast model chỉ được dùng khi tốt hơn baseline ngoài mẫu theo metric đã chốt và vận hành được drift/fallback. ARIMA/ML/transformer không là mặc định chỉ vì mới. Dữ liệu ít/chuỗi zero-heavy/intermittent demand phải có method phù hợp hoặc human forecast, không ép mọi SKU vào Holt-Winters.

Solver scheduling là tác vụ async, có cancel và publish được duyệt. Kết quả scenario không tự rewrite released orders. Chỉ dùng dependency solver khi có ADR/license/security/resource budget; không cài thêm vào core API cho mọi tenant.

## 4. Search, anomaly và cấu hình

| ID / chức năng | Baseline | Điều kiện kiểm soát |
|---|---|---|
| ALG-25 — DOC-04, EXT-06 | Exact code/reference trước; PostgreSQL FTS/trigram khi extension được duyệt; OpenSearch BM25 nếu scale/relevance cần | PostgreSQL mặc định không được mô tả như BM25. Normalize Unicode có chủ đích, giữ original, test tiếng Việt/code/typo và ACL trước ranking/snippets |
| ALG-26 — GRC-07, EXT-07 | Explainable threshold/rule anomalies trước, statistical model khi có dữ liệu gán nhãn/evaluation | Precision/recall/false-positive budget theo use case, human review, model/version/provenance; không tự kết luận fraud hoặc quyết định HR |
| ALG-27 — CFG-02/03 | Typed key resolution theo deterministic precedence + guardrails/deny-wins được định nghĩa từng key | Unknown key/merge conflict fail rõ; không random override, không eval tùy ý; trace resolved value và nguồn cho admin có quyền |
| ALG-28 — CFG-09 | Stable hash tenant/flag/salt cho rollout; weighted cohorts theo plan | Cùng tenant có assignment ổn định; emergency kill switch bounded propagation, không biến flag thành quyền truy cập |

Vector/hybrid search MAY áp dụng cho tài liệu ngôn ngữ tự nhiên sau POC retrieval quality và chi phí. Kết quả phải lọc ACL/PII trước cấp cho model và sau retrieval theo thiết kế; embedding cũng là dữ liệu nhạy cảm. Không dùng semantic similarity cho account number, số tiền hoặc business reference thay exact matching.

## 5. Policy về tối ưu và tính xác định

MUST ưu tiên: invariants → query/index/data access → batching/projections → caching → cell/resource isolation → distributed algorithm khi có trigger. Không đổi durability/security để làm chỉ số đẹp. SQL EXPLAIN và performance tests chỉ chạy trong verification của release theo SEQ-01 (spike P0 thu nhỏ chỉ làm evidence chọn ADR, không thay đo thật); trước đó chuẩn bị scripts và design estimates, không gọi estimates là đo thực.

Thuật toán tính tiền/cost/FX/allocation MUST deterministic với input/policy version cố định. Không dùng random/sampling không seed trong calculation authoritative. Tỷ lệ/tolerance/priority/calendar đưa vào config có kiểm soát; quyết định pháp lý không được “học tự động” rồi áp dụng không duyệt.

Mỗi operation dài có checkpoint/idempotency/cancel; chunk size giới hạn theo lock/IO budget. Parallelize các partition/tenant độc lập sau phân tích dependencies; không chạy vô hạn task song song hoặc một transaction khổng lồ. Quota bảo vệ tenant khác và còn headroom cho close/payment thiết yếu.

## 6. Hợp đồng triển khai và nghiệm thu thuật toán

Agent MUST ghi trong task: ALG-ID + catalog ID, input schema, policy/effective date, output và side effects, invariant, tie-break, budget/complexity giả định, fallback/error/timeout, audit và quan hệ với country pack. Có thể chuẩn bị fixtures/tests trong giai đoạn code nhưng **chỉ chạy sau khi toàn bộ release được giao code hoàn tất**.

Verification của release MUST đối chiếu: golden cases, boundary/zero/negative/overflow, concurrency/retry/out-of-order, ACL, full vs incremental, deterministic replay và performance/cost trên dataset phù hợp. Solver/forecast cần baseline comparison; model evaluation không được bỏ chỉ vì được gọi là AI.

Các ID ALG-01..32 là yêu cầu kỹ thuật cross-cutting, **không cộng vào số capability catalog**. Một implementation có thể dùng lại algorithm cho nhiều module nhưng vẫn kiểm tra policy/domain khác nhau.
