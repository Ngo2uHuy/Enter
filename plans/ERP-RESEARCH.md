# Nghiên cứu công nghệ và chuẩn cho ERP

Ngày đối chiếu nguồn: **07/12/2026 — Asia/Saigon**. Đây là nghiên cứu phục vụ lựa chọn baseline, không phải benchmark độc lập, chứng nhận sản phẩm hoặc tư vấn pháp lý. Các trang chính thức được đọc ở phần nêu trong bảng; không suy rằng đã đọc toàn văn tiêu chuẩn có bản quyền từ trang giới thiệu.

Update 1.2: bổ sung UI/UX, SEO, dynamic configuration, thuật toán và code/DB blueprint. Nghiên cứu tài liệu công khai không phải chạy test ERP.

Update 1.3 (07/12/2026): runtime tests chạy sau code complete của release theo SEQ-01 (VERIFICATION §0); ngoại lệ là spike/POC kiến trúc P0/đầu P1 chỉ làm evidence ADR. Bổ sung legal register ứng viên (§5), chuẩn quốc tế cần xác nhận (§4.1) và nguồn công nghệ cần bổ sung (§10).

Update 1.3.1 (07/12/2026): rà soát consistency/safety của plan, **không tra cứu lại hiệu lực pháp luật hoặc xác nhận tính năng vendor trong đợt này**. Các số hiệu/ngưỡng/ngày hiệu lực tại §5.1 vẫn là candidate chờ chuyên gia; không kế thừa nhãn “AI đã đối chiếu” thành approved. Checklist đầu vào coding và gap thực ở REQUIREMENTS §12.

Update 1.3.2 (07/12/2026): theo yêu cầu người dùng, đọc source/tài liệu VErp tại `D:\Source`, đối chiếu 11 trang nghiệp vụ chính thức của Dynamics 365, Odoo và ERPNext cùng 4 case study doanh nghiệp công khai; chốt [baseline nghiệp vụ BP-01..14](ERP-BUSINESS-PRACTICES.md). Case study là nguồn vendor/đối tác, không phải benchmark hoặc legal sign-off. Sửa mặc định chuyển kho cùng tài khoản tại PM-041; không đổi stack, catalog tier/release hoặc SEQ.

Update 1.4 (07/12/2026): người dùng giao agent tự quyết toàn bộ và rà soát để bắt đầu code. [ERP-DECISIONS](ERP-DECISIONS.md) chốt ADR/Q/D/OQ, provider/major/IdP/authz, scope/workload/UX/budget; [country pack VN](ERP-COUNTRY-PACK-VN.md) bổ sung role/report mapping và fixtures cho cả ba profile. TT58 chưa có primary legal binding được xác minh; không dùng ủy quyền làm chữ ký chuyên gia hoặc đổi gate thành pass.

## 1. Kết luận có căn cứ

1. **PostgreSQL 19 là major mới nhất trên bảng version snapshot đã đọc, phát hành 19/11/2026; PostgreSQL 18 vẫn được hỗ trợ** [T01]. Thông tin managed PG17 trong shortlist VN chưa có xác nhận hợp đồng/version matrix, không đủ kết luận toàn thị trường VN chỉ hỗ trợ tới PG17. Code baseline tương thích PG17/PG18, production chốt ADR-005; nâng major cần compatibility/workload evidence, không chỉ số version.
2. **Trang support .NET liệt kê .NET 11 là bản mới hơn và .NET 10 là LTS còn hỗ trợ** [T02]. ERP baseline chọn .NET 10 LTS; agent phải kiểm tra lại support/patch khi bắt đầu implementation và trước release. Không coi phiên bản trong plan là pin vĩnh viễn.
3. **EF Core 10 yêu cầu .NET 10; Npgsql EF provider 10 có release notes và hỗ trợ tính năng PostgreSQL 18** [T03/T04]. Điều này hỗ trợ tính khả thi của stack, không chứng minh mọi extension và managed provider tương thích mọi version.
4. **RLS cần thiết kế role cẩn thận:** superuser/BYPASSRLS luôn bypass; table owner thường bypass trừ khi FORCE RLS phù hợp [T05]. RLS là defense in depth, không phải thay authorization ứng dụng.
5. **Partitioning cần pruning và có giới hạn constraint** [T06]. Một tỷ dòng không tự tạo yêu cầu distributed SQL; phải đo số byte, indexes, query, throughput, lock, restore và growth.
6. **Kafka không mang lại exactly-once tổng quát với hệ thống ngoài** [T07]. Kế toán/bank/e-invoice vẫn cần transaction, outbox/inbox, business uniqueness, uncertain-outcome handling và reconciliation.
7. **Temporal cung cấp durable workflow execution**, có deterministic/replay constraints [T08]. Không suy nó là BPMN engine hoặc transaction manager cho ledger.
8. **ClickHouse là column-oriented OLAP DBMS** [T09]. Có thể phù hợp BI/aggregate nhưng không thay PostgreSQL cho nguồn giao dịch tài chính.
9. **Multi-tenant storage có trade-off isolation/noisy-neighbor/quotas** [T10]; cells và dedicated database là hướng cần so sánh. **Citus có distribution/co-location riêng** [T11]; khả năng hỗ trợ PostgreSQL cụ thể phải xác minh trước dùng.
10. Keycloak hỗ trợ các giao thức identity phổ biến [T13]; điều đó không tự cung cấp policy company/amount/warehouse trong ERP. React/Valkey/OpenTelemetry có tài liệu hiện hành [T12/T14/T15], nhưng version/security/license vẫn cần kiểm tra khi pin.

## 2. Nguồn công nghệ đã đọc

| ID | Nguồn chính thức | Phần đã đọc / điều được dùng trong plan |
|---|---|---|
| T01 | [PostgreSQL versioning policy](https://www.postgresql.org/support/versioning/) | Supported versions, first/final release và support policy; xác nhận 19/18, không benchmark performance |
| T02 | [.NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) | Supported version table, LTS/STS và lifecycle; xác nhận .NET 10/11 theo snapshot ngày nghiên cứu |
| T03 | [EF Core 10 — what's new](https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-10.0/whatsnew) | Release/support và yêu cầu .NET 10 runtime/SDK; không giả định API ở version khác |
| T04 | [Npgsql EF provider 10 release notes](https://www.npgsql.org/efcore/release-notes/10.0.html) | EF10 support và PostgreSQL 18 virtual generated columns; matrix đầy đủ phải test riêng |
| T05 | [PostgreSQL row security](https://www.postgresql.org/docs/current/ddl-rowsecurity.html) | Policies, default behavior, owner/superuser/BYPASSRLS, FORCE RLS và caveats; `current` lúc đọc là 19 |
| T06 | [PostgreSQL partitioning](https://www.postgresql.org/docs/current/ddl-partitioning.html) | Declarative partitions, pruning, indexing và uniqueness limitations; lúc implementation dùng docs của major được pin |
| T07 | [Apache Kafka design — delivery semantics](https://kafka.apache.org/44/design/design/) | Message delivery và semantics khi viết external system; không dùng đường dẫn docs làm bằng chứng version broker đã được chọn |
| T08 | [Temporal Workflow Execution](https://docs.temporal.io/workflow-execution) | Execution, replay/recovery và deterministic constraints; cần SDK/worker version matrix riêng |
| T09 | [ClickHouse introduction](https://clickhouse.com/docs/get-started/about/intro.md) | Column-oriented SQL DBMS cho OLAP; nguồn vendor mô tả sản phẩm, không phải so sánh độc lập |
| T10 | [Microsoft — multitenant storage/data approaches](https://learn.microsoft.com/en-us/azure/architecture/guide/multitenant/approaches/storage-data) | Isolation, noisy neighbor, scale và quota trade-offs; nguyên tắc không buộc chọn Azure |
| T11 | [Citus concepts](https://docs.citusdata.com/en/stable/get_started/concepts.html) | Distributed/reference/local tables, shards, co-location, parallelism; không suy compatibility PostgreSQL 18/19 |
| T12 | [OpenTelemetry introduction](https://opentelemetry.io/docs/what-is-opentelemetry/) | Signals/instrumentation/collector; không tự bảo đảm SLO hoặc bảo mật telemetry |
| T13 | [Keycloak securing apps overview](https://www.keycloak.org/securing-apps/overview) | OAuth2/OIDC/SAML; business authorization vẫn ở ERP |
| T14 | [Valkey documentation topics](https://valkey.io/topics/) | Cache/LRU, client-side caching, persistence/replication và operational topics; không dùng cache lock thay ledger transaction |
| T15 | [React versions](https://react.dev/versions) | Stable version documentation và release/changelog links; version cuối MUST pin lúc G1 |
| T16 | [Next.js caching guide](https://nextjs.org/docs/app/guides/caching) | Tài liệu có phân biệt Cache Components/version và explicit caching/revalidation; không giả `fetch` luôn cache hoặc mọi route đều an toàn để ISR |
| T17 | [shadcn/ui documentation](https://ui.shadcn.com/docs) | Open code/components distribution; chọn làm baseline design system, không coi mô tả accessible của vendor là chứng minh toàn ERP đạt WCAG |
| T18 | [TanStack Table v8 virtualization guide](https://tanstack.com/table/v8/docs/guide/virtualization) | Table không có virtualization built-in; tích hợp TanStack Virtual hoặc thư viện tương thích. Đường dẫn `latest` lúc truy cập trả 404, dùng tài liệu v8 đã đọc, không suy v8 là latest |
| T19 | [Core Web Vitals](https://web.dev/articles/vitals) | LCP ≤2,5s, INP ≤200ms, CLS ≤0,1 ở p75, tách mobile/desktop; field vs lab khác nhau |
| T20 | [Google SEO starter guide](https://developers.google.com/search/docs/fundamentals/seo-starter-guide) | Crawlable content/SEO basics và không bảo đảm được index; không có lời hứa top ranking |
| T21 | [Google — block indexing with noindex](https://developers.google.com/search/docs/crawling-indexing/block-indexing) | Bot cần crawl được để đọc noindex; robots Disallow không thay noindex/auth, không được mở private data cho bot |
| T22 | [Google canonical URLs](https://developers.google.com/search/docs/crawling-indexing/consolidate-duplicate-urls) | Methods/signals cho duplicate URLs; canonical là preference signal, không security control |
| T23 | [JSON Schema Draft 2020-12](https://json-schema.org/draft/2020-12) | Core/validation specifications cho cấu trúc typed config; không thay domain/legal/reference validation |
| T24 | [OpenFeature introduction](https://openfeature.dev/docs/reference/intro/) | Vendor-neutral feature flag API/specification; không là engine business config/authorization |
| T25 | [OR-Tools job-shop example](https://developers.google.com/optimization/scheduling/job_shop) | Scheduling constraints/model/solver example; không chứng minh ERP của mình có lịch tối ưu hay solver luôn xong trong budget |
| T26 | [statsmodels exponential smoothing example](https://www.statsmodels.org/stable/examples/notebooks/generated/exponential_smoothing.html) | Simple exponential smoothing/Holt/seasonal methods; minh họa lựa chọn forecast, không evidence outperform baseline trên dữ liệu ERP |
| T27 | [RFC 9457 — Problem Details](https://www.rfc-editor.org/rfc/rfc9457) | Standard error representation cho HTTP APIs; business error codes/field/scope vẫn cần application contract |

**Ghi chú đối chiếu (v1.3).** T27 (RFC 9457) có snapshot `.erp-research/rfc9457.html`, nhưng chưa ghi evidence đọc/đối chiếu contract; có file tải không chứng minh đã review. T05/T06 được đọc trên docs PostgreSQL 19 (`current`) trong khi baseline là PG17/PG18: MUST đối chiếu docs PG17 và PG18 trước khi implement RLS/partitioning. .NET 10 LTS hết hỗ trợ ngày 14/11/2028: đặt milestone nâng LTS kế tiếp vào roadmap, không chờ sát hạn.

Các link `current/stable` có thể đổi nội dung sau ngày nghiên cứu. ADR MUST ghi version cụ thể, ngày truy cập, dependency lock/SBOM, license và link release notes khi triển khai; không copy code từ latest docs vào runtime cũ mà không kiểm tra.

## 3. Chuẩn nghiệp vụ và giao thức đã đọc

| ID | Nguồn chính thức | Điều xác minh / giới hạn |
|---|---|---|
| S01 | [IFRS Accounting Standards Navigator](https://www.ifrs.org/issued-standards/list-of-standards/) | Navigator/issued standards và cơ chế truy cập; **không đọc toàn văn licensed IFRS** trong phiên này. Policy cho IAS 2/16/21/38, IFRS 9/10/15/16, IAS 12… phải do chuyên gia xác nhận theo scope |
| S02 | [COSO Internal Control](https://www.coso.org/internal-control) | Framework 1992, refreshed 2013 và guidance; dùng làm control taxonomy, không coi ERP tự “COSO certified” |
| S03 | [OWASP ASVS](https://owasp.org/www-project-application-security-verification-standard/) | ASVS 5.0.0 stable, công bố 30/05/2025; cần pin requirement IDs và mapping thực tế |
| S04 | [OMG BPMN 2.0.2](https://www.omg.org/spec/BPMN/2.0.2) | Formal specification và publication metadata; engine conformance/round-trip phải kiểm thử |
| S05 | [OASIS UBL 2.4](https://docs.oasis-open.org/ubl/os-UBL-2.4/UBL-2.4.html) | Business objects, schemas và invoice-related structures; không coi UBL thay schema hóa đơn mọi quốc gia |
| S06 | [Peppol BIS Billing 3.0](https://docs.peppol.eu/poacc/billing/3.0/) | Trang specification/release May 2026 tại lúc đọc; partner profile, validation/ruleset phải pin |
| S07 | [RFC 7644 — SCIM protocol](https://www.rfc-editor.org/rfc/rfc7644) | HTTP identity provisioning/cross-domain management; kết hợp schema RFC 7643 khi triển khai |
| S08 | [OpenID Connect Core 1.0](https://openid.net/specs/openid-connect-core-1_0.html) | Identity layer trên OAuth2 và xác thực end-user; token validation/security profile cần triển khai đúng |
| S09 | [RFC 9700 — OAuth 2.0 Security BCP](https://www.rfc-editor.org/rfc/rfc9700) | Best Current Practice, January 2025; dùng để review OAuth/OIDC integration |
| S10 | [ISA-95 official overview](https://www.isa.org/standards-and-publications/isa-standards/isa-95-standard) | Tên/phạm vi enterprise-control integration và IEC 62264; chưa đọc full licensed standard. Không tự gửi nội dung tiêu chuẩn có bản quyền vào AI |

SOX là luật/kiểm soát cho tổ chức thuộc phạm vi, không là điều kiện mọi công ty nhỏ. IFRS/local GAAP là chính sách báo cáo tùy pháp nhân; không bắt mọi tenant dùng IFRS. Chuẩn mở vẫn cần semantic validation, license và profile của đối tác.

## 4. Chuẩn tham chiếu chưa xác minh toàn văn hoặc truy cập bị chặn

Các nguồn dưới đây là **điểm tham chiếu cần xác minh tại P0/P1**, không được ghi như bằng chứng đã đọc/chứng nhận:

| ID | Tham chiếu | Trạng thái trong phiên / việc phải làm |
|---|---|---|
| R01 | [ISO/IEC 25010:2023](https://www.iso.org/standard/78176.html) | HTTP 403; đề xuất taxonomy chất lượng. Xác minh metadata và mua/được cấp quyền đọc phần cần thiết nếu sử dụng normative text |
| R02 | [ISO/IEC 27001](https://www.iso.org/standard/27001) | HTTP 403; tham chiếu ISMS. Chứng nhận cần phạm vi tổ chức, vận hành và đánh giá độc lập |
| R03 | [ISO 22301](https://www.iso.org/standard/75106.html) | HTTP 403; khung business continuity tham khảo. Cần BIA và chương trình vận hành thực |
| R04 | [OMG DMN 1.5](https://www.omg.org/spec/DMN/1.5) | HTTP 522 cả trang chính và About-DMN; phiên bản là đề xuất cần xác nhận, không khẳng định mới nhất |
| R05 | [GS1 identification keys](https://www.gs1.org/standards/id-keys) | HTTP 403; GTIN/GLN/SSCC theo đối tác/ngành. Xác minh current General Specifications và quyền sử dụng |
| R06 | [APQC process frameworks](https://www.apqc.org/process-frameworks) | HTTP 403; PCF làm taxonomy tham chiếu, không copy/redistribute nội dung có license khi chưa được phép |
| R07 | [WCAG 2.2](https://www.w3.org/TR/WCAG22/) | HTTP 403 — **cần tải lại và đọc**; mục tiêu AA trong plan cần checklist conformance và test thực tế |

### 4.1 Chuẩn quốc tế bổ sung cần chuyên gia xác nhận (v1.3)

Chưa đọc toàn văn; chuyên gia xác nhận phiên bản/hiệu lực/phạm vi áp dụng trước G0 cho release liên quan. Trạng thái tất cả: chưa xác minh.

| Tham chiếu | Ghi chú cần xác nhận |
|---|---|
| IFRS 18 (thay IAS 1) | Hiệu lực 01/01/2027 theo hiểu biết của agent; ảnh hưởng cấu trúc báo cáo kết quả (FIN-17/FIN-20 nếu dùng IFRS) |
| IFRS 19 | Công bố rút gọn cho công ty con không có trách nhiệm giải trình công khai; xác nhận điều kiện và hiệu lực |
| IAS 7, IFRS 3, IAS 36 | Báo cáo lưu chuyển tiền tệ, hợp nhất kinh doanh, tổn thất tài sản; liên quan CON/AST |
| OWASP API Security Top 10 (2023) | Pin phiên bản, map vào V-SEC/security matrix |
| SAML 2.0 | Federation với IdP doanh nghiệp (bổ sung cho S08/T13) |
| RFC 7643 (SCIM core schema) | Đi cùng S07 (RFC 7644) |
| OpenAPI / AsyncAPI / CloudEvents | Pin phiên bản cụ thể dùng cho contract/event |
| ISO/IEC 27001:2022, ISO 22301:2019 | Xác nhận bản hiện hành (R02/R03 hiện bị 403) |

Không thay bất kỳ nguồn lỗi bằng thông tin suy đoán hoặc snippets tìm kiếm không liên quan. Chưa có cơ sở tuyên bố toàn bộ chuẩn trên là “mới nhất vào ngày phát hành sản phẩm”; MUST rà lại trước G0/G1 và sau thay đổi pháp lý quan trọng.

## 5. Localization Việt Nam — yêu cầu nghiên cứu riêng

Plan chủ đích không gắn một thông tư kế toán/thuế cũ làm quy tắc vĩnh viễn. Phiên nghiên cứu này **chưa xác minh đầy đủ văn bản và hiệu lực pháp lý Việt Nam tại 07/12/2026**, chưa lựa chọn nhà cung cấp hóa đơn điện tử, chữ ký số hoặc payroll. Nguồn tra cứu phải là cổng Bộ Tài chính, cơ quan thuế, Cơ sở dữ liệu quốc gia về văn bản pháp luật và bản văn có hiệu lực; các điểm vào dưới đây không được tính là văn bản đã đọc:

- [Cơ sở dữ liệu quốc gia về văn bản pháp luật](https://vbpl.vn/).
- [Bộ Tài chính](https://mof.gov.vn/).
- [Cổng văn bản Chính phủ](https://vanban.chinhphu.vn/).

Ở G0 thiết kế, agent lập legal applicability register để theo dõi; trước statutory activation/phát hành, finance/tax/legal authority MUST xác minh và ký các rule áp dụng: số văn bản, cơ quan ban hành, hiệu lực/hết hiệu lực/thay thế, loại doanh nghiệp, lĩnh vực, rule bị ảnh hưởng, fixtures và ngày review. Bao gồm chế độ kế toán/VAS, hệ thống tài khoản/báo cáo, VAT/PIT/CIT/withholding nếu scope cần, e-invoice adjustment/replacement, BHXH, chữ ký số, thời gian lưu và bảo vệ dữ liệu cá nhân.

### 5.1 Legal register — văn bản ứng viên cần chuyên gia xác minh (v1.3)

**Cập nhật 07/12/2026:** AI đã tra cứu web để đối chiếu số hiệu, hiệu lực và tình trạng. Phần lớn đối chiếu qua trang tra cứu/tóm tắt (thuvienphapluat.vn, cổng chinhphu.vn, cổng địa phương) và bài phân tích của hãng tư vấn/phần mềm; **chưa đọc toàn văn từng điều**. Cột "Tình trạng xác minh" chỉ phản ánh việc AI đối chiếu nguồn, không phải ý kiến pháp lý. Theo AGENTS mục 8, chuyên gia phụ trách MUST xác minh và ký từng dòng trước phát hành; không dùng bảng này làm căn cứ rule kế toán/thuế khi chưa có chữ ký.

Owner nghiên cứu: agent/localization; owner xác minh pháp lý: finance/tax/legal authority khi triển khai. Hạn ký trước statutory activation/phát hành, không tự coi design approval của agent là chữ ký chuyên môn. Trạng thái pháp lý: chờ chuyên gia ký.

Khi chốt register cho implementation, mỗi rule MUST gắn nguồn chính thức/bản lưu + checksum, điều/khoản, phạm vi doanh nghiệp, ngày áp dụng theo đúng đối tượng (năm tài chính/kỳ thuế/ngày giao dịch), owner cụ thể, ngày review, `candidate/verified/approved/superseded` và chữ ký. Nguồn thứ cấp hoặc ngày hiệu lực mâu thuẫn giữ candidate, không tự resolve bằng suy đoán. Đối chiếu tại **ngày go-live dự kiến và mỗi kỳ liên quan**, không chỉ ngày lập plan 2026; rule sắp hết hạn phải có đường cập nhật, thiếu rule hợp lệ thì fail-closed cho thao tác liên quan. Các bảng PM/ALG/catalog chỉ là thiết kế/fixture tới khi mapping pháp lý tương ứng được duyệt.

| Văn bản | Ban hành → hiệu lực | Tình trạng tại 07/12/2026 | Điểm chính ảnh hưởng ERP | Ảnh hưởng ID | Nguồn (URL) | Tình trạng xác minh |
|---|---|---|---|---|---|---|
| Luật Kế toán 88/2015/QH13 + NĐ 174/2016 (sửa bởi NĐ 151/2018) | 2015 → 01/01/2017 | Còn hiệu lực; Luật được sửa qua các luật khác (VBHN 41/VBHN-VPQH 31/3/2026); có dự thảo sửa NĐ 174 chưa ban hành | Chứng từ, sổ, lưu trữ; chưa có luật kế toán mới | FIN-17, FIN-18, DOC | [thuvienphapluat](https://thuvienphapluat.vn/phap-luat-doanh-nghiep/bai-viet/luat-ke-toan-moi-nhat-2026-va-tong-hop-nghi-dinh-huong-dan-luat-ke-toan-20771.html) | AI đã đối chiếu nguồn 07/12/2026 — chờ chuyên gia ký |
| TT 99/2025/TT-BTC | 27/10/2025 → 01/01/2026 (năm tài chính bắt đầu từ 01/01/2026) | Còn hiệu lực; thay TT 200/2014, TT 75/2015, TT 53/2016, TT 195/2012 | BCĐKT đổi tên "Báo cáo tình hình tài chính"; thêm TK 215 Tài sản sinh học + 2295 dự phòng; tách 8211 thành 82111/82112 (thuế tối thiểu toàn cầu); thêm TK 332 phải trả cổ tức; bỏ TK 611, 631 (kiểm kê định kỳ) và một số TK nguồn vốn (441, 461, 466, 417 — danh sách chính xác đối chiếu Phụ lục II); DN được tự thiết kế chứng từ/sổ, mở rộng TK chi tiết | FIN-17, FIN-18, FIN-20, FIN-21, AST-09, OQ-11 | [thuvienphapluat](https://thuvienphapluat.vn/van-ban/Doanh-nghiep/Thong-tu-99-2025-TT-BTC-huong-dan-Che-do-ke-toan-doanh-nghiep-565484.aspx) | AI đã đối chiếu nguồn 07/12/2026 — chờ chuyên gia ký |
| TT 133/2016/TT-BTC | 2016 → 2017 | Còn hiệu lực; văn bản thay thế mới ở dạng dự thảo (hội thảo lấy ý kiến 02/10/2026). DNNVV được chọn TT 133 hoặc TT 99 (chuyển sang TT 99 phải thông báo cơ quan thuế) | Pack VN cần song song TT 133 và TT 99; theo dõi thông tư thay thế | FIN-17, INT-11, OQ-11 | [thuvienphapluat](https://thuvienphapluat.vn/phap-luat-doanh-nghiep/bai-viet/thong-tu-thay-the-thong-tu-133-2016-tt-btc-che-do-ke-toan-doanh-nghiep-nho-va-vua-15644.html) | AI đã đối chiếu nguồn 07/12/2026 — chờ chuyên gia ký |
| TT 58/2026/TT-BTC (mới bổ sung) | 25/5/2026 → 01/7/2026 | Còn hiệu lực; thay TT 132/2018 (DN siêu nhỏ); hộ/cá nhân kinh doanh được chọn áp dụng | Thêm lựa chọn chế độ kế toán thứ ba cho DN siêu nhỏ | FIN-17, OQ-11 | [thuvienphapluat](https://thuvienphapluat.vn/phap-luat/ho-tro-phap-luat/toan-van-thong-tu-582026ttbtc-huong-dan-che-do-ke-toan-cho-doanh-nghiep-sieu-nho-tu-ngay-172026-ra--271100.html) | AI đối chiếu toàn văn trên thuvienphapluat 07/12/2026; chưa đối chiếu Công báo — chờ chuyên gia ký |
| NĐ 123/2020 sửa bởi NĐ 70/2025 | NĐ 70: 20/3/2025 → 01/6/2025 | **Hết hiệu lực từ 01/7/2026**, bị thay bởi NĐ 254/2026 (áp dụng cho hóa đơn lập 01/6/2025–30/6/2026) | Từ 01/6/2025 bỏ "hủy" hóa đơn đã xuất; sai sót xử lý bằng điều chỉnh (±) hoặc thay thế, có văn bản thỏa thuận; sai tên/địa chỉ chỉ thông báo Mẫu 04/SS-HĐĐT | TAX-04, TAX-12 | [thuvienphapluat](https://thuvienphapluat.vn/ma-so-thue/phap-luat-thue/nguyen-tac-xu-ly-hoa-don-dien-tu-sai-sot-tu-0162025-theo-nghi-dinh-702025-205260.html) | AI đã đối chiếu nguồn 07/12/2026 — chờ chuyên gia ký |
| NĐ 254/2026/NĐ-CP (mới bổ sung) | 30/6/2026 → 01/7/2026 | Còn hiệu lực; thay NĐ 123/2020, NĐ 70/2025 và Điều 1 NĐ 41/2022; hướng dẫn Luật QLT 108/2025 | Không hủy hóa đơn; sai MST/số tiền/thuế suất/hàng hóa → chọn điều chỉnh hoặc thay thế và giữ nguyên phương thức cho các lần sau; HĐ máy tính tiền và tài sản phải đăng ký quyền sở hữu sai → bắt buộc thay thế (trừ trả hàng). HĐ máy tính tiền bắt buộc với tổ chức/hộ/cá nhân bán trực tiếp cho người tiêu dùng trong danh mục ngành mở rộng; hộ/cá nhân doanh thu > 1 tỷ/năm phải dùng HĐĐT có mã hoặc máy tính tiền; HĐ máy tính tiền không bắt buộc chữ ký số; thêm trường hình thức thanh toán. Chứng từ khấu trừ TNCN bắt buộc điện tử, ký số, gửi người nhận và CQT trong ngày lập (Điều 22–29) | TAX-04, TAX-11, TAX-12, POS | [thuvienphapluat](https://thuvienphapluat.vn/phap-luat-doanh-nghiep/bai-viet/chinh-thuc-da-co-nghi-dinh-thay-the-nghi-dinh-123-va-nghi-dinh-70-ve-hoa-don-dien-tu-nghi-dinh-254-2026-nd-cp-22136.html); [chứng từ khấu trừ](https://thuvienphapluat.vn/phap-luat-doanh-nghiep/bai-viet/quy-dinh-moi-ve-khau-tru-thue-tncn-2026-theo-nghi-dinh-254-2026-nd-cp-22170.html) | AI đã đối chiếu nguồn 07/12/2026 — chờ chuyên gia ký |
| TT 32/2025/TT-BTC | 31/5/2025 → 01/6/2025 | Thay TT 78/2021; theo nguồn thứ cấp đã bị thay bởi TT 91/2026 từ 01/7/2026 | Ký hiệu "X" HĐ TMĐT, lập HĐ sau đối soát cho một số ngành, tiêu chí rủi ro cao | TAX-12 | [neac.gov.vn](https://neac.gov.vn/vi/tin-tuc-su-kien/detail/trien-khai-thong-tu-ve-hoa-don-dien-tu-tu-may-tinh-tien-669.htm) | AI đã đối chiếu nguồn 07/12/2026 — chờ chuyên gia ký |
| TT 91/2026/TT-BTC (mới bổ sung) | 30/6/2026 → 01/7/2026 | Còn hiệu lực (hướng dẫn NĐ 254) | Mẫu số 1 chữ số, ký hiệu 6 ký tự (X, F, G, H); xử lý HĐ sai sót tại Điều 10; HĐ điều chỉnh ghi "Điều chỉnh cho hóa đơn Mẫu số… ký hiệu… số… ngày…" | TAX-04, TAX-12 | [luatvietan](https://luatvietan.vn/thong-tu-91-2026-tt-btc.html) | Không tìm được nguồn chính thức — chưa xác minh |
| QĐ 1450/QĐ-TCT (07/10/2021, sửa QĐ 1510/QĐ-TCT 2022) | — | **Hết hiệu lực**: thay bởi QĐ 1306/QĐ-CT (13/6/2025), rồi QĐ 1233/QĐ-CT (27/8/2026, hiệu lực từ ngày ký; phụ lục ghi 28/8 — cần đối chiếu) | Schema XML hiện hành theo QĐ 1233; chuyển tiếp thông điệp 2.1.0 → 2.1.1; số tối đa 21 chữ số, thập phân tối đa 6 | TAX-12, V-TAX-01 | [QĐ 1306](https://thuvienphapluat.vn/van-ban/Thue-Phi-Le-Phi/Quyet-dinh-1306-QD-CT-2025-thanh-phan-chua-du-lieu-nghiep-vu-hoa-don-chung-tu-dien-tu-664897.aspx); [QĐ 1233 PDF](https://cdn.thuvienphapluat.vn/phap-luat/2022-2/DTML/290826/Quyet-dinh-1233.pdf) | AI đã đối chiếu nguồn 07/12/2026 — chờ chuyên gia ký |
| Luật GTGT 48/2024/QH15 (sửa bởi Luật 90/2025, Luật 149/2025 hiệu lực 01/01/2026, Luật 09/2026/QH16 áp dụng từ 01/01/2026) | 26/11/2024 → 01/7/2025 | Còn hiệu lực, đã sửa nhiều lần | Luật 149/2025 sửa đối tượng không chịu thuế, thuế suất phế liệu, bãi bỏ khoản 3 Điều 12 và điểm c khoản 9 Điều 15; Luật 09/2026 thay ngưỡng 500 triệu của hộ kinh doanh bằng mức Chính phủ quy định | TAX-06, ALG-29, AP-10 | [Luật 149 — chinhphu](https://vanban.chinhphu.vn/?classid=1&docid=216588&pageid=27160&typegroupid=3); [Luật 09/2026](https://thuvienphapluat.vn/van-ban/Thue-Phi-Le-Phi/Luat-sua-doi-Luat-Thue-thu-nhap-ca-nhan-Luat-Thue-gia-tri-gia-tang-2026-703956.aspx) | AI đã đối chiếu nguồn 07/12/2026 — chờ chuyên gia ký (ngày hiệu lực chung Luật 09/2026: nguồn ghi 24/4 hoặc 15/5/2026, chưa thống nhất) |
| NĐ 181/2025/NĐ-CP + TT 69/2025/TT-BTC (mới bổ sung) | 30/6/2025 → 01/7/2025 | Còn hiệu lực (không thấy văn bản sửa) | Điều 26: khấu trừ GTGT đầu vào khi hàng hóa/dịch vụ từ **5 triệu** (gồm thuế) có chứng từ TTKDTM; cộng dồn nhiều lần mua cùng người bán trong ngày; trả chậm đến hạn không TTKDTM phải điều chỉnh giảm | AP-10, TAX-06 | [ihoadon (tóm tắt)](https://ihoadon.vn/hddt/thanh-toan-khong-dung-tien-mat-tu-01-7-2025-tai-nghi-dinh-181-2025-nd-cp.html) | Không tìm được nguồn chính thức — chưa xác minh (nội dung nhất quán nhiều nguồn thứ cấp) |
| NQ 204/2025/QH15 giảm GTGT (mới bổ sung) | 17/6/2025 → 01/7/2025–31/12/2026 | Còn hiệu lực tới 31/12/2026 | Thuế suất 8% cho nhóm hàng được giảm; rule pack cần effective_to 31/12/2026 | TAX-06 | — | Không tìm được nguồn chính thức — chưa xác minh |
| Luật TNDN 67/2025/QH15 + NĐ 320/2025 + TT 20/2026 (sửa bởi Luật 09/2026/QH16) | Luật 14/6/2025 → 01/10/2025, áp dụng kỳ tính thuế 2025; NĐ 320: 15/12/2025 | Còn hiệu lực; NĐ 320 có văn bản đính chính (20/3/2026) | Chi phí được trừ: khoản chi từ 5 triệu/lần phải có chứng từ TTKDTM (trước 20 triệu); thuế suất 15% (DT ≤ 3 tỷ), 17% (3–50 tỷ) có xét quan hệ liên kết; Luật 09/2026 thêm miễn TNDN cho DN doanh thu dưới mức Chính phủ quy định | TAX-09, AP-10 | [NĐ 320](https://thuvienphapluat.vn/van-ban/Doanh-nghiep/Nghi-dinh-320-2025-ND-CP-huong-dan-Luat-Thue-thu-nhap-doanh-nghiep-665051.aspx) | AI đã đối chiếu nguồn 07/12/2026 — chờ chuyên gia ký (TT 20/2026 và NQ 43/2026/QH16 giảm thuế 2026–2027 chưa xác minh) |
| Luật TNCN 109/2025/QH15 (thay Luật TNCN 2007; sửa bởi Luật 09/2026/QH16) + NĐ 253/2026 | Luật 10/12/2025 → 01/7/2026; biểu thuế, giảm trừ (Điều 8–11, 29) áp dụng từ kỳ tính thuế 2026; NĐ 253: 30/6/2026 → 01/7/2026 | Còn hiệu lực | Biểu lũy tiến 5 bậc 5/10/20/30/35% (ngưỡng 10/30/60/100 triệu/tháng); giảm trừ 15,5 triệu/tháng bản thân, 6,2 triệu/người phụ thuộc, áp dụng cả năm 2026; khấu trừ 10% vãng lai từ 5 triệu/lần (trước 2 triệu); giảm trừ y tế/giáo dục tối đa 47 triệu/năm; tiền ăn ca > 1,2 triệu/tháng chịu thuế | TAX-11, ALG-31, PAY | [Luật 109](https://thuvienphapluat.vn/van-ban/Thue-Phi-Le-Phi/Luat-Thue-thu-nhap-ca-nhan-2025-so-109-2025-QH15-665870.aspx); [NĐ 253 — vbpl](https://vbpl.vn/en/van-ban/chi-tiet/nghi-dinh-so-253-2026-nd-cp-quy-dinh-chi-tiet-mot-so-dieu-va-bien-phap-de-to-chuc-huong-dan-thi-hanh-luat-thue-thu-nhap-ca-nhan--56844f80-7e93-11f1-92c2-fd52353fce98) | AI đã đối chiếu nguồn 07/12/2026 — chờ chuyên gia ký (thông tư hướng dẫn TNCN 2026 chưa tìm thấy) |
| Luật Quản lý thuế 108/2025/QH15 + NĐ 252/2026 (mới bổ sung) | Luật 10/12/2025 → 01/7/2026; NĐ 252: 30/6/2026 → 01/7/2026 | Còn hiệu lực; giao dịch điện tử toàn bộ theo lộ trình trước 01/01/2027 | Khai bổ sung, quản lý thuế TMĐT, phân bổ GTGT; là căn cứ của NĐ 254, TT 90, TT 91 | TAX-*, AP-10 | [nghean.gov.vn](https://quanthanh.nghean.gov.vn/truyen-thong-chinh-sach-tro-giup-phap-ly-pho-bien-phap-luat-va-tiep-can-thong-tin/gioi-thieu-luat-quan-ly-thue-so-108-2025-qh-15-1029644) | AI đã đối chiếu nguồn 07/12/2026 — chờ chuyên gia ký (NĐ 252 chỉ có nguồn hãng tư vấn) |
| TT 86/2024/TT-BTC → TT 90/2026/TT-BTC đăng ký thuế (mới bổ sung) | TT 86: 23/12/2024 → 06/02/2025; TT 90: 30/6/2026 → 01/7/2026 | TT 90 còn hiệu lực, thay TT 86 | Từ 01/7/2025 số định danh cá nhân dùng thay MST của cá nhân/hộ kinh doanh; người nước ngoài không có số định danh vẫn dùng MST do CQT cấp; MST 10 số cho kê khai thuế tối thiểu toàn cầu | MDM-05, PAY, TAX-11 | [xaydungchinhsach.chinhphu.vn](https://xaydungchinhsach.chinhphu.vn/mot-so-diem-moi-cua-thong-tu-90-2026-tt-btc-ve-dang-ky-thue-11926071714240164.htm) | AI đã đối chiếu nguồn 07/12/2026 — chờ chuyên gia ký |
| Luật BHXH 41/2024/QH15 | 29/6/2024 → 01/7/2025 | Còn hiệu lực | Căn cứ đóng BHXH bắt buộc: sàn = mức tham chiếu, trần = 20 × mức tham chiếu (= lương cơ sở khi chưa bãi bỏ); BHTN trần 20 × lương tối thiểu vùng | PAY-09, ALG-31 | [xaydungchinhsach.chinhphu.vn](https://xaydungchinhsach.chinhphu.vn/toan-van-luat-so-41-2024-qh15-bao-hiem-xa-hoi-119240723163650489.htm) | AI đã đối chiếu nguồn 07/12/2026 — chờ chuyên gia ký |
| NĐ 161/2026/NĐ-CP lương cơ sở (mới bổ sung) | 15/5/2026 → 01/7/2026 | Còn hiệu lực | Lương cơ sở 2.530.000 đ từ 01/7/2026 (trước đó 2.340.000 đ) → trần BHXH 50,6 triệu (trước 46,8 triệu); cần effective-dated | PAY-09 | [hatinh.gov.vn](https://hatinh.gov.vn/vi/bai-viet/tang-luong-co-so-tu-0172026) | AI đã đối chiếu nguồn 07/12/2026 — chờ chuyên gia ký |
| NĐ 293/2025/NĐ-CP lương tối thiểu vùng (mới bổ sung) | 10/11/2025 → 01/01/2026 | Còn hiệu lực; thay NĐ 74/2024 | Vùng I–IV: 5.310.000 / 4.730.000 / 4.140.000 / 3.700.000 đ/tháng; vùng theo danh mục xã/phường mới | PAY-09 | [xaydungchinhsach.chinhphu.vn](https://xaydungchinhsach.chinhphu.vn/tu-1-1-2026-muc-luong-toi-thieu-duoc-tang-bao-nhieu-119251111091442629.htm) | AI đã đối chiếu nguồn 07/12/2026 — chờ chuyên gia ký |
| TT 48/2019/TT-BTC (sửa bởi TT 24/2022) | 2019; TT 24: 25/5/2022 | Tiếp tục hiệu lực theo QĐ 1760/QĐ-BTC (01/7/2026) **đến khi có văn bản thay thế nhưng không quá 31/12/2026**; dự thảo thay thế thêm dự phòng tài sản sinh học | Rule pack dự phòng cần effective_to 31/12/2026 và chờ văn bản mới cho năm 2027 | FIN-21 | [thoibaotaichinhvietnam (Bộ Tài chính)](https://thoibaotaichinhvietnam.vn/thong-tu-so-452013tt-btc-va-thong-tu-so-482019tt-btc-tiep-tuc-co-hieu-luc-200058.html) | AI đã đối chiếu nguồn 07/12/2026 — chờ chuyên gia ký |
| NĐ 132/2020 (sửa bởi NĐ 20/2025: 10/02/2025 → 27/3/2025, áp dụng kỳ 2024) | — | Chỉ áp dụng tới kỳ tính thuế 2025; **thay bởi NĐ 255/2026** (30/6/2026 → 01/7/2026, áp dụng từ kỳ tính thuế 2026) | NĐ 255: thêm quan hệ liên kết do mượn/cho mượn tài sản; ngưỡng miễn hồ sơ và CbCR thay đổi (số liệu chưa thống nhất giữa nguồn) | TAX-13 | [NĐ 20 — chinhphu](https://vanban.chinhphu.vn/?pageid=27160&docid=212716); [NĐ 255 — KPMG](https://kpmg.com/vn/vi/insights/2026/07/vietnam-issues-new-transfer-pricing-decree-2026.html) | NĐ 20: AI đã đối chiếu nguồn 07/12/2026 — chờ chuyên gia ký; NĐ 255: Không tìm được nguồn chính thức — chưa xác minh |
| Luật BVDLCN 91/2025/QH15 + NĐ 356/2025/NĐ-CP | Luật 26/6/2025 → 01/01/2026; NĐ 356: 31/12/2025 → 01/01/2026 | Còn hiệu lực; **NĐ 13/2023 hết hiệu lực từ 01/01/2026**; xử phạt theo NĐ 330/2026 (chưa xác minh) | Mở rộng dữ liệu nhạy cảm (tài khoản số, vị trí, lịch sử giao dịch ngân hàng); chứng minh thời điểm/nội dung đồng ý; phản hồi yêu cầu chủ thể; phạt tới 5% doanh thu | GRC-09, V-PRV-01 | [luatvietnam](https://luatvietnam.vn/linh-vuc-khac/luat-bao-ve-du-lieu-ca-nhan-moi-nhat-va-van-ban-huong-dan-883-106497-article.html) | Không tìm được nguồn chính thức — chưa xác minh |
| Luật An ninh mạng 116/2025/QH15 | 10/12/2025 → 01/7/2026 | Còn hiệu lực; thay Luật ANM 2018 và Luật ATTTM 2015 | Nghĩa vụ lưu trữ dữ liệu người dùng tại VN (Điều 25.3) | GRC-09, deployment/residency | [vanban.chinhphu.vn](https://vanban.chinhphu.vn/?classid=1&docid=216499&orggroupid=1&pageid=27160) | AI đã đối chiếu nguồn 07/12/2026 — chờ chuyên gia ký |
| NĐ 53/2022/NĐ-CP → NĐ 333/2026/NĐ-CP | NĐ 333: 19/8/2026, hiệu lực từ ngày ký | NĐ 53/2022 bị thay bởi NĐ 333/2026 (bộ NĐ 327–333/2026 hướng dẫn Luật ANM 2025) | Giữ khung lưu trữ dữ liệu tại VN, đổi phạm vi dữ liệu (bỏ "dữ liệu mối quan hệ người dùng"); DN tự chọn hình thức lưu trữ | GRC-09, deployment/residency | [luatvietnam](https://luatvietnam.vn/tin-van-ban-moi/da-co-nghi-dinh-333-2026-nd-cp-quy-dinh-chi-tiet-va-bien-phap-thi-hanh-luat-an-ninh-mang-186-111749-article.html) | Không tìm được nguồn chính thức — chưa xác minh |
| NĐ 23/2025/NĐ-CP | 21/02/2025 → 10/4/2025 | Còn hiệu lực; thay NĐ 130/2018 và NĐ 48/2024 | Chữ ký điện tử và dịch vụ tin cậy; chứng thư số công cộng tối đa 3 năm | TAX-12, chữ ký số trong chứng từ | [pbgdplthainguyen.gov.vn](https://pbgdplthainguyen.gov.vn/index.php/news/gioi-thieu-noi-dung-van-ban-phap-luat-moi/quy-dinh-ve-chu-ky-dien-tu-va-dich-vu-tin-cay-1168.html) | AI đã đối chiếu nguồn 07/12/2026 — chờ chuyên gia ký |
| NQ 202/2025/QH15 sắp xếp ĐVHC cấp tỉnh + các NQ UBTVQH sắp xếp cấp xã (16/6/2025) + QĐ 19/2025/QĐ-TTg mã ĐVHC | NQ 202: 12/6/2025, hiệu lực ngay; đơn vị mới hoạt động 01/7/2025 | Còn hiệu lực | 63 → 34 tỉnh/thành; không tổ chức cấp huyện; 3.321 xã/phường/đặc khu; danh mục/mã ĐVHC mới | MDM-05, địa chỉ trên hóa đơn, vùng lương PAY-09 | [thuvienphapluat](https://thuvienphapluat.vn/van-ban/Bo-may-hanh-chinh/Nghi-quyet-202-2025-QH15-sap-xep-don-vi-hanh-chinh-cap-tinh-648951.aspx) | AI đã đối chiếu nguồn 07/12/2026 — chờ chuyên gia ký (QĐ 19/2025/QĐ-TTg chưa xác minh) |
| Công báo số 1565+1566 (16/11/2025) — Phụ lục II TT 99/2025/TT-BTC (danh mục tài khoản) | 16/11/2025 → 01/01/2026 | Nguồn Công báo chính thức; bản trích tự động bị lệch dòng tên TK | Danh mục TK TT 99: bỏ cấp 2 của 111/112/156/211/213/334/511/521…, bỏ 611/631, TK mới 2414/2295/1383/332/82111-82112 | FIN-17, MDM-06, AST-09, INV-06 | [congbao](https://congbao.chinhphu.vn/van-ban/thong-tu-so-99-2025-tt-btc-46529.htm) | Chưa đối chiếu PDF gốc — MUST đối chiếu trước khi chốt CoA mẫu (ERP-POSTING-MATRIX.md §5) |
| Dự thảo thông tư thay thế TT 133/2016 | Chưa ban hành | Dự thảo; TT 99 không thay TT 133 | Theo dõi để cập nhật pack VN/CoA TT 133 (xem dòng TT 133) | FIN-17, MDM-06, OQ-11 | [thuvienphapluat](https://thuvienphapluat.vn/ma-so-thue/phap-luat-thue/thong-tu-992025-co-thay-the-thong-tu-1332016-che-do-ke-toan-doanh-nghiep-nho-va-vua-213873.html) | Chưa có nguồn chính thức — chỉ nguồn thứ cấp |
| "TT 46/2025 sửa TT 133" (tin chưa xác minh) | Không rõ | Chỉ thấy ở nguồn thứ cấp | Nếu có thật, ảnh hưởng CoA/mẫu BCTC TT 133 | FIN-17, MDM-06 | — | Chưa có nguồn chính thức — không dùng làm căn cứ rule pack |

Chưa xác minh được: thời hạn lưu trữ hóa đơn/chứng từ theo NĐ 254/Luật Kế toán hiện hành; thông tư hướng dẫn Luật TNCN 2026; nội dung NQ 43/2026/QH16; mức doanh thu miễn thuế hộ kinh doanh/DN do Chính phủ quy định theo Luật 09/2026/QH16; tỷ lệ đóng BHXH/BHYT/BHTN chi tiết theo bên đóng.

Mỗi country pack phải có `country/jurisdiction`, `policy_version`, `effective_from/to`, `approved_by`, reference và migration/retroactive strategy. Không tự suy “doanh nghiệp nhỏ” đồng nghĩa đủ điều kiện dùng một chế độ kế toán cụ thể. Mở thêm nước là một workstream nghiệp vụ và kiểm chứng riêng, không chỉ thêm translation file.

## 6. POC để quyết định công nghệ phù hợp nhất

Không có công nghệ nhanh nhất độc lập với data, query, đội ngũ và ngân sách. ADR-002 đã accepted (.NET 10 LTS, 07/12/2026): Java/Spring là phương án đã cân nhắc, không POC lại. Các phép thử dưới đây dùng cùng dataset/workload, cùng durability/isolation và ngân sách phần cứng khi so phương án database/hạ tầng (vd managed PG17 vs PG18 CloudNativePG trong ADR-005) và xác nhận cấu hình .NET:

| Nhóm đánh giá | Phép thử cần có | Điều kiện loại |
|---|---|---|
| Tính đúng | Journal, FX/rounding, stock race, idempotency, tenant escape | Sai tiền/quantity hoặc leak dữ liệu là blocker dù throughput cao |
| OLTP | Order 100 lines, posting, partial receipt, indexed history | Vi phạm SLO approved sau tuning hợp lý |
| Batch/report | Depreciation/close/MRP/consolidation theo scope | Batch làm nghẽn write path hoặc kết quả không reconcile |
| Resilience | Crash/failover/restore/replay/mixed-version | Không đạt RPO/RTO hoặc side effect nhân đôi |
| Operability | Trace lỗi, backfill, onboarding/move tenant, patch | Thiếu kỹ năng vận hành hoặc không có upgrade/backup support |
| TCO | Cost/successful transaction và 3–5 năm vận hành | Chỉ rẻ ở demo nhưng HA/DR/license/support vượt funding |
| Ecosystem | Localization, connectors, hiring, support/license lifecycle | Thành phần hết hỗ trợ hoặc license không phù hợp mô hình kinh doanh |

Spike xác nhận cấu hình ADR-002 và các ADR hạ tầng dùng **spike P0/đầu P1** (SEQ-01 ngoại lệ (i)): code bỏ đi trong `spikes/`, quy mô thu nhỏ, timebox 2–4 tuần, chỉ là evidence cho ADR và không thay gate; không build hai ERP hay so lại .NET/Java. MUST lưu schema/query plans/scripts/versions/hardware/data manifest và cả kết quả thất bại, ghi rõ quy mô thu nhỏ. Tiêu chí chốt trước đo; không chọn lại trọng số để hợp thức hóa stack. Benchmark ở quy mô đầy đủ vẫn thuộc verification của release (G6).

## 7. Allowed APIs và chống suy đoán

Đây là plan greenfield ở mức capability/architecture, chưa thiết kế method signature ứng dụng. “Allowed APIs” hiện gồm các **nhóm giao diện đã có tài liệu**, không phải lời hứa endpoint tự tồn tại:

- ASP.NET Core/EF/Npgsql của version pin trong ADR; đọc reference trước dùng extension/method mới.
- PostgreSQL DDL/DML/RLS/partitioning từ tài liệu major được chọn; SQL constraints phải được integration test.
- OIDC/OAuth/SCIM theo specifications và profile IdP đã chọn.
- Event transport/workflow qua SDK/API chính thức tương thích server version; không giả định Temporal nhận BPMN.
- E-invoice/bank/EDI theo tài liệu/sandbox đối tác đã ký scope; không tự đặt payload/status/endpoint production.

Agent MUST không invent method signature, gọi API từ docs khác major hoặc giả định provider có chức năng chỉ vì database engine có. Trước merge tích hợp cần compatibility evidence (version/docs); contract tests chạy ở verification của release.

## 8. Những gì nghiên cứu này chưa chứng minh

- Chưa benchmark stack, tạo dataset 1 tỷ dòng hoặc mô phỏng 1 triệu tài khoản.
- Chưa có customer/domain discovery, build-vs-buy báo giá, cloud region/TCO hoặc workload telemetry.
- Chưa legal sign-off/localization country pack; chưa full-text review các ISO/IFRS/ISA có bản quyền.
- Chưa có conformance, ASVS audit, pentest, ISO certification hoặc triển khai được công nhận ở Tier 1.

Các khoảng trống này là task/gate bắt buộc trong plan; không được bỏ khỏi báo cáo khi agent tiếp tục triển khai.

## 9. Kết luận bổ sung cho UI/UX và dynamic ERP

Baseline mới dùng shared design system với accessible primitives, table virtualization riêng, typed forms và query cache scoped; đây là lựa chọn theo đặc thù form/grid ERP, chưa phải kết quả so sánh mọi UI framework. Public Next.js và private React/Vite tách cache/auth; SSR phục vụ SEO công khai, không public hóa ERP.

Dynamic config phải có registry/scope/schema/effectivity/version/approval/rollback, policy snapshot và cache invalidation; feature flags không thay business authorization. Algorithms dùng deterministic baselines trước optimizer/ML, chỉ thêm khi có scope/KPI/resource budget. Chi tiết implementation/acceptance nằm ở ERP-EXPERIENCE, ERP-ALGORITHMS và ERP-IMPLEMENTATION-BLUEPRINT.

Các package frontend ngoài những nguồn trên là baseline đề xuất, chưa pin version hay cài đặt. Agent phải kiểm tra official support/license/API của version lựa chọn khi code; không dùng danh sách này làm bằng chứng bundle performance, component conformance hoặc dependency compatibility đã pass.

## 10. Nguồn công nghệ cần bổ sung (v1.3)

Công nghệ dưới đây có trong plan/baseline nhưng chưa có research đã đọc. Trạng thái tất cả: **chưa tải/chưa xác minh**; ADR MUST ghi version, license, support và ngày truy cập trước khi pin.

| Công nghệ | Việc cần xác minh |
|---|---|
| PgBouncer | Pooling mode với RLS/session context (V-SEC-02) |
| OpenSearch | Version, license, security/tenant filtering |
| S3-compatible object storage | Tính tương thích API, versioning/immutability, presigned URL |
| Parquet / Iceberg | Phiên bản spec, engine hỗ trợ cho BI/CDC |
| Kubernetes | Version support, multi-tenant isolation |
| Prometheus / Grafana | Version, license, retention |
| OpenTofu / Terraform | License, state management |
| Vite | Version tương thích React/TypeScript đã pin |
| Tailwind CSS | Version, tương thích shadcn/ui |
| TanStack Query | Version, API, cache scoping theo tenant/company |
| React Hook Form / Zod | Version, tương thích |
| AG Grid | Edition/license, keyboard/a11y (nếu dùng) |
| k6 / Gatling / Locust | Open arrival-rate, giới hạn generator |
| Valkey | Version, license, persistence (T14 mới là topics chung) |

## 11. Nghiệp vụ doanh nghiệp và best practice đã chọn

Danh mục nguồn L01..06 (VErp), B01..11 (tài liệu ERP chính thức), C01..04 (case doanh nghiệp), quyết định áp dụng và acceptance mapping được ghi tại [ERP-BUSINESS-PRACTICES](ERP-BUSINESS-PRACTICES.md). Evidence có URL/final URL, ngày truy cập, hash nội dung và trích đoạn đã dùng; source nội bộ ghi file/hash/commit tại [business-practices/evidence.json](../.erp-research/business-practices/evidence.json). Không gửi code nội bộ vào truy vấn web; không chạy app/test hoặc đọc database khách hàng.

Phương án được chọn: trade dùng O2C/P2P liên kết chứng từ theo dòng, nhận/giao/bill/thu riêng; hàng tồn có three-way match và hold, perpetual stock–GL, return/credit/refund có lineage, bank reconcile và khóa kỳ theo quyền. Manufacturing/QC/HR/payroll/retail nâng cao chỉ theo release/vertical được giao. Tính năng vendor có nhưng yếu hơn kiểm soát của plan (manual payment override, sửa ledger/generated entry, hook SQL/JS) không tự trở thành baseline.

Các case Rocin Enterprises, Kyi Myanmar Trading, Sequoia Healthcare và PetsPlus cho ví dụ về chi nhánh/approval/banking, tích hợp mua–bán–kho–finance, BOM/QC/service và quản trị public content. Không suy case tại nước khác xác nhận thuế/BHXH/HĐĐT Việt Nam; không dùng con số marketing hoặc so sánh vendor trong case làm bằng chứng lựa chọn kỹ thuật. Gap legal/TT58, provider/sandbox và capacity vẫn giữ trạng thái pending theo REQUIREMENTS §12.

## 12. Research cho quyết định tự chủ và giới hạn evidence

- FPT Cloud được chọn làm provider thiết kế, PG18 CloudNativePG và Barman Cloud CNPG-I plugin được chọn cho DB/backup; official project README tại [GitHub](https://raw.githubusercontent.com/cloudnative-pg/plugin-barman-cloud/main/README.md) xác nhận thành phần plugin, **không chứng minh compatibility/durability/restore**. Phải pin operator/plugin/Barman/PostgreSQL/license từ release docs ở WP-00, kiểm P0/verification theo SEQ. Không suy FPT marketing page chứng minh AZ/SLA/KMS/Object Lock/giá.
- URL documentation backup cũ chuyển bằng meta-refresh; URL plugin `/docs/` trả 404, trang backup mới có lần trả body rỗng. Evidence ghi cả thất bại và không coi các trang đó là nội dung đã đọc thành công. VNPT Invoice/signer là lựa chọn adapter thiết kế; endpoint/credentials/cert/schema chưa được xác minh nên không invent API.
- Đối chiếu TT58 bổ sung: nguồn toàn văn thứ cấp bị 403; tìm kiếm không cung cấp nguồn gốc đủ tin cậy; cổng VBPL chuyển về trang chủ. Không xác nhận nội dung/ngày hiệu lực/CoA/forms bằng HTTP 200 hoặc kết quả TT58/2016 khác chủ đề. Thông tin legacy trong legal register vẫn candidate, **không phải rule pack approved**.
- Quyết định thiết kế đã đóng; statutory bindings/chữ ký chuyên môn, provider contract/sandbox, P0 spike/usability và runtime verification là evidence phải thu ở giai đoạn tương ứng. [Evidence bổ sung](../.erp-research/decisions/evidence.json) lưu URL/status/giới hạn và hash, không chứa secret/source khách hàng. Mọi fixture mới là synthetic, không công bố thuế suất/tỷ lệ BH/tỷ giá đó áp dụng thực tế.
