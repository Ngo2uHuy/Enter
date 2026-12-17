# Quyết định triển khai — baseline để khởi động ERP

Phiên bản 1.0.1 — 07/12/2026, Asia/Saigon. Người dùng giao agent **tự quyết toàn bộ lựa chọn còn mở** và rà soát hoàn thiện để bắt đầu code. Tài liệu này chốt lựa chọn thiết kế, có hiệu lực thay các ô `proposed/chờ chọn` tương ứng ở bộ plan 1.3.x; không tạo kết quả benchmark, chữ ký pháp lý, hợp đồng vendor hay quyền production.

## 1. Phạm vi và trạng thái

- Bắt đầu bằng **S1**, thương mại/phân phối tại Việt Nam, SaaS; VND functional currency, vi-VN/Asia/Ho_Chi_Minh, năm tài chính lịch mặc định. Pack cho pháp nhân dùng ngoại tệ vẫn thuộc FIN-20, không bị bỏ khỏi scope.
- [release-manifest.json](release-manifest.json) là danh sách máy đọc: 378 capability giữ nguyên ID/tier; S1 gồm toàn bộ tier S trừ CRM/WEB/BIA/PAY-09 và đủ 11 lát S1. S2 hoàn tất tier S; M/E/T hoàn tất các tier tương ứng. Manufacturing là vertical mẫu đầu cho M; PRJ/SVC/RET và các module khác vẫn có trong roadmap tier, entitlement quyết định module tenant sử dụng. Không xóa ID khỏi một release để test sớm.
- [workload-manifest.json](workload-manifest.json) chốt target S1/S2/M/E/T; [release-state.json](../release-state.json) khởi tạo S1 ở `design_baseline_decided`, `code_complete=false`, `runtime_tests_allowed=false`.
- `design_selected` nghĩa là agent đã chọn phương án theo ủy quyền. `evidence_pending` là chưa đo/đọc được nguồn/xác minh thực; không đồng nghĩa còn hỏi người dùng lựa chọn thông thường. G0/G1..G7 chỉ `passed` khi có đúng bằng chứng; task lập plan không tự đóng gate.
- Không có khách hàng pilot hoặc người ký pháp lý thật được chỉ định trong phiên này. Dùng ba tenant synthetic (trade, microbusiness, multi-company), ít nhất hai company/tenant và các role ở §5 để thiết kế/fixtures; không gọi đó là customer discovery/UAT thực.

## 2. ADR đã chọn

Context chung: greenfield ERP nhiều tenant/company, decimal/ACID, scope/release/SEQ và ràng buộc security ở AGENTS giữ nguyên. Bằng chứng hiện có là research T01..27, [best practice](ERP-BUSINESS-PRACTICES.md), source VErp và review tài liệu. Các spike/benchmark còn thiếu là công việc P0/verification đã có tiêu chí, không được tự ghi pass. Owner dưới đây là **vai trò chịu trách nhiệm**, không phải người thật đã ký. Owner kỹ thuật do agent thực hiện tới khi có đội triển khai; pháp lý/nghiệp vụ production cần người đủ thẩm quyền.

| ADR / owner | Phương án so sánh và quyết định `design_selected` | Rủi ro, evidence và đường thay đổi |
|---|---|---|
| ADR-001 / Product, architect | Giữ build ERP mới theo phạm vi người dùng; dùng VErp/Dynamics/Odoo/ERPNext làm đối chứng. Trade là use case đầu, manufacturing là vertical mẫu M | Build tốn thời gian/localization; TCO vendor chưa có báo giá. Không mua license hoặc đổi sang customize ERP khác ngầm; đổi hướng cần ADR/scope decision |
| ADR-002 / Tech lead | .NET 10 LTS + ASP.NET Core + EF Core/Npgsql 10; giữ lựa chọn .NET đã accepted, không so lại Java | Pin SDK/patch/package ở WP-00 theo support/security thực, không lấy ngày lập plan làm lock vĩnh viễn. Runtime upgrade riêng trước 05/2028 theo BLUEPRINT §10 |
| ADR-003 / Security, architect | Shared DB/cell + FORCE RLS, app policy RBAC/contextual authorization; tenant-shared và company-scoped explicit. Một tenant một writer/home cell | RLS/pooling và cross-company escape cần spike G0 + verification release. Khi tải/residency yêu cầu, move toàn tenant sang dedicated cell có fencing, không shard company ngầm |
| ADR-004 / Finance architect | Decimal storage/rounding theo blueprint; chọn Q1..Q18 tại §4, account determination theo role/pack; GL immutable, balance kiểm ở DB | Design không thay legal approval. Thay policy có effective revision, không rewrite posted history; rollback nghiệp vụ qua reversal/adjustment |
| ADR-005 / Platform, DBA/SRE | **FPT Cloud là provider thiết kế chính**, địa điểm chính Hà Nội, DR TP.HCM; **PostgreSQL 18 tự vận hành bằng CloudNativePG**, backup plugin/Barman Cloud tương thích version operator + S3-compatible storage. CMC là fallback cùng topology nếu FPT không đáp ứng điều kiện | Đây là chọn kiến trúc, chưa xác nhận AZ độc lập/quota/SLA/KMS/Object Lock/giá. Không giả managed PG18 có sẵn. Không mua/deploy; trước đặt hạ tầng phải chứng minh failure domains, PITR/restore, residency và giá trong budget. Đổi sang managed PG17 chỉ qua amendment ADR và matrix PG17/18; không tự đổi giữa coding |
| ADR-006 / Integration | S1: PostgreSQL transactional outbox + .NET worker/inbox/dedup, durable job table; không broker/workflow engine riêng. M: Temporal chỉ khi orchestration dài thực sự trong scope; E: Kafka cho nhiều consumer/replay/OLAP | Adapter version/license/support pin lúc đưa vào. Broker không mang exactly-once xuyên DB/provider; rollback transport giữ outbox/inbox và business references |
| ADR-007 / DBA | journal_line/stock_movement partition tháng theo posting_date; audit/outbox theo created_at; header và business-uniqueness registry giữ riêng (§3). Một cell S1, thêm cell theo số đo | Partition không thay unique/FK/restore. Không Citus ở baseline; schema/query design tương thích PG17/18. Thay key/partition cần expand/contract và reconcile |
| ADR-008 / Data lead | S1/S2 operational reports đọc projection/primary đúng watermark, PostgreSQL search; E chọn Kafka → ClickHouse cho OLAP, object archive/Parquet. OpenSearch/Iceberg chỉ khi có requirement đo được | ACL/downstream freshness/reconciliation phải test; OLAP không là số dư authoritative. Rebuild projection từ immutable nguồn; không buộc dựng lake/search cluster từ S1 |
| ADR-009 / Localization, integration | Pack VN versioned; TT99 mặc định, TT133/TT58 riêng, không fallback cross-pack. **VNPT Invoice** là adapter HĐĐT đầu, **VNPT SmartCA** cho remote signing; MISA meInvoice là phương án thay adapter. Bank S1 dùng file, schema adapter đầu cho Vietcombank sau nhận đúng tài liệu | Không invent endpoint/payload/chứng thư, không có credentials thật trong repo. Tên vendor là lựa chọn thiết kế; tài liệu/sandbox/cert còn cần cấp và đối chiếu. Production blocked nếu contract/legal conformance chưa đạt |
| ADR-010 / Design lead | React/TypeScript/Vite + shadcn/tokens + TanStack Table/Virtual/Query, RHF/Zod; Next.js cho public. Giữ baseline, không AG Grid trả phí mặc định | Pin supported patch/license khi scaffold; targets UX ở EXPERIENCE, wireframe §7. UI primitive không tự chứng minh a11y; đổi grid qua ADR, không fork UI cho mỗi company |
| ADR-011 / Tech/security | Typed registry + version/effective scope, CAS publish, approval bound checksum, deny-wins/guardrail; role/user chỉ đổi UX, không đổi policy tài chính | Không eval SQL/JS. Revoke/publish invalidation từ S1; rollback tạo revision mới, authorization luôn hiện hành |
| ADR-012 / Web/security | Public projection opt-in, host/locale/tenant cache key, authenticated preview; private React/BFF `no-store`; public marketing/docs S2, tenant storefront theo tier E | Không auto-publish master/private data, không hứa SEO ranking. Unpublish purge nội dung/metadata/cache/sitemap; test X-09/10 |
| ADR-013 / Architect | Modular monolith, vertical slices, một ErpDbContext/UoW và shared ACID trong cell; UUIDv7 sinh ở app; API decimal strings, Problem Details, source/version idempotency | Không generic repository/service locator giấu policy; không PG18-only SQL. Query/index/lock contracts viết trước code; module separation bằng contracts/analyzers |
| ADR-014 / Architect/security | **Federated group** khi tập đoàn có residency khác vùng: tenant riêng mỗi residency, explicit sharing contract và package hợp nhất; ICO cross-tenant qua saga/reconcile, không join unrestricted | S1 chỉ cùng home cell/tenant. E/T mới hiện thực federation, kiểm ownership/consent/data minimization; không active-active ledger. Đổi placement phải fence/move theo architecture |
| ADR-015 / Security | Policy service **nội bộ .NET** với permission registry + scoped grants + contextual predicates/SoD; không đưa OPA/Cedar/OpenFGA vào S1. Interface cho phép thay engine bằng ADR nếu số đo/quan hệ quyền yêu cầu | Risk là policy implementation sai; deny-by-default, grant-time + transaction-time, SQL projection cùng policy, property/deny tests ở verification. Revoke nhạy cảm kiểm nguồn hiện tại, không stale allow |
| ADR-016 / Identity | **Keycloak tự vận hành tại VN, một realm dùng chung cho cohort/cell**, tenant membership/business rights ở ERP; không một realm mỗi 10.000 tenant. OIDC BFF, MFA cho admin/finance, 2 instance trở lên khi production | IdP có PostgreSQL riêng, HA/backup/upgrade/residency trong DR. Tenant IdP federation khi entitlement cho phép; kiểm issuer/audience/subject, không tin tenant claim tự gửi. IdP outage không mở auth bypass |

## 3. Schema, vận hành và ngân sách đã chọn

- `journal` header không partition ở baseline, key `(tenant_id, company_id, journal_id)`; unique `(tenant_id, company_id, journal_id, posting_date, ledger_id)`. `journal_line` partition theo tháng, PK gồm `(tenant_id, company_id, posting_date, journal_id, line_no)`; composite FK gồm đúng tenant/company/journal/date/ledger tới header. Append/seal khóa parent theo BLUEPRINT §4. Query lines lấy posting_date từ header để pruning. Không giả UUID tự là cross-tenant FK guard.
- `posting_source_registry` bảo vệ source/version/ledger/posting-purpose uniqueness xuyên partition; cùng logical source event không nhân journal khi đổi key/client. `numbering_counter` cho số nội bộ/legal local-owned; HĐĐT provider-owned theo Q18. Outbox PK có created_at/event_id; consumer inbox dedup theo consumer/tenant/event_id; permanent financial business uniqueness không phụ thuộc inbox TTL. Entity cần global business uniqueness phải có registry riêng, không nới UNIQUE vì partition.
- Npgsql target SQL compatibility PG17, production PG18; migration SQL được kiểm trên matrix PG17/18 ở verification. PgBouncer transaction mode, tenant context transaction-local; autocommit app query bị chặn. Index theo scope/access path; partition tương lai tạo trước, không tự DROP khi chưa đủ retention/hold/event-recovery conditions.
- HA: 3 PostgreSQL instances/failure domains trong vùng chính, commit phải được ít nhất một synchronous standby xác nhận; không còn sync replica thì dừng nhận durable financial commit, không hạ sync để giữ availability giả. Quorum/fencing do operator/topology được kiểm chứng; DR khác vùng async, mục tiêu RPO ≤5 phút/RTO ≤60 phút. Object/KMS/IdP/config/routing state cùng runbook.
- Backup: WAL liên tục, base backup hằng ngày, PITR 35 ngày; bản tháng 13 tháng, bản năm và chứng từ/audit tài chính tối thiểu 10 năm hoặc lâu hơn theo legal hold/pack. Đây là retention kỹ thuật bảo thủ được chọn, không tuyên bố mọi dữ liệu đều có cùng nghĩa vụ pháp lý. PII tạm/telemetry giữ tối thiểu cần thiết (log kỹ thuật 30 ngày, trace 7 ngày mặc định, không payload PII/secret); source tài chính không xóa theo lịch telemetry.
- Topology S1 ước tính để dựng IaC: API 3×4 vCPU/8 GiB, worker 2×4 vCPU/8 GiB; PG 3×8 vCPU/32 GiB, mỗi data volume khởi đầu 500 GB có autoscale/alert; DR standby cùng loại; Keycloak 2 instance, IdP DB riêng. Đây là **input sizing cần benchmark**, không là cấu hình đã chứng minh SLO. Non-prod tách network/keys/synthetic data.
- Chọn trần **lập kế hoạch cloud** S1/S2 200 triệu VND/tháng, M 600 triệu, E 1,5 tỷ, T 4 tỷ; không gồm nhân sự và phí theo giao dịch đối tác. Không phải báo giá/funding được cấp hoặc quyền mua. S1 phân bổ tham khảo: compute 70, DB/storage 40, backup/DR 40, security/observability 20, non-prod 30 triệu. Nếu báo giá/benchmark vượt trần: lập cost/architecture amendment, không tắt durability/security hoặc âm thầm hạ target.
- Mọi version deployment image/package dùng digest/lock ở WP-00, chọn supported/security-patched trong major đã duyệt; update không đổi API public/semantics nếu chưa ADR. Không bịa số patch từ `latest`.

## 4. Q1..Q18 — policy kế toán được chọn để thiết kế

Các lựa chọn là policy đề xuất được agent chốt theo ủy quyền, **chưa là ý kiến chuyên gia pháp lý**. Account role/synthetic fixture có thể dùng cho code; chỉ kích hoạt statutory binding sau kiểm nguồn/hiệu lực. Chi tiết mapping và fixtures ở [ERP-COUNTRY-PACK-VN](ERP-COUNTRY-PACK-VN.md).

| ID | Quyết định mặc định |
|---|---|
| Q1 | TT99 cho pilot trade; TT133 và TT58 là profile độc lập vẫn thuộc FIN-17 S1. Chọn regime theo legal applicability/fiscal year; không tự đổi khi đã có posted data; migration regime từ năm mới có reconciliation |
| Q2 | Bình quân di động cho hàng thường; FIFO cho nhóm được cấu hình, đích danh khi tracking yêu cầu. Engine vẫn hỗ trợ đủ các phương pháp INV-06; đổi phương pháp từ kỳ mới, không trộn book. Negative stock mặc định cấm |
| Q3 | AR/AP settlement dùng carrying-rate lineage; bank ngoại tệ dùng carrying weighted average; rate giao dịch thực tế và closing buy-assets/sell-liabilities của ngân hàng giao dịch được snapshot theo policy. Chọn Vietcombank làm nguồn mẫu cấu hình, không auto-fetch/suy tỷ giá hay dùng rate ngày nay sửa lịch sử. Đánh giá lại không tự đảo đầu kỳ sau; legal pack xác nhận rule VN |
| Q4 | Mặc định phương án A: FX revaluation qua 413 rồi kết chuyển ròng 515/635. Phương án B chỉ khi profile/regime đã duyệt cho phép |
| Q5 | CK trên dòng/HĐ ghi net; CK thương mại sau kỳ ghi sales-reduction role (TT99 dự kiến 521, TT133 dự kiến 511). Sai giá/HĐ là delta theo original revenue role, không mặc định mọi giảm đều là CKTM; promotion phải có loại nghiệp vụ explicit |
| Q6 | GRNI role riêng, template TT99/133 dự kiến chi tiết 331; nhận tạm và AP invoice phân loại riêng, đối soát 331 = AP đã HĐ + GRNI, không nhập GRNI lần hai vào AP invoice |
| Q7 | In-transit là stock location/state trong cùng company; GL chỉ khi account/financial dimension đổi. Không dùng 151 mặc định cho chuyển kho nội bộ |
| Q8 | Rounding có role `rounding_gain/loss`, template TT99/133 dự kiến 711/811 (khác realized FX 515/635); delta phải có provenance từ rounding. Giới hạn mặc định min(100 minor units, ceil(số thành phần làm tròn/2) minor units); vượt → fail/review, không plug tùy ý |
| Q9 | **GL opening import đầy đủ đúng một lần; subledger/stock/asset opening không sinh GL lần nữa**, chỉ liên kết/reconcile tới opening batch. Không dùng OB-CLR mặc định. Chặn mở nghiệp vụ nếu count/tiền/quantity/control totals chưa khớp |
| Q10 | S1 có provision FIN-21; workflow write-off AR-07 vẫn M, không nâng tier hoặc xây chức năng riêng ở S1. Bút toán tay được kiểm soát không thay workflow ngoài scope |
| Q11 | CAS-11 S1 accrual lãi theo hợp đồng; capitalization tự động không thuộc S1. Nếu nghiệp vụ đủ điều kiện vốn hóa, dùng FIN-03 được duyệt theo pack; không tự expense sai chỉ vì automation chưa có |
| Q12 | Mọi lỗi ảnh hưởng năm đã khóa đều bắt review (ngưỡng tự xử lý = 0); không auto-post vào 4211, không auto-reopen. Phân loại materiality/tax/restatement có policy/chuyên môn và evidence; adjustment qua kỳ mở hoặc controlled reopen |
| Q13 | Chi nhánh cùng legal entity chuyển theo cost, không ghi internal revenue mặc định; books riêng dùng due-to/from và loại trừ khi tổng hợp |
| Q14 | CoA template theo account role/regime/version; company tự mở chi tiết hợp lệ. Currency/bank/warehouse/party là typed dimensions, không hardcode một số TK con thay mọi dimension |
| Q15 | FCT/import dùng tax-kind dimensions; template FCT VAT payable tách role, CIT payable dự kiến 3338 theo mapping được duyệt. Net/gross gross-up là rule versioned; VAT/chi phí không tự coi được khấu trừ/được trừ nếu chưa đủ evidence |
| Q16 | Trade nhận doanh thu khi đã chuyển quyền kiểm soát và đủ điều kiện recognition; không buộc trùng ngày provider phát hành HĐ. Unbilled receivable/revenue role riêng có cutoff/tie-out; prepayment không tự là revenue |
| Q17 | Thuế/BH đọc bảng effective version được xác minh; các số trong research cũ không tự thành production default. Golden tests dùng synthetic policy có nhãn; statutory pack thiếu binding/approval/effectivity → fail-closed, không âm thầm áp tỷ lệ 0 hoặc giá trị đoán |
| Q18 | VNPT adapter mặc định **provider sở hữu legal invoice number/series**, ERP sở hữu internal request/reference và dedup; chỉ lưu số pháp lý khi có kết quả authoritative. Không tạo hai counter cạnh tranh. Unknown → tra cứu/reconcile, không cấp lại/gửi request mới; đổi provider giữ lịch sử và series/ownership effective version |

## 5. D1..D13 — quyền, ngưỡng và người vận hành

| ID | Quyết định `design_selected` |
|---|---|
| D1 | N0 = 0: tự duyệt mặc định tắt cho mọi chứng từ tài chính; không dùng SME ít người để nới CC. Có thể đổi ngưỡng qua CFG-07 theo guardrail, hai người duyệt |
| D2 | Approval xét trị tuyệt đối gross gồm thuế/phí, chuẩn hóa về VND theo approval-rate snapshot: N1 = 50 triệu, N2 = 500 triệu. ≤N1: KTT; >N1 và ≤N2: KTT → GD; >N2: KTT → GD → approver cấp 3 độc lập được chỉ định. Không có người đủ quyền thì pending; maker/poster không tự trở thành approver. Tái duyệt nếu amount/beneficiary/scope/version đổi |
| D3 | Reopen cần GD/chủ được ủy quyền độc lập duyệt + step-up + reason; KTT đề nghị, không tự duyệt đề nghị của mình |
| D4 | ADM không mặc định xem finance/payroll/bank sensitive, không post/pay; grant tường minh theo permission matrix |
| D5 | Tách payment release và bank reconcile/adjustment; chủ doanh nghiệp chỉ đối soát nếu là actor độc lập thực sự, không override CC bằng checkbox |
| D6 | Policy service .NET nội bộ theo ADR-015; cùng policy ở query/command/job/export, kiểm SoD lúc grant và transaction |
| D7 | PII/bank/payroll masked mặc định; view/export sensitive là grant riêng + step-up/audit. Không dùng general report/export để unmask |
| D8 | Support access mặc định ≤1 giờ, ticket/reason, tenant consent theo policy, dual approval cho dữ liệu nhạy cảm; không full PII/secret mặc định. Secret reveal đặc biệt ≤15 phút, audit và least privilege |
| D9 | Role platform tách: PlatformOperator (infra), PlatformApprover (duyệt thay đổi/restore), SecurityReviewer (policy/evidence), ContentEditor và ContentPublisher độc lập; WorkerIdentity scoped theo job. Không role nào tự đọc ledger tenant; data access qua time-bound support contract |
| D10 | Delegation mặc định 7 ngày, tối đa 30; scope/amount không vượt grant gốc, revoke có hiệu lực hiện hành; lưu actor + delegator, vẫn kiểm SoD |
| D11 | UXD không tạo key riêng cho quyền dữ liệu; dùng action/field/scope nguồn, personalization chỉ own UX |
| D12 | Statutory signer là identity có affiliation/ủy quyền/chứng thư được xác minh của company; không cấp quyền ký thật cho agent hoặc seed GD giả. Fixture dùng signer synthetic; production binding kiểm trước phát hành |
| D13 | S2 import BH/lương: company, EmployeeExternalRef, kỳ, dates, salary basis/contribution components, amounts/currency, policy revision, source batch/hash/approvals. Payroll engine không là dependency S2; nguồn employee/claim duyệt độc lập, không dùng UserId làm người nhận lương |

Role fixture tối thiểu: NVB/NVM/TK (tác nghiệp), KTTH/KTCN (chuẩn bị/post đúng quyền), KTT (review/approve), TQ (release), GD/ApproverL3 (duyệt cao), ADM, KIT; actor dùng identity khác nhau ở bước CC. Mỗi role map key/scope cụ thể từ permission matrix; không wildcard hoặc tự tạo quyền ngoài matrix. Owner phê duyệt thực tế được provision theo runbook khi có tổ chức vận hành, không giả lập chữ ký bằng tên role.

## 6. OQ-01..11 — đầu vào đã chọn

| ID | Kết luận thiết kế và evidence còn phải thu |
|---|---|
| OQ-01 | 1 triệu registered accounts, 1 tỷ business rows toàn nền tảng; concurrent/peak đúng REQUIREMENTS §4, chi tiết target từng release trong workload manifest; không 1 triệu concurrent |
| OQ-02 | S1 trade/distribution VN; ba fixture tenants ở §1, đề xuất 3–5 doanh nghiệp pilot sau gate. Chưa tuyển/chứng minh pilot thật không là lý do bắt người dùng định nghĩa lại luồng chuẩn |
| OQ-03 | VN đầu tiên, VND/calendar-year mặc định; foreign functional currency/regime selection vẫn support đúng ID. IFRS/consolidation/multi-country theo tier E/T |
| OQ-04 | SaaS FPT HN + DR HCM, mọi data classes kể cả IdP/telemetry/backups nằm vùng VN được phép; geo labels là logic, không bịa mã region API vendor |
| OQ-05 | Giữ build/.NET và shared architecture; không mở lại Java/SQL Server/Angular. Budget §3 là planning cap, không khoản chi được phê duyệt |
| OQ-06 | Retention §3, growth T baseline 300.000 journal/ngày ×6 lines cùng table distribution VERIFICATION; tenant hot 15%, hot data 20% baseline. Đo bytes/index/WAL/growth ở verification, không suy từ row count ra disk cố định |
| OQ-07 | S/M availability 99,9%, E/T 99,95%; HA RPO0/RTO5m, region DR RPO5m/RTO60m; planned maintenance nhật chủ nhật 00:00–02:00 Asia/Ho_Chi_Minh, vẫn công bố tác động availability thực và chỉ thao tác khi được phép |
| OQ-08 | Không share cross-tenant mặc định; federation ADR-014 có sharing contract/minimal package, takeover/offboard cần identity/ownership proof và audit |
| OQ-09 | E: primary local ledger + adjustment ledger IFRS, functional/presentation rates theo account policy, effective ownership và approved consolidation packages; framework thuật toán hiện có, legal/accounting conformance vẫn phải kiểm |
| OQ-10 | Provider/adapter theo ADR-009; bank file S1, API M. Credentials/cert/provider contract là external evidence, không placeholder token hoặc mock-only thay adapter hoàn chỉnh |
| OQ-11 | Ba regime profile vẫn giữ S1, mặc định TT99. TT58 design và fixtures đã có, numeric accounts/mẫu pháp lý còn `legal_binding_pending` do chưa lấy được nguồn gốc; không bỏ scope hoặc gọi placeholder là statutory conformance |

## 7. Route/wireframe và tiêu chí nghiệm thu đã chọn

Các đường dưới là **API/UI target**, không phải endpoint đã tồn tại của VErp/vendor. App shell luôn company selector + breadcrumb + state + scoped navigation; document header/lines/totals/history và loading/empty/error/conflict/pending theo EXPERIENCE. Desktop 1440/1024, mobile 390; list 50/max100 rows, server filters/sort/cursor; document baseline100 lines, keyboard/IME/vi-VN. Task fixture cùng company/currency/period, không cần dữ liệu production.

| Task / route mục tiêu | Wireframe và actor/action/error | Expected result / test |
|---|---|---|
| UX-01 `/sales/orders/new` | Header company/customer/date/currency; lines item/UOM/qty/price/tax/dimensions; totals; Save/Submit; actor NVB. Credit/stock/price warnings không hidden success | SO versioned, 100 ordered/40 shipped → remaining60; thiếu scope/đổi company giữ draft an toàn; UAT-01/X-02/05/15 |
| UX-02 `/purchasing/receipts/new` | Chọn PO → dòng còn nhận → actual quantity/UOM/warehouse; partial/tolerance preview; TK tạo, approver duyệt. Không nhận quá tolerance hoặc nhầm warehouse | Receipt/stock/GRNI trace đúng một lần, AP chưa tự phát sinh invoice; UAT-02a/05 |
| UX-03 `/payables/invoices/{id}/matching` | Ba cột PO/receipt/invoice; variance/hold/reason/evidence; KTCN chuẩn bị, KTT review. Mọi lệch có state, không nút “bỏ kiểm tra luật” | Hold chặn payment, sửa draft invalidates approval; post bằng AP-01 sau điều kiện hợp lệ; UAT-02a/04 |
| UX-04 `/approvals/inbox` | List theo quyền/scope/deadline; detail hiển thị snapshot/version/beneficiary/impact; Approve/Reject/Reason, step-up khi yêu cầu | Actor ≠ maker/delegate conflict; version thay →412/409 và cần duyệt lại; WFL/IAM deny cases/X-05 |
| UX-05 `/finance/trial-balance` | Company/ledger/period/as-of filter, totals Dr/Cr; account → journal → source/attachments theo ACL; export scoped async | TB cân, opening+movement=closing; drill-down đúng cutoff, restricted company/field không lọt; UAT-08/17/18 |

Usability formative/prototype G0 và summative release theo EXPERIENCE/VERIFICATION; chưa có người tham gia hoặc số đo thì ghi `not_run`, không coi wireframe này là usability pass. Profile đo: desktop 4-core/8 GiB, Chrome/Edge supported, 20 Mbps/RTT50 ms; mobile midrange 4G 10 Mbps/RTT100 ms, cold/warm riêng. Các browser/a11y targets khác vẫn theo X-03, không bị thu nhỏ.

## 8. Handoff và completion của plan

Agent tiếp theo lấy manifest S1, đọc contracts/ADR liên quan và hoàn tất P0 evidence còn bắt buộc trước WP-00; sau đó làm WP-00..09 toàn scope S1, chỉ WP-10 mới chạy runtime tests. Không cần hỏi lại các lựa chọn đã chốt ở đây. Nếu thực tế bác bỏ phương án, ghi evidence + ADR amendment và tiếp tục phần độc lập; không hạ invariant/test gate để bảo vệ quyết định cũ.

**Plan/design completion**: quyết định, scope, workload, UX task, mapping/fixture contract và công việc external đã được mô tả. **Release acceptance**: vẫn pending cho tới implementation và verification thật. Legal binding/signature, vendor credentials/contract, spike outcomes, pilot/UAT và benchmark là evidence cần thu ở bước đã chỉ định, không phải dữ liệu agent được quyền bịa ra để đánh dấu xong.

## 9. Review readiness trước code — 07/12/2026

Đây là review tĩnh do agent thực hiện theo ủy quyền; không phải pentest, usability run hoặc bằng chứng app đã chạy. Scope giữ 378 ID/tier, S1 112 full + 11 slice; catalog rule/acceptance trong manifest khớp catalog, scope digest trong release state hợp lệ. Schema/API/event design chi tiết tiếp tục được lập theo Definition of Ready từng ID, không suy manifest generic là spec endpoint đã hoàn tất.

Task traceability: REQ-BIZ-01/04/11, IAM-03/05, FIN-03/04, INT-04/OPS-05; tenant/company/field scope và permission matrix giữ nguyên, không cấp grant mới. Tác động kế toán: bảo vệ replay/event side effect khỏi leak/duplicate/mất event; không thay account mapping, policy ghi nhận hoặc dữ liệu đã posted. Evidence hiện tại là review/kiểm tài liệu và inventory môi trường; V-SEC/V-EVT/runtime checks chưa chạy.

**Hai sửa đổi trước implementation.** ARCH-TXN-06 và BLUEPRINT §5 đã chặn replay cached PII khi quyền field/scope bị thu hồi. ADR-006 được bổ sung contract ordered stream tại ARCH §5.1: producer stream sequence, lease theo stream, late-commit discovery và consumer inbox/checkpoint; không skip từng message rồi coi là đã khóa aggregate. Các lựa chọn .NET/PostgreSQL/outbox worker, tier và release không đổi; chưa có code/database/API triển khai nên chưa có migration runtime. Những failure modes này được đưa vào V-SEC-01/V-EVT-01, chạy đúng verification release; spike P0 bỏ đi chỉ chứng minh pattern thu nhỏ.

### 9.1 Threat model thiết kế đã review

Assets: ledger/stock/source snapshots, tenant/company membership, PII, secrets/signing keys, config/policy revisions và recovery state. Trust boundaries: browser/partner → BFF/API → authorization → runtime DB role; worker → provider/broker; public content projection/CDN; platform operator → backup/KMS/DR. Không coi internal request, job payload, event hoặc source ERP cũ là input đã có thẩm quyền.

| Boundary/asset | Threat/failure mode | Control thiết kế / acceptance ở verification |
|---|---|---|
| Browser/session/BFF | CSRF, token theft, giả tenant/company context | HttpOnly/Secure cookie, anti-CSRF/CSP, issuer/audience/session validation; membership/ownership server-side, V-SEC-01/02 |
| API/query/export/cache | IDOR/cross-company/field leak, replay result cũ sau revoke | Scoped grants + RLS + field projection, deny-by-default; replay reauthorize/reproject, không trả PII snapshot cũ; UAT-17/V-SEC-01 |
| Posting/DB/app role | Journal lệch, sửa/thêm line posted, duplicate source, race khóa kỳ | Deferred seal check, parent locks, immutability guard/function, source registry, fixed lock order và idempotency fencing; V-ACC/V-ARC-01 |
| Worker/outbox/provider | Commit muộn bị bỏ, hai relay cùng stream, stale lease, reorder/gap/double send | Query mọi pending partition, producer sequence + key lease/token, inbox/checkpoint, business/provider dedup và unknown reconciliation; V-EVT-01/UAT-10/11 |
| Config/grant/delegation | Tự cấp quyền, sửa payload sau duyệt, delayed revoke | Approval bound checksum/scope/effectivity, CC SoD, invalidate quyền hiện tại, delegate không mở rộng grant; X-06/IAM deny cases |
| Public web/files | Cache private bytes, unpublish còn metadata, upload/URL/SSRF | Opt-in projection, auth/cache boundary, safe upload/quarantine, scoped download/outbound allowlist; X-09/10 và file/webhook security cases |
| Platform/HA/backup/KMS | Split-brain, mất acknowledged commit/keys, backup không restore được | Sync durability/fencing, least privilege/two-person changes, PITR + key recovery + DR; V-DR-01/02/L8, không suy từ Docker local ra multi-AZ thật |
| Country pack/report/signing | Dùng rule/form chưa xác minh, auto-fallback pack, ký thay pháp nhân | Effective approved binding, fail-closed, synthetic tách production, verified signer identity; VN-F06 và positive statutory conformance trước release |

Residual risks vẫn cần code/runtime verification, chuyên môn statutory và vendor evidence theo gate; bảng này không tự đánh dấu G0 hoặc các control là passed. Independent pentest trước pilot theo VERIFICATION vẫn bắt buộc.

### 9.2 Điểm vào P0 và môi trường

Đã kiểm tra máy bằng lệnh inventory: .NET SDK10 có sẵn (10.0.301 và 10.0.401), Node v24.15.0; Docker Desktop đã cài. Lúc đầu Docker Linux Engine không chạy; agent đã khởi động ứng dụng hiện có, `docker info` sau đó trả Linux Engine29.9.3, 12 CPU và khoảng15,5 GiB RAM. Đây là kiểm tra môi trường, **không phải test ERP/benchmark**; chưa pull image hay chạy container. WP-00 vẫn pin supported SDK/package/image digest sau kiểm support/security, không mặc định “đã cài” = “đã SCA pass”.

Trình tự trước WP-00: (1) dùng threat model/review thiết kế ở trên, (2) chạy spike bỏ đi trong `spikes/` để kiểm RLS/pooling, journal/money/lock/idempotency, outbox late-commit/lease/order, local backup/restore và OIDC context theo ADR được phép, (3) formative trên prototype/wireframe 5 task ở §7 và ghi kết quả thật. Chạy PG17/18 tuần tự, dataset thu nhỏ ≤100.000 rows, budget local ≤6 GiB cho mỗi đợt; scale spike không thay target release. Không gọi một máy Docker là provider multi-AZ/DR production đã đạt. Topology/failure domains/SLA/contract/cert/sandbox thật kiểm ở gate tương ứng trước sử dụng production; không cần mua dịch vụ để bắt đầu spike local.

Technical review/threat model có record; architecture spikes và formative vẫn `not_run`, vì vậy G0 vẫn `evidence_pending`. Có thể bắt đầu công việc P0 được phép; **chưa được chuyển WP-00/product implementation trước exit criteria G0**. Không tắt gate hoặc coi việc người dùng giao tự quyết là đã chạy evidence. Không còn câu hỏi lựa chọn thiết kế phải gửi lại người dùng; còn công việc thực thi/kiểm chứng đã nêu.

### 9.3 Amendment G0 tách hai phần — quyết định người dùng 07/12/2026

Người dùng chốt (phiên 07/12/2026, trả lời "ok" cho phương án tách G0): **G0-tech** (technical design/threat model §9.1 + reduced spikes DB/identity có evidence tại `spikes/p0-review/evidence.json`) được coi là đủ để **mở WP-00 và các WP backend/nền** (WP-00..03 phần không phải màn hình UX-01..05). **G0-ux** (formative 5 task với người tham gia thật, §7) vẫn `not_run`; **màn hình/route UX-01..05** (`/sales/orders/new`, `/purchasing/receipts/new`, `/payables/invoices/{id}/matching`, `/approvals/inbox`, `/finance/trial-balance`) chỉ code sau khi có evidence formative người thật và xử lý finding blocking; backend/API của các capability đó code được. Walkthrough agent (`spikes/p0-formative/evidence/results.json`) chỉ là bổ sung, không phải human metric. Amendment này không đổi SEQ-01 (runtime test chỉ ở WP-10), scope S1/S2, invariant tenant/kế toán hay gate sau; không cấp quyền production.

### 9.4 Amendment G0-ux2 — mở khóa triển khai 5 màn hình UX-01..05 để hoàn tất code S1 và mở WP-10 (08/12/2026)

Theo chỉ thị trực tiếp của người dùng trong phiên ngày 08/12/2026 ("còn phần nào thì làm nốt" sau khi đã chốt rõ điểm chặn G0-ux): cho phép **triển khai 5 màn hình `UX-01..05`** (`/sales/orders/new`, `/purchasing/receipts/new`, `/payables/invoices/:invoiceId/matching`, `/approvals/inbox`, `/finance/trial-balance`) bám đúng wireframe §7 và các sửa lỗi static review tại `spikes/p0-experience/STATIC-REVIEW.md`, để hoàn tất `code_complete=true` cho **Release S1** và thực thi kiểm chứng tập trung **WP-10** theo `SEQ-01`. **Không thay đổi bất biến kiểm chứng**: bằng chứng human formative/summative usability vẫn ghi `not_run` / `pending_before_production` (không giả lập dữ liệu người thật), đối chiếu pháp lý TT58, sandbox/chứng thư nhà cung cấp và multi-AZ/DR production vẫn bắt buộc trước phát hành.

### 9.5 Tiếp tục toàn roadmap và data mẫu — chỉ thị 09/12/2026

Người dùng yêu cầu "Check hiện tại và tiếp tục làm theo plan", "Và các bảng bổ sung sẵn đa dạng data", rồi xác nhận "Đến 100% plan". Phạm vi triển khai tiếp tục tuần tự **S1 → S2 → M → E → T**, không bỏ phase/gate hoặc tự mở production. Mỗi release vẫn phải đủ implementation theo SEQ-03 rồi mới chạy test tập trung theo SEQ-01.

Rà soát hiện tại phát hiện audit route/stub đã được dùng quá mức để khai báo S1 code complete: 120 route nối được không chứng minh đủ luồng nhiều dòng/UOM/delivery, source drill-down hay stock/GRNI posting. Đã rút khai báo trong `release-state.json`, trả S1 về coding/remediation và khóa runtime test. §9.4 tiếp tục cho phép code UX; human usability vẫn pending trước production, không phải điểm chặn coding được khôi phục.

Data mẫu dùng fixture synthetic riêng trong `tests/fixtures/`, nhiều tenant/company và trạng thái hợp lệ; không lấy PII/credentials hoặc database doanh nghiệp làm seed. Chuẩn bị và kiểm tra tĩnh ngay trong coding; chỉ nạp/chạy kiểm chứng trên database local tách biệt khi toàn release đủ điều kiện verification. Không điền legal approval, provider result hoặc posted projections giả để lấp đầy bảng. Coverage phải nêu bảng có data và bảng còn trống bằng kết quả thực, không suy 53 INSERT/route count thành nghiệm thu.

### 9.6 Đa ngôn ngữ bắt buộc — chỉ thị 15/12/2026

Người dùng yêu cầu bổ sung vào plan đủ **Tiếng Việt, tiếng Nhật, tiếng Trung phồn thể Đài Loan, tiếng Hàn, tiếng Anh**. Chốt mã resource/config `vi`, `ja`, `zh-TW`, `ko`, `en`; mặc định `vi`. Contract chi tiết tại [EXPERIENCE §6.2](ERP-EXPERIENCE.md), yêu cầu REQ-BIZ-09 và acceptance X-06/X-15. Áp dụng UI private từ S1, kế thừa chức năng mới theo S2 → M → E → T; giữ 378 capability, membership manifest và SEQ. Dùng stack i18next/react-i18next hiện có.

Phạm vi tenant/company và quyền: `ui.locale` giữ inheritance/scope tenant/company cùng quyền CFG hiện có (`cfg.value.edit`, `cfg.change.*`); dữ liệu/context/cache không trộn giữa company. Tác động kế toán: không sinh posting, không đổi currency/timezone/country pack/thuế hoặc hồi tố chứng từ; các pack VN TT99/TT133/TT58 và legal gates giữ nguyên. Ngôn ngữ Đài Loan dùng `zh-TW` riêng, không thay bằng bản giản thể; public multilingual URLs vẫn theo WEB-07.

Trạng thái và bằng chứng: mới bổ sung kế hoạch; kiểm tra code tĩnh thấy chỉ có resource vi/en và allowlist vi/en. Chưa implement/verify ja/zh-TW/ko; không có xác nhận chất lượng bản dịch hoặc runtime/browser/IME evidence. WP-09 phải tính yêu cầu này trước code complete; static key/placeholder/allowlist checks trong coding, X-06/X-15 chạy tại WP-10 sau code complete toàn release. Không mở gate hoặc cấp quyền production qua amendment này.

