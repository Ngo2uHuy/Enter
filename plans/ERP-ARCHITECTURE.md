# Kiến trúc ERP bắt buộc khi triển khai

Trạng thái: baseline 1.4.1 ngày 07/12/2026; agent MUST tuân thủ invariant và [blueprint code/database/API](ERP-IMPLEMENTATION-BLUEPRINT.md). Đọc cùng [yêu cầu](ERP-REQUIREMENTS.md), [experience/config/SEO](ERP-EXPERIENCE.md), [thuật toán](ERP-ALGORITHMS.md), [catalog](ERP-FUNCTION-CATALOG.md), [verification](ERP-VERIFICATION.md) và [nguồn](ERP-RESEARCH.md). Theo SEQ-01 của blueprint: code complete toàn bộ **release theo tier** (S1 = P1 + lõi P2 + lát S1, S2 = phần tier S còn lại, M = P3, E = P4+P5, T = P6+P7 — định nghĩa ở REQUIREMENTS §7) trước test tập trung và gate của release đó; design/ADR/static checks/build làm trong coding. Ngoại lệ trước code complete theo SEQ-01 (i)–(iii): spike/POC kiến trúc thu nhỏ ở P0/đầu P1 trong `spikes/` (code bỏ đi, không merge) làm evidence chọn ADR-002/003/004/005/007/016, usability trên wireframe/prototype và static checks CI; spike không thay benchmark/gate. Ngoại lệ (iv) bảo trì runtime/bảo mật release đã phát hành theo BLUEPRINT §10. Chưa có benchmark chứng minh stack này nhanh nhất.

**Cập nhật theo ủy quyền 07/12/2026:** lựa chọn thiết kế đã chốt tại [ERP-DECISIONS](ERP-DECISIONS.md), scope/workload trong [release manifest](release-manifest.json) và [workload manifest](workload-manifest.json). Các câu hỏi lựa chọn cũ tham chiếu quyết định này; evidence/legal/vendor/runtime chưa có vẫn pending, không tự pass G0/gate hoặc cấp quyền production. S1 là release bắt đầu; không đổi SEQ hay thu nhỏ scope.

## 1. Kết luận lựa chọn công nghệ

**Baseline code: ASP.NET Core trên .NET 10 LTS, PostgreSQL bản vá còn hỗ trợ — code MUST tương thích PG17 và PG18 (không dùng tính năng chỉ có ở PG18, vd UUIDv7 sinh ở app thay `uuidv7()`), major production chốt tại ADR-005 ở G0 —, React + TypeScript; modular monolith với Clean Architecture vừa đủ/vertical slices, worker riêng và cell khi cần.** Spike P0 cung cấp evidence chọn ADR; POC/evaluation/benchmark đầy đủ chạy trong verification của release sau code complete release đó. PostgreSQL 19 và .NET 11 là các major mới nhất được trang chính thức liệt kê tại thời điểm nghiên cứu; “mới nhất” không tự động đồng nghĩa phù hợp nhất cho ERP tài chính [T01–T03].

Chọn .NET/PostgreSQL vì cần decimal, ACID, kiểm soát transaction rõ, SQL mạnh, ecosystem và thời gian vận hành dài. Đây là đánh giá phù hợp cho bài toán, không phải kết luận hiệu năng từ benchmark chưa chạy. ADR-002 đã accepted (.NET 10 LTS); Java LTS + Spring Boot là phương án đã cân nhắc, không POC lại; chỉ mở lại bằng ADR mới nếu có bằng chứng trái ngược. Không viết lại đội ngũ chỉ để theo stack mới.

### 1.1 Ma trận công nghệ và thời điểm đưa vào

| Thành phần | Baseline | Lý do / điều kiện bắt buộc | Giai đoạn |
|---|---|---|---|
| ERP private web | React + TypeScript + Vite; shadcn/ui + shared tokens; TanStack Table/Virtual và TanStack Query; React Hook Form/Zod | Pattern grid/form/keyboard/i18n theo ERP-EXPERIENCE; pin license/versions, server enforce validation và money decimal | P1 |
| Public web/SEO | Next.js supported stable; SSG/SSR/ISR theo content, public CMS projection riêng | Indexability/canonical/sitemap/hreflang/CWV; private app/data không vào static build/public CDN cache | P1/P5 |
| Dynamic config | Typed registry/JSON Schema, revision/effectivity/scope/approval; OpenFeature MAY dùng cho flags | Không eval; guardrails và current authorization; rollback version mới, policy snapshots cho lịch sử | P1/P3 |
| Transaction API | ASP.NET Core .NET 10 LTS | Nguồn T02 xác nhận còn supported; dependency/SBOM và bản vá phải theo dõi. .NET 10 LTS hết hỗ trợ 14/11/2028: milestone nâng lên LTS kế tiếp (cùng EF Core/Npgsql) trước mốc đó theo blueprint §10 | P1 |
| ORM/query | EF Core 10 + Npgsql EF provider 10; SQL trực tiếp cho query nóng khi có bằng chứng | T03/T04 xác nhận release; MUST kiểm tra matrix .NET/EF/Npgsql/PostgreSQL/provider tại G1, không nâng major tự động | P1 |
| OLTP | PostgreSQL18 trên CloudNativePG tại FPT Cloud VN theo ADR-005; code/SQL tương thích PG17+18, UUIDv7 sinh ở app | Không giả provider có managed PG18; support/extension/operator/PITR/HA kiểm chứng theo version pin. PG17 managed chỉ khi amendment ADR có evidence | P1 |
| Connection pooling | PgBouncer hoặc managed pooling tương thích | Tổng pool bounded theo cell; transaction pooling phải test tenant context/session state. PgBouncer transaction mode ≥1.21 và cấu hình `max_prepared_statements` nếu Npgsql dùng auto-prepare | P1 nếu cần; bắt buộc trước scale |
| Identity | Keycloak self-hosted tại VN, shared realm/cohort, theo ADR-016 đã chọn | OIDC/OAuth2, SAML; MFA/SSO; ứng dụng vẫn sở hữu policy nghiệp vụ. Một realm mỗi tenant không là mặc định ở 10.000 tenant | P1 |
| Cache/rate limit | Valkey hoặc managed cache tương thích | Bắt buộc từ P2 cho rate limit/admission và state phân tán (ALG-08, OPS-04) khi chạy nhiều node; cache-aside bounded TTL chỉ thêm khi đo thấy lợi ích. Không là ledger hoặc nguồn số dư | P2 (rate limit/state); cache P2/P6 |
| Files | S3-compatible object storage + metadata PostgreSQL | Versioning, encryption, scanning, presigned URL có hạn. Managed service được ưu tiên nếu đáp ứng residency | P1 |
| Job/outbox | Worker .NET + PostgreSQL outbox và job state bền vững | Lease, retry, idempotency, dead-letter, backpressure. Không cần Kafka cho mọi deployment nhỏ | P1 |
| Long workflow | Temporal nếu workflow chạy nhiều giờ/ngày, cần durable execution | Workflow deterministic; activity idempotent; version/replay tests. Temporal không phải BPMN engine [T08] | P3 khi có trigger |
| Event backbone | Managed Kafka khi nhiều consumer, cần replay/ordering và lưu lượng đủ lớn | Transactional outbox → broker; không có “exactly-once xuyên mọi hệ thống” [T07] | P5 (đường OLAP mặc định); mở rộng P6 theo số đo |
| Search | PostgreSQL search trước; OpenSearch khi cần relevance/facets/scale chuyên biệt | Bắt buộc tenant/company/field ACL ở index và query; dữ liệu eventual consistency | P2 hoặc P5 |
| Analytics | ClickHouse cho operational OLAP, hoặc cloud warehouse tương đương qua ADR-008 | Mặc định outbox → Kafka → ClickHouse để đạt freshness p95 ≤60s; CDC/logical decoding là phương án dự phòng. Column-oriented analytics; không thay transactional ledger [T09]. Reconcile aggregate và watermark | P5 |
| Lake/archive | Object storage + Parquet; Iceberg nếu cần lịch sử lớn/schema evolution | Có retention/lineage; không bắt buộc dựng data lake từ P1 | P5/P6 theo nhu cầu |
| Runtime | Containers; managed container platform trước; Kubernetes cho nhiều cell/service | K8s mang chi phí vận hành; chỉ thêm khi SRE đủ và rolling/autoscale/isolation có nhu cầu | P1/P6 |
| Observability | OpenTelemetry; Prometheus/Grafana hoặc managed tương đương | Traces/metrics/logs; sampling và cardinality budget; PII redaction [T12] | P1 |
| Delivery/IaC | CI/CD repo hiện có; OpenTofu/Terraform theo license/policy; secrets manager/KMS | IaC review, environment promotion, provenance/SBOM, không hardcode secret | P1 |

Không thêm Go/Rust/Node vào core chỉ để “tối ưu”: chỉ chọn khi một thành phần có yêu cầu đo được và ADR chứng minh ích lợi lớn hơn chi phí đa ngôn ngữ. Python MAY phục vụ data science ngoài đường ghi sổ. AI MAY hỗ trợ tìm kiếm/trích xuất, không tự quyết posting/payment/payroll.

### 1.2 So sánh các hướng kiến trúc

| Hướng | Phù hợp | Điểm cần đánh đổi | Quyết định baseline |
|---|---|---|---|
| .NET + PostgreSQL | Transactional business, đội có SQL/.NET | Quản trị schema/query và tenant context; không được dựa ORM để tự tối ưu | POC ưu tiên |
| Java LTS + Spring Boot supported + PostgreSQL | Đội Java, hệ sinh thái enterprise sẵn có | Footprint/GC/tuning phải đo bằng workload thật; không mặc định chậm hơn .NET | Đã cân nhắc trong ADR-002 (accepted .NET); chỉ thay bằng ADR mới |
| TypeScript backend | Đội full-stack TS, connector/edge | Decimal library/CPU-bound/report nặng cần thiết kế cẩn thận | Không là core mặc định khi chưa có lợi thế đội ngũ |
| Go/Rust | Connector, ingest hoặc engine CPU đặc thù | Domain ERP và decimal/report tooling; chi phí tuyển dụng/đa stack | Chỉ bổ sung có lý do |
| Oracle/SQL Server hoặc ERP vendor sẵn | Khách hàng đã có license, skill, yêu cầu vendor | Chi phí, portability, operating model; cần báo giá thật | Đưa vào build-vs-buy P0 |
| Distributed SQL | Cần transaction phân tán/geo đặc thù | Latency, lock/contention, SQL compatibility và cost; không chỉ vì row count | Chỉ POC khi cells PostgreSQL không đáp ứng yêu cầu đã chốt |
| MongoDB/document DB | Metadata linh hoạt hoặc projection độc lập | Không chọn mặc định cho GL/stock nhiều quan hệ | Không làm source of truth finance |
| Microservices mọi module từ đầu | Đội nhiều domain độc lập đã trưởng thành | Distributed transaction, vận hành, consistency, tracing | Chưa phù hợp P1/P2 |

Build-vs-buy MUST so sánh ít nhất một ERP enterprise có sẵn và một ERP open source theo đúng scope, licensing, localization, extension/upgrade, vendor benchmark và TCO 3–5 năm. Odoo/ERPNext có thể là đối chứng triển khai nhanh; SAP S/4HANA, Oracle Fusion, Dynamics 365 là đối chứng cấp enterprise. Không khẳng định sản phẩm nào chịu 1 triệu concurrent hoặc đáp ứng mọi yêu cầu khi chưa có bằng chứng và hợp đồng.

## 2. Topology theo giai đoạn

```mermaid
flowchart TD
    U[Web / mobile / partner] --> W[CDN + WAF + load balancer]
    W --> R[Gateway / tenant routing]
    R --> C1[Cell A - transactional API + workers]
    R --> C2[Cell B - transactional API + workers]
    R --> CD[Dedicated cell khi có nhu cầu]
    ID[Identity provider] --> R
    CP[Control plane - tenant placement / entitlement] --> R
    C1 --> P1[(PostgreSQL cell A)]
    C2 --> P2[(PostgreSQL cell B)]
    CD --> PD[(PostgreSQL dedicated)]
    C1 --> O[Object storage]
    C2 --> O
    P1 --> E[Outbox relay / event backbone khi cần]
    P2 --> E
    E --> A[Analytics / search / integrations]
```

P1/P2 chỉ cần **một cell** nếu tải cho phép. Trong cell, FIN/SAL/PUR/INV có module boundary rõ nhưng MAY dùng một database và một transaction khi cùng invariant. Schema ownership theo module; truy cập ghi cross-module qua application/domain contracts. Không ép database-per-service rồi dùng saga để bù một journal bị ghi dở.

Control plane quản lý provisioning, placement, plan, feature flags, billing và catalog country pack. Data plane xử lý dữ liệu nghiệp vụ. Control plane không chứa bản sao unrestricted mọi dữ liệu khách hàng. Gateway SHOULD cache routing an toàn để lỗi control plane không làm dừng toàn bộ tenant đang hoạt động.

**Global directory** trong control plane lưu ánh xạ tối thiểu identity/login → tenant/membership hint → home cell/routing_version, phục vụ login và routing; không chứa dữ liệu nghiệp vụ. Directory chứa định danh người dùng (PII) nên thuộc ma trận residency bên dưới: bản ghi tenant VN lưu tại VN hoặc chỉ giữ khóa giả danh ngoài VN khi pháp chế cho phép. Control plane cũng theo dõi schema version từng cell và release ring (xem §7).

Một tenant có **home region/cell** và duy nhất một writer tại thời điểm bình thường. Dedicated cell cho tenant lớn/khách cần isolation. Một tenant chứa nhiều company vẫn cùng ranh giới giao dịch trừ khi ADR riêng thiết kế khác. Không shard theo từng company trước khi giải quyết intercompany/consolidation. Tập đoàn đa quốc gia có yêu cầu residency khác nhau giữa các company do ADR-014 quyết định (xem §9).

Đa vùng mặc định là tenant được phân bổ về vùng cư trú và DR sang vùng được phép; không phải active-active ghi vào cùng ledger toàn cầu. Single-writer failover MUST có fencing để chặn split-brain.

**Residency Việt Nam.** Thiết kế G0 MUST có ma trận *loại dữ liệu × vị trí lưu/xử lý* (OLTP DB, backup/WAL archive, DR region, log/telemetry/trace, object storage, IdP/global directory, search/OLAP, AI/OCR provider, support tooling) và pháp chế xác minh bằng văn bản trước dùng dữ liệu production. Cho tới khi có xác nhận, mặc định dữ liệu tenant VN (kể cả backup, DR và log chứa PII) lưu tại VN; không gửi sang provider ngoài VN. Căn cứ cần chuyên gia xác minh hiệu lực: Luật An ninh mạng 116/2025 + NĐ333/2026 (thay NĐ53/2022), Luật BVDLCN 91/2025 + NĐ356/2025 (thay NĐ13/2023) — theo RESEARCH §5.1 — chờ chuyên gia ký; NĐ333/2026 và NĐ356/2025 chưa có nguồn chính thức.

## 3. Isolation và authorization

1. **MUST** lấy tenant/company context từ membership và token/session đã xác minh, sau đó kiểm tra resource ownership. Header, URL hoặc `tenant_id` trong payload không tự có thẩm quyền.
2. **MUST** áp dụng RBAC + contextual policy/ABAC cho company, department, warehouse, cost center, amount, ownership và field nhạy cảm. Deny-by-default; policy versioned; revoke phát sự kiện invalidation cache quyền ở mọi node/cell với propagation bounded, quyết định nhạy cảm (post/pay/approve) kiểm tra lại không dùng cache cũ. SoD MUST kiểm cả lúc cấp quyền (role assignment) và lúc giao dịch (maker ≠ checker theo instance). Engine authorization (tự viết/OPA/Cedar/OpenFGA) do ADR-015 chọn.
3. Shared tables MUST có `tenant_id`; bảng company-scoped có `company_id NOT NULL`. Foreign key/index/unique key MUST giữ phạm vi; dữ liệu tenant-shared phải được phân loại, không dùng NULL company như cửa sau.
4. PostgreSQL RLS MUST là lớp phòng thủ bổ sung cho shared tenant data, không thay application policy. DB role ứng dụng không là owner/superuser và không có `BYPASSRLS`; áp dụng `FORCE ROW LEVEL SECURITY` nơi cần [T05]. DDL/migration dùng role tách biệt. Bảng nhạy cảm (HR, payroll, bank account/payment, company bị restricted) MUST có thêm RLS theo `company_id` từ danh sách company được phép trong transaction context, không chỉ theo tenant. Với bảng partitioned, RLS đặt trên bảng cha và REVOKE truy cập trực tiếp partition con với role ứng dụng (truy vấn thẳng partition con bỏ qua policy của bảng cha).
5. Tenant context transaction-local, fail-closed khi thiếu; test reuse connection, rollback, retry, background job và PgBouncer. Không giữ tenant context session-global rồi trả connection về pool. Với EF Core: DbConnection/DbTransaction interceptor set `SET LOCAL`/`set_config(..., true)` cho tenant/company/principal ngay sau khi mở transaction; mọi read và write chạy trong transaction tường minh (kể cả query), không có đường truy vấn ngoài transaction để RLS fail-closed.
6. Cache keys, object keys/policies, search filters, analytics row policies, notification recipients và export tokens đều bao gồm scope. Search phải lọc cả quyền cấp field/document, không chỉ tenant.
7. Support access có ticket/reason, expiry, MFA/step-up, audit và user-visible trace theo policy. Break-glass không là quyền mặc định vĩnh viễn.
8. Cross-tenant hợp tác (supplier portal/marketplace) phải là explicit sharing contract/projection tối thiểu; không join trực tiếp dữ liệu không được phép.
9. RLS không tự che mọi side channel, constraint error hoặc quyền admin [T05]. Test lỗi unique/FK, timing và query reports; response lỗi không để lộ customer khác. Disclosure policy mặc định: resource ngoài tenant/company được phép trả `404`, không `403`, để không xác nhận sự tồn tại.

Isolation model baseline: shared database + RLS cho tenant nhỏ; dedicated database/cell cho tenant lớn hoặc yêu cầu hợp đồng. Schema-per-tenant chỉ chọn sau kiểm tra chi phí migration hàng nghìn schema. Lợi ích/noisy-neighbor và quota của từng model có tham chiếu T10.

## 4. Domain data và transaction

### 4.1 Quy tắc schema

- Domain tối thiểu: tenant/group/company/branch, membership, party, item/UOM, location/warehouse, currency/exchange rate, ledger/account (CoA)/dimension, tax code, period, numbering counter, document/line, stock movement/reservation, journal/line, tax fact, payment/allocation, intercompany pair, consolidation run và audit/outbox. Thuật ngữ thống nhất là **ledger**; “book” chỉ là alias cũ của ledger (sổ tài sản AST “asset book” là khái niệm riêng).
- IDs đã chọn UUIDv7 sinh ở app (ADR-013/ERP-DECISIONS); ID không thể đoán không thay authorization. Số chứng từ không lấy UUID làm số hóa đơn.
- **Số chứng từ.** Loại chứng từ pháp lý bắt buộc liên tục không khoảng trống (hóa đơn, phiếu thu/chi, phiếu kho theo pack…) MUST KHÔNG dùng PostgreSQL SEQUENCE (sequence không transactional, rollback tạo gap). Dùng bảng counter `(tenant, company, doc_type, series/ký hiệu, period)` khóa dòng (`SELECT … FOR UPDATE`), cấp số lúc post/issue trong cùng transaction với chứng từ; retry idempotent trả lại đúng số đã cấp. Loại không bắt buộc liên tục MAY dùng sequence. POS offline (RET-05) nhận trước block số theo thiết bị/ca; số không dùng được hủy theo quy trình có audit. Counter là state phải chuyển khi tenant move. Owner số/ký hiệu HĐĐT là TAX-12.
- Tiền lưu amount/currency; functional amount và rate snapshot (kèm quote basis/direction) khi posted. Theo blueprint 1.3, default storage amounts/quantity numeric(28,8), rates numeric(28,12), rounding theo currency/domain; ADR-004 xác nhận range/precision. Journal MUST cân tuyệt đối trong functional currency theo từng company; chênh lệch làm tròn từ quy đổi được ghi thành dòng riêng vào tài khoản rounding cấu hình, không chia vào dòng khác. Journal đa tiền tệ không bắt buộc cân theo transaction currency; journal đơn tiền tệ MUST cân cả ở transaction currency. Overflow/rounding kiểm chứng ở verification của release.
- Timestamp UTC cho sự kiện; `business_date`, `posting_date`, timezone và `effective_from/to` riêng. Không tự derive kỳ kế toán từ timezone máy chủ.
- Master có effective date/version và status; chứng từ posted snapshot thông tin cần lưu lịch sử. Không cascade delete dữ liệu kế toán/tax khi party bị deactivate.
- Read-model/snapshot là dữ liệu tái dựng được; journal/stock movement và chứng từ nguồn là authoritative theo policy. JSONB dành cho extension có schema/validation; không nhét account, amount, company và mọi field nghiệp vụ vào một JSON blob.

### 4.2 Invariant kế toán và kho

**Ranh giới cấp số/phát hành bên ngoài.** Counter và trạng thái `reserved/pending_issue` được lưu nguyên tử trong DB với outbox; ký số/gửi provider/CQT chạy **sau commit**, callback/tra cứu cập nhật state qua command idempotent. Không giữ DB transaction/khóa counter trong lúc chờ provider. Số đã gửi ra ngoài hoặc kết quả unknown không trả lại pool/cấp cho chứng từ khác sau timeout; lưu dấu vết và xử lý từ chối/hủy/điều chỉnh theo pack được duyệt. ADR-004/TAX-12 chốt bên chủ cấp số, scope series/kỳ và cơ chế tra cứu; provider cấp số thì lưu reference/unique guard, không sinh thêm counter cạnh tranh. Không thể bảo đảm rollback provider như rollback DB. Yêu cầu “không nhảy số” phải xét cả số đã reserve, pending và rejected có audit, không chỉ danh sách issued thành công; không mặc định mọi loại phiếu có cùng nghĩa vụ pháp lý.

**ARCH-TXN-01.** Posting transaction nguyên tử: validate state + open period + policy/version → tạo journal/lines và stock/cost movement liên quan → đánh dấu nguồn posted → audit/outbox → commit. Nếu một bước lỗi, rollback toàn bộ phần invariant trong cùng cell. Không gửi email/gọi bank trong DB transaction. Chống race với đóng kỳ: posting giữ `FOR SHARE` trên dòng `fiscal_period` (hoặc advisory lock shared theo company+period) tới commit; đóng kỳ lấy `FOR UPDATE` (exclusive) nên chờ posting đang chạy và chặn posting mới. Đóng theo thứ tự subledger AR/AP/INV trước rồi mới GL.

**ARCH-TXN-02.** Debit = credit trong functional currency theo ledger/company (xem §4.1 về rounding/FX); dimension bắt buộc, account active, tax mapping có hiệu lực. DB constraints và posting service cùng bảo vệ; không dựa UI.

**ARCH-TXN-03.** Posted record không sửa/xóa số tiền bằng API thường. Correction/reversal có reference, reason, quyền và kỳ mở; close/reopen có audit/approval. Quy trình “void” chứng từ thuế theo luật có state riêng; không xóa lịch sử.

**ARCH-TXN-04.** Số dư tồn/sổ cái là projection kiểm soát được và đối soát với immutable movements. Reservation/issue cần atomic update/lock với thứ tự nhất quán, tránh oversell. Cho phép negative stock chỉ khi company policy cho phép và costing xử lý rõ. Số dư GL không cập nhật một dòng nóng duy nhất mỗi account: lưu theo `(account, period, dimension-set)` dạng delta/bucket append rồi gộp định kỳ, hoặc projection async có watermark; tổng authoritative = số đã gộp + delta chưa gộp.

**ARCH-TXN-05.** Isolation level theo use case: optimistic version cho edits; locking/atomic compare-and-update cho stock/cash allocation; serializable hoặc invariant locks cho chỗ thực sự cần, có bounded retry. Không bật serializable toàn database để thay thiết kế concurrency. Thứ tự lock toàn hệ thống: idempotency record (§4.2 ARCH-TXN-06, nếu có) → period → source document → stock/balance resource → open item → numbering counter cuối cùng (counter số chứng từ liên tục là điểm tuần tự hóa nóng nhất nên giữ khóa ngắn nhất); trong cùng loại theo scoped key tăng dần. Journal header thuộc nhóm source document; cả append line và seal/post phải khóa cùng header. Không lấy thêm resource đứng trước khi đã giữ khóa đứng sau; retry cả transaction khi gặp deadlock/serialization failure.

**ARCH-TXN-06.** Idempotency key scope `(tenant, company, principal/client, operation, key)`, có request hash canonical, `owner_token` đổi mỗi lần claim/reclaim và kết quả durable. Thiếu company với tenant-scoped command phải có uniqueness không bị NULL làm vô hiệu (scope key chuẩn hóa hoặc unique index riêng).

(a) Claim bằng **transaction ngắn riêng, commit trước** transaction nghiệp vụ: `INSERT … ON CONFLICT DO NOTHING`, trạng thái `in_progress`, token và `lease_until`. Unique conflict vẫn có thể chờ một transaction claim chưa commit: MUST đặt lock/statement timeout ngắn; hết budget trả `409` + `Retry-After`, không tuyên bố ON CONFLICT tự bảo đảm nonblocking. (b) Với bản ghi đã có, kiểm hash **ở mọi trạng thái**; lệch → `422`. `completed` hoặc `failed` terminal → replay kết quả đã lưu sau kiểm tra quyền hiện tại. `in_progress` còn lease → `409`; hết lease → khóa dòng `FOR UPDATE NOWAIT`, kiểm lại status/lease rồi đổi token bằng compare-and-swap; không giành lại dòng đang bị transaction nghiệp vụ giữ khóa. (c) Transaction nghiệp vụ **khóa idempotency row trước mọi business lock**, kiểm token/hash/status còn hợp lệ và lease chưa hết lúc bắt đầu; giữ khóa tới commit. Lease hết trong khi transaction còn giữ khóa không cho worker khác chiếm quyền. Token cũ không được thực hiện side effect. Cập nhật `completed` + response cùng transaction với journal/stock/audit/outbox. (d) Sau rollback, chỉ chủ token hiện tại được ghi `failed` terminal + response hoặc cho phép retry; cleanup có điều kiện token/status, không xóa/ghi đè `completed` hoặc claim của worker khác. Commit outcome chưa rõ → đọc status bằng connection mới, không tự đánh dấu failed hay phát lại side effect. TTL cleanup không xóa `in_progress` còn lease/đang khóa. Financial source/version có durable business uniqueness độc lập TTL và principal/client; external side effect theo outbox + reconciliation, không gọi provider trong transaction này.

**Replay không là cache vượt quyền.** Durable result mặc định chỉ chứa operation/resource reference, outcome, source version và HTTP/error metadata an toàn; không lưu nguyên snapshot response chứa PII/secret/field từng được unmask để trả lại vô điều kiện. Mỗi replay kiểm membership, company/branch/warehouse/ownership và action hiện hành trước khi tiết lộ kết quả; detail được dựng lại bằng projection/field policy hiện tại. Revoke sensitive-view nhưng còn quyền action vẫn phải mask; mất scope thì trả 401/403/404 theo disclosure policy, không trả body cũ. Giữ nguyên business outcome/reference và không thực hiện mutation lần hai; “cùng key trả cùng kết quả” không có nghĩa trả lại dữ liệu đã mất quyền. Terminal error không echo payload/PII vào Problem Details hoặc log.

**ARCH-TXN-07.** Intercompany khác cell/tenant (chỉ áp dụng khi ADR-014 chốt cho phép tập đoàn trải nhiều tenant/cell) dùng saga/process với trạng thái pending, counterpart ID, retry/compensation và reconciliation; không công bố all-or-nothing xuyên database/bank. Không rollback bằng xóa bút toán đã posted; dùng reversal theo policy.

## 5. Events, workflow, API và extension

### 5.1 Event contract

Outbox nằm trong cùng transaction nguồn. Delivery ít nhất một lần, consumer có inbox/dedup. Polling MUST tìm mọi event chưa được xác nhận bền vững và đến hạn retry trong các partition còn pending, với batch/IO budget; không chỉ `id > watermark` hoặc `created_at >= now - lookback`. Một transaction bắt đầu trước lookback nhưng commit sau đó vẫn phải được phát. Pending index/partition inventory giữ việc quét bounded mà không bỏ hàng cũ; `created_at`/UUID không là commit-order watermark. Worker lấy tenant cần phục vụ từ placement/job registry được cấp quyền rồi mở transaction có context đúng scope; không thêm BYPASSRLS hoặc tenant-null fallback để quét cả cell.

Stream cần ordered delivery có `stream_id` xác định phía server từ company/aggregate-type/aggregate-ID (tenant-shared stream phân loại explicit) và `stream_seq` monotonic được cấp trong cùng transaction nguồn, dưới lock của aggregate/stream producer; không dùng `aggregate_version` như số event liên tục vì một business version có thể phát 0 hoặc nhiều event. `outbox_dispatch_stream` có một lease row theo `(tenant_id, stream_id)`, token/expiry/last_confirmed_seq; claim `FOR UPDATE SKIP LOCKED` **trên row stream này**, không skip từng message rồi cho hai worker giữ hai message của cùng stream. Chỉ gửi head chưa xác nhận; ACK chỉ advance bằng owner-token compare-and-swap. Không giữ DB transaction trong lúc gọi broker/provider. Lease/token không ngăn tuyệt đối một worker bị pause gửi trễ: consumer vẫn dedup event_id và dùng stream sequence/checkpoint để chặn apply sai thứ tự; không hứa exactly-once xuyên hệ thống.

Ordered consumer cập nhật inbox/checkpoint cùng transaction với local side effect; gap thì giữ pending/recover theo budget, không tự bỏ event hoặc nhảy checkpoint để hết cảnh báo. Event type được chủ đích bỏ qua vẫn được ghi nhận theo contract để advance sequence, tránh gap giả. Unique/producer sequence guard phải giữ đúng scope và xét giới hạn partition theo ADR-007; thay stream routing có fencing/version. Logical-decoding implementation nếu được chọn vẫn phải giải quyết ordering/dedup/replay tương đương.

Event envelope tối thiểu: `event_id`, `event_type`, `schema_version`, `tenant_id`, `company_id` nếu thuộc company, `aggregate_id`, `aggregate_version`, `occurred_at`, `correlation_id`, `causation_id`; ordered stream có thêm `stream_id`/`stream_seq`. Không đưa PII/secret dư thừa. Đây là primitive kỹ thuật INT-04/OPS-05 của S1, không thêm module/broker hay chuyển UI replay nâng cao từ M vào S1.

Ordering theo aggregate hoặc business key; Kafka partition key không mặc định chỉ là `tenant_id` nếu tenant lớn gây hotspot. Consumer xử lý version/gap; replay trong sandbox trước, side effects (email/bank) disabled hoặc dedup đúng. Dead-letter có owner, reason, retry budget và công cụ đối soát. Outbox partition theo thời gian (`created_at`): chỉ DROP khi **mọi event đã được broker/đích xác nhận bền vững VÀ hết retention replay/audit VÀ không legal hold**, không còn lease/in-flight. Event chưa phát/DLQ chưa giải quyết phải giữ hoặc chuyển sang recovery store bền vững có manifest/đối soát trước khi dọn partition; hết tuổi không cho phép bỏ event. Không DELETE hàng loạt, không để phình vô hạn.

Cleanup partition phải lấy maintenance fence/lock phù hợp, chờ hoặc chặn writer vào partition rồi **kiểm lại eligibility dưới fence**; không DROP dựa vào một lần SELECT “empty/all published” đã cũ trước khi transaction khác commit. Producer bị chặn/lỗi partition phải rollback cả source/outbox và retry theo budget, không báo source commit thành công khi outbox mất. Retention/export/hold và pending stream/checkpoint vẫn phải được xét; DDL chạy bằng role maintenance riêng.

Kafka transactions không tạo transaction chung với PostgreSQL hoặc ngân hàng [T07]. Broker acknowledgment và offset không thay bằng chứng payment đã settled. Dữ liệu analytics/cache/search có eventual consistency; UI phải hiển thị freshness/watermark.

### 5.2 Workflow

Workflow nghiệp vụ cấu hình có version/effective date, amount threshold, role/company scope, delegation, escalation và SoD. Rule không chạy arbitrary code của tenant. Approval và posting là hai quyền/state riêng. Cần xác định thay đổi rule ảnh hưởng instance đang chạy thế nào.

Temporal MAY quản lý durable technical/business orchestration, không thay GL transaction hoặc engine BPMN. Workflow deterministic, hoạt động gọi external nằm trong activity, timeout/retry bounded và idempotent [T08]. Nếu khách cần BPMN/DMN import/export thực, MUST POC engine hỗ trợ chuẩn, export round-trip và license trước khi cam kết.

### 5.3 API

Versioned REST/OpenAPI cho business commands/queries; async jobs cho import/report/batch. Báo cáo tập đoàn/ICO/CON dùng route `/groups/{groupId}` với authorization trên group và từng company thành viên (blueprint §5). Offset pagination MAY dùng dataset nhỏ; keyset pagination cho lịch sử lớn với cursor scope-bound. Query filter/sort allowlist, giới hạn page, timeout và export quota. Error schema ổn định, validation field-level, correlation ID; không trả stack trace/SQL/PII.

Webhook ký HMAC, timestamp/replay window, secret rotation, outbound allowlist/SSRF protection và delivery history. Partner credentials scope tối thiểu, expiry và quota; OAuth client không có quyền như admin người dùng. Không tạo API generic cho phép đổi trạng thái posted bằng PATCH tùy ý.

### 5.4 Extension

Custom fields/layout/rules versioned, có type/size/index budget và migration. Extension API/plugin chạy sandbox, không đọc DB tùy ý, không bypass policy, có resource/time quota và compatibility tests. Không fork core cho từng tenant. AI/OCR chỉ tạo draft/suggestion có provenance, confidence và người kiểm tra; payment/payroll/tax/posting giữ approval. Không gửi dữ liệu tenant sang model/provider chưa được phép.

## 6. Performance và dữ liệu 1 tỷ dòng

### 6.1 Tối ưu trước khi scale ngang

MUST có query budget/index design khi code và scripts EXPLAIN (ANALYZE, BUFFERS) cho query nóng; chỉ chạy query diagnostics/benchmark ở verification của release sau code complete release đó, trên dataset đại diện. Composite indexes theo scope/access pattern, không mọi tổ hợp. B-tree cho lookup/order; BRIN MAY dùng append-only time-correlated; JSON/GiST/GIN chỉ theo truy vấn thật. Tránh N+1, SELECT *, unbounded join/export và transaction dài.

Noisy neighbor tầng DB: role/connection pool riêng theo loại workload (interactive, batch, report) với `statement_timeout`/`work_mem`/`lock_timeout` khác nhau; report và export nặng chạy trên replica/OLAP, không trên primary. Cost/tenant đo bằng metering event/log (DB time, rows, storage, jobs) gộp offline; không gắn label `tenant_id` vào metrics.

Partition **từ đầu** (migration đầu tiên, không chờ bảng lớn rồi mới chuyển) cho journal_line, stock_movement theo `posting_date` và audit, outbox theo `created_at`; MAY hash theo tenant nếu được benchmark. Chuyển bảng thường sang partitioned về sau đòi rewrite toàn bảng nên không là phương án mặc định. Không tạo một partition cho mỗi trong 10.000 tenant. Query MUST có pruning key phù hợp. Unique constraint trên partitioned table phải xét partition key theo giới hạn PostgreSQL [T06]; business uniqueness không được bị yếu đi sau partition.

Cursor/list và drill-down luôn scope trước. Snapshot/materialized aggregate cho số dư/report được incremental và reconciled. Read replica chỉ phục vụ query chấp nhận lag; read-your-write và financial close đi primary hoặc có LSN/watermark guarantee.

### 6.2 Khi nào thêm cell hoặc Citus

Các trigger gợi ý sau phải đo trên cửa sổ đủ dài và xử lý query trước: p99 vi phạm liên tục; CPU/IO/lock/pool saturation; restore vượt RTO; tenant lớn ảnh hưởng khách khác; residency hoặc dedicated SLA. Theo dõi headroom, không đặt ngưỡng CPU như định luật tuyệt đối.

- **Cell routing theo tenant** là hướng scale mặc định: giảm blast radius và giữ giao dịch của tenant cục bộ. Số cell và node lấy từ throughput/IOPS đo được, không suy từ số user.
- **Citus là tùy chọn**, không baseline bắt buộc: chỉ khi một tenant/data workload vượt khả năng một cell hoặc cần distributed query có lợi rõ. Distribution key, co-location, reference tables, unique/FK và cross-shard transaction đều phải POC [T11].
- MUST đối chiếu version PostgreSQL mà Citus/managed provider thực sự hỗ trợ. Không mặc định Citus stable ghép được PostgreSQL 18 hoặc 19 chỉ vì PostgreSQL mới hỗ trợ.
- Analytics across cells dùng data platform có policy/lineage, không chạy unbounded federated SQL vào mọi primary.

### 6.3 Sizing dung lượng minh họa

Nếu trung bình **400 byte logical/row**, 1 tỷ row ≈ **400 GB logical** theo đơn vị thập phân, chưa gồm indexes, tuple overhead, TOAST, bloat, file và logs. Nếu chỉ số 400 byte chưa đo, không dùng nó đặt mua đĩa.

Để lập spreadsheet sizing sau P0, MUST tách từng bảng: `row_count × measured bytes/row`, index bytes, MVCC/bloat budget, WAL/day, backup retention và growth; cộng 30–50% headroom phù hợp phép đo. Ví dụ giả định tổng primary data+index+overhead bằng 2–4 lần logical → 0,8–1,6 TB; ba bản sao → 2,4–4,8 TB, **chưa gồm WAL/archive/backup và headroom**. Đây không là cấu hình đã khuyến nghị mua. Row 1 KB làm logical tăng lên khoảng 1 TB và làm thay đổi toàn bộ phép tính.

Attachments, search, OLAP, audit security, metrics/traces và event retention có budget riêng; 1 tỷ bản ghi không giới hạn các kho phụ về cùng kích thước. Tăng partition/shard không tự tăng IOPS hoặc giảm chi phí.

## 7. HA, DR, migration và vận hành

Một production cell có primary + standby topology trải nhiều AZ theo SLO; synchronous commit cho phạm vi yêu cầu RPO 0. Baseline từ S1 (OPS-06): managed PostgreSQL hoặc tự vận hành theo ADR-005, multi-AZ synchronous standby + PITR và DR khác vùng được phép theo REQUIREMENTS §4.1; bao gồm KMS/object storage/IdP và đường phục hồi dependency thiết yếu, không chỉ DB. Xác minh quorum/failover/fencing với managed provider hoặc HA manager. Không tự cam kết mất region RPO 0 khi replication cross-region là async.

Backup gồm base backup + WAL/PITR, encryption/KMS, immutable/off-account copy theo threat model và lịch restore. Backup thành công không đồng nghĩa restore thành công. Test mất primary/AZ/region, mất credentials và logical corruption theo ERP-VERIFICATION. On-call có quyền/tài liệu đủ nhưng không cấp blanket superuser mọi tenant.

Khôi phục logic một tenant (xóa/ghi sai do lỗi người hoặc bug) trên DB dùng chung: restore PITR vào môi trường tách biệt có kiểm soát truy cập → trích xuất dữ liệu tenant tại thời điểm cần → đối soát với hiện trạng → ghi vào production bằng nghiệp vụ: bản ghi chưa posted khôi phục qua import có audit, dữ liệu posted chỉ sửa bằng bút toán đảo/điều chỉnh. Không ghi đè hoặc restore đè dữ liệu posted của tenant, không restore cả cluster vì một tenant.

Archive sổ đã đóng: sau khi khóa năm, chuyển số dư sang năm sau (opening balance có tham chiếu), dữ liệu chi tiết năm cũ chuyển sang lưu trữ rẻ (partition detach/Parquet) nhưng vẫn drill-down được từ báo cáo qua đường đọc archive có cùng ACL. Legal hold chặn archive/xóa. Xóa chỉ sau thời hạn lưu tối thiểu của country pack (pack VN do pháp chế xác nhận); DROP partition chỉ sau khi hết retention **và** đã export có checksum, kiểm chứng đọc lại được.

Schema migration dùng expand/contract, backwards-compatible application versions, index creation online khi engine cho phép, bounded batch backfill. Không chạy table rewrite khổng lồ ở deploy path. Financial migration có đối soát và rollback bằng restore/cutover strategy được duyệt; “down migration” không là phép màu sau khi ghi dữ liệu mới. Multi-cell: control plane theo dõi schema version từng cell; app MUST tương thích schema N và N-1 để rolling theo release ring (internal → canary cells → còn lại); migration cho partition/RLS policy/trigger/function viết bằng SQL thuần có review, không sinh tự động từ ORM.

Di chuyển tenant: snapshot + catch-up/change capture → stop/fence writes → final reconcile → atomic routing version switch → validation → cleanup theo retention. Retry stale routing không được ghi vào old writer. Không dual-write hai ledger độc lập rồi hy vọng tự đồng bộ. Hai cell MUST cùng schema version khi chuyển. Danh mục state phải chuyển và đối soát: dữ liệu nghiệp vụ, numbering counter, outbox/inbox chưa phát/chưa xử lý, idempotency record còn hạn, object storage (key/policy), index search/OLAP (rebuild hoặc re-key), cache (invalidate), Kafka key/partition mapping, job/lease đang chạy, config revision. Logical replication không chuyển sequence và DDL, và bảng cần replica identity (PK hoặc `REPLICA IDENTITY`) để replicate UPDATE/DELETE; giá trị sequence phải đặt lại trước khi mở ghi.

Data migration MUST có mapping, dry-run, opening balances, open AR/AP, inventory quantity/value, asset books và source lineage. Khóa nguồn ở cutover theo kế hoạch, giữ hệ thống nguồn read-only khi cần. Test rollback trước hoạt động thanh toán/hóa đơn thật không thể tự đảo bằng database restore.

## 8. Bảo mật, vận hành và budget

- TLS; encryption at rest; KMS/secret manager; rotation, least privilege và network boundary. Production data không sao chép vào dev; masking và synthetic fixtures.
- Field-level encryption cho HR/payroll/ngân hàng; tenant KEK bọc DEK theo phạm vi dữ liệu. Nếu cần crypto-shredding từng chủ thể, phải có DEK/granularity tương ứng; không hủy khóa tenant để xóa một người. Ledger tham chiếu party ID; snapshot chứng từ pháp lý có PII bắt buộc được lưu tách có ACL/retention/hold và version, không bỏ thông tin pháp lý hoặc sửa bản đã phát hành để đáp ứng DSR. Pseudonymize/xóa chỉ khi pháp chế xác nhận hết nghĩa vụ lưu và không legal hold, xét cả file/search/OLAP/backup/DR; backup bất biến được cô lập và áp lại deletion ledger khi restore theo policy, không hứa xóa tức thời khỏi mọi bản backup.
- Session/token lifetime, MFA, step-up, revocation và IdP outage policy có threat model. Không cache membership vô thời hạn.
- Scan upload, content type/magic-byte/size checks, quarantine; presigned URL chỉ cấp sau authorization và có expiry. Notification/email chỉ chứa dữ liệu tối thiểu, tránh leak qua attachment.
- Audit append-only có tamper evidence/immutable archive theo threat model; có privileged access audit tách biệt. Tamper evidence dùng Merkle root tính async theo batch (theo tenant/khoảng thời gian), anchor lưu WORM/object lock; không dùng hash chain đồng bộ từng dòng vì tạo điểm tuần tự hóa trên đường ghi. Không gọi một bảng log mà admin tùy ý sửa là immutable audit.
- Telemetry có service/cell/module/correlation; không gắn `user_id`/`tenant_id` cho mọi metrics label gây cardinality explosion. Tenant-specific investigation qua logs/traces có quyền và sampling phù hợp.
- Track DB time, pool wait, lock wait/deadlocks, query p95/p99, posting throughput, outbox lag, replica lag, queue age, RPO watermark, failed auth và cost/tenant (qua metering event/log, không qua metrics label). Không chỉ đo CPU.
- Resource quota theo tenant: request, concurrent jobs, export rows, storage và connector calls. Không chặn financial finalization giữa chừng chỉ vì quota; cần reservation/admission tại ranh giới hợp lý.
- Cost model so sánh monthly TCO cho S/M/E/T, peak và DR. Benchmark theo `cost / successful business transaction`, không chỉ request/s; có overhead SRE/license/observability.

## 9. ADR bắt buộc; spike P0 làm evidence chọn, benchmark đầy đủ ở verification release

| ADR | Quyết định | Bằng chứng chốt |
|---|---|---|
| ADR-001 | **design_selected — 07/12/2026 theo ủy quyền người dùng:** Giữ build ERP mới theo phạm vi người dùng; dùng VErp/Dynamics/Odoo/ERPNext làm đối chứng. Trade là use case đầu, manufacturing là vertical mẫu M | Build tốn thời gian/localization; TCO vendor chưa có báo giá. Không mua license hoặc đổi sang customize ERP khác ngầm; đổi hướng cần ADR/scope decision; options/context/owner và rollback theo ERP-DECISIONS §2 |
| ADR-002 | **design_selected — 07/12/2026 theo ủy quyền người dùng:** .NET 10 LTS + ASP.NET Core + EF Core/Npgsql 10; giữ lựa chọn .NET đã accepted, không so lại Java | Pin SDK/patch/package ở WP-00 theo support/security thực, không lấy ngày lập plan làm lock vĩnh viễn. Runtime upgrade riêng trước 05/2028 theo BLUEPRINT §10; options/context/owner và rollback theo ERP-DECISIONS §2 |
| ADR-003 | **design_selected — 07/12/2026 theo ủy quyền người dùng:** Shared DB/cell + FORCE RLS, app policy RBAC/contextual authorization; tenant-shared và company-scoped explicit. Một tenant một writer/home cell | RLS/pooling và cross-company escape cần spike G0 + verification release. Khi tải/residency yêu cầu, move toàn tenant sang dedicated cell có fencing, không shard company ngầm; options/context/owner và rollback theo ERP-DECISIONS §2 |
| ADR-004 | **design_selected — 07/12/2026 theo ủy quyền người dùng:** Decimal storage/rounding theo blueprint; chọn Q1..Q18 tại §4, account determination theo role/pack; GL immutable, balance kiểm ở DB | Design không thay legal approval. Thay policy có effective revision, không rewrite posted history; rollback nghiệp vụ qua reversal/adjustment; options/context/owner và rollback theo ERP-DECISIONS §2 |
| ADR-005 | **design_selected — 07/12/2026 theo ủy quyền người dùng:** **FPT Cloud là provider thiết kế chính**, địa điểm chính Hà Nội, DR TP.HCM; **PostgreSQL 18 tự vận hành bằng CloudNativePG**, backup plugin/Barman Cloud tương thích version operator + S3-compatible storage. CMC là fallback cùng topology nếu FPT không đáp ứng điều kiện | Đây là chọn kiến trúc, chưa xác nhận AZ độc lập/quota/SLA/KMS/Object Lock/giá. Không giả managed PG18 có sẵn. Không mua/deploy; trước đặt hạ tầng phải chứng minh failure domains, PITR/restore, residency và giá trong budget. Đổi sang managed PG17 chỉ qua amendment ADR và matrix PG17/18; không tự đổi giữa coding; options/context/owner và rollback theo ERP-DECISIONS §2 |
| ADR-006 | **design_selected — 07/12/2026 theo ủy quyền người dùng:** S1: PostgreSQL transactional outbox + .NET worker/inbox/dedup, durable job table; không broker/workflow engine riêng. M: Temporal chỉ khi orchestration dài thực sự trong scope; E: Kafka cho nhiều consumer/replay/OLAP | Adapter version/license/support pin lúc đưa vào. Broker không mang exactly-once xuyên DB/provider; rollback transport giữ outbox/inbox và business references; options/context/owner và rollback theo ERP-DECISIONS §2 |
| ADR-007 | **design_selected — 07/12/2026 theo ủy quyền người dùng:** journal_line/stock_movement partition tháng theo posting_date; audit/outbox theo created_at; header và business-uniqueness registry giữ riêng (§3). Một cell S1, thêm cell theo số đo | Partition không thay unique/FK/restore. Không Citus ở baseline; schema/query design tương thích PG17/18. Thay key/partition cần expand/contract và reconcile; options/context/owner và rollback theo ERP-DECISIONS §2 |
| ADR-008 | **design_selected — 07/12/2026 theo ủy quyền người dùng:** S1/S2 operational reports đọc projection/primary đúng watermark, PostgreSQL search; E chọn Kafka → ClickHouse cho OLAP, object archive/Parquet. OpenSearch/Iceberg chỉ khi có requirement đo được | ACL/downstream freshness/reconciliation phải test; OLAP không là số dư authoritative. Rebuild projection từ immutable nguồn; không buộc dựng lake/search cluster từ S1; options/context/owner và rollback theo ERP-DECISIONS §2 |
| ADR-009 | **design_selected — 07/12/2026 theo ủy quyền người dùng:** Pack VN versioned; TT99 mặc định, TT133/TT58 riêng, không fallback cross-pack. **VNPT Invoice** là adapter HĐĐT đầu, **VNPT SmartCA** cho remote signing; MISA meInvoice là phương án thay adapter. Bank S1 dùng file, schema adapter đầu cho Vietcombank sau nhận đúng tài liệu | Không invent endpoint/payload/chứng thư, không có credentials thật trong repo. Tên vendor là lựa chọn thiết kế; tài liệu/sandbox/cert còn cần cấp và đối chiếu. Production blocked nếu contract/legal conformance chưa đạt; options/context/owner và rollback theo ERP-DECISIONS §2 |
| ADR-010 | **design_selected — 07/12/2026 theo ủy quyền người dùng:** React/TypeScript/Vite + shadcn/tokens + TanStack Table/Virtual/Query, RHF/Zod; Next.js cho public. Giữ baseline, không AG Grid trả phí mặc định | Pin supported patch/license khi scaffold; targets UX ở EXPERIENCE, wireframe §7. UI primitive không tự chứng minh a11y; đổi grid qua ADR, không fork UI cho mỗi company; options/context/owner và rollback theo ERP-DECISIONS §2 |
| ADR-011 | **design_selected — 07/12/2026 theo ủy quyền người dùng:** Typed registry + version/effective scope, CAS publish, approval bound checksum, deny-wins/guardrail; role/user chỉ đổi UX, không đổi policy tài chính | Không eval SQL/JS. Revoke/publish invalidation từ S1; rollback tạo revision mới, authorization luôn hiện hành; options/context/owner và rollback theo ERP-DECISIONS §2 |
| ADR-012 | **design_selected — 07/12/2026 theo ủy quyền người dùng:** Public projection opt-in, host/locale/tenant cache key, authenticated preview; private React/BFF `no-store`; public marketing/docs S2, tenant storefront theo tier E | Không auto-publish master/private data, không hứa SEO ranking. Unpublish purge nội dung/metadata/cache/sitemap; test X-09/10; options/context/owner và rollback theo ERP-DECISIONS §2 |
| ADR-013 | **design_selected — 07/12/2026 theo ủy quyền người dùng:** Modular monolith, vertical slices, một ErpDbContext/UoW và shared ACID trong cell; UUIDv7 sinh ở app; API decimal strings, Problem Details, source/version idempotency | Không generic repository/service locator giấu policy; không PG18-only SQL. Query/index/lock contracts viết trước code; module separation bằng contracts/analyzers; options/context/owner và rollback theo ERP-DECISIONS §2 |
| ADR-014 | **design_selected — 07/12/2026 theo ủy quyền người dùng:** **Federated group** khi tập đoàn có residency khác vùng: tenant riêng mỗi residency, explicit sharing contract và package hợp nhất; ICO cross-tenant qua saga/reconcile, không join unrestricted | S1 chỉ cùng home cell/tenant. E/T mới hiện thực federation, kiểm ownership/consent/data minimization; không active-active ledger. Đổi placement phải fence/move theo architecture; options/context/owner và rollback theo ERP-DECISIONS §2 |
| ADR-015 | **design_selected — 07/12/2026 theo ủy quyền người dùng:** Policy service **nội bộ .NET** với permission registry + scoped grants + contextual predicates/SoD; không đưa OPA/Cedar/OpenFGA vào S1. Interface cho phép thay engine bằng ADR nếu số đo/quan hệ quyền yêu cầu | Risk là policy implementation sai; deny-by-default, grant-time + transaction-time, SQL projection cùng policy, property/deny tests ở verification. Revoke nhạy cảm kiểm nguồn hiện tại, không stale allow; options/context/owner và rollback theo ERP-DECISIONS §2 |
| ADR-016 | **design_selected — 07/12/2026 theo ủy quyền người dùng:** **Keycloak tự vận hành tại VN, một realm dùng chung cho cohort/cell**, tenant membership/business rights ở ERP; không một realm mỗi 10.000 tenant. OIDC BFF, MFA cho admin/finance, 2 instance trở lên khi production | IdP có PostgreSQL riêng, HA/backup/upgrade/residency trong DR. Tenant IdP federation khi entitlement cho phép; kiểm issuer/audience/subject, không tin tenant claim tự gửi. IdP outage không mở auth bypass; options/context/owner và rollback theo ERP-DECISIONS §2 |

Danh sách ADR áp dụng G0 vẫn theo [REQUIREMENTS §7 P0](ERP-REQUIREMENTS.md); lựa chọn đã chốt tại [ERP-DECISIONS](ERP-DECISIONS.md), không còn proposed ở ADR-014/015/016. Provider/production major là FPT Cloud/PG18 CloudNativePG; code tương thích PG17/18. G0 và release gate chỉ pass khi evidence bắt buộc đã có; nếu thực tế bác bỏ quyết định thì amendment ADR, không bịa evidence.

Mỗi ADR MUST có context, options, decision, risks, support/license, bằng chứng, rollback/migration và owner. Không gọi API chưa có trong tài liệu version đã pin; dùng hướng dẫn chính thức của đúng version, chạy integration test thay vì suy đoán method signature.

Trước code chốt baseline bằng tài liệu/domain review, spike P0 (cho ADR-002/003/004/005/007/016) và ghi assumptions; benchmark/test runtime đầy đủ pending tới verification của release. Spike và design review không được báo thành benchmark/test pass hoặc thay gate. Một lựa chọn sai ở verification phải được sửa bằng evidence/ADR, không giữ lỗi để bảo vệ kế hoạch.
