# Required implementation blueprint — code, database và thứ tự thực hiện

Phiên bản 1.4.1 — 07/12/2026. Đọc trước implementation cùng [requirements](ERP-REQUIREMENTS.md), [architecture](ERP-ARCHITECTURE.md), [experience](ERP-EXPERIENCE.md), [algorithms](ERP-ALGORITHMS.md), [catalog](ERP-FUNCTION-CATALOG.md) và [verification](ERP-VERIFICATION.md).

Tài liệu chốt baseline kỹ thuật để agent không tự đổi style/architecture mỗi module. Đây chưa là schema/code đã chạy. Những policy thuế/kế toán, country pack, cloud/region và capacity phụ thuộc dữ liệu thực vẫn phải được owner xác nhận; không thể bảo đảm không có thay đổi chỉ bằng tài liệu.

## 1. Quy trình bắt buộc do người dùng yêu cầu

**SEQ-01. MUST code xong toàn bộ phạm vi được giao rồi mới chạy test tập trung.** “Phạm vi được giao” là một **release theo tier**: Release S1 = P1 + phần lõi P2 (mọi ID tier S trừ CRM, WEB, BIA và PAY-09) + lát S1 ghi trong catalog của OPS-06, IAM-04/05/06, WFL-02/04, INT-04, OPS-05, CAS-06, MDM-08, GRC-02 (định nghĩa ở REQUIREMENTS §7; manifest S1 và H1-08 MUST gồm lát S1); Release S2 = phần tier S còn lại (CRM, WEB, BIA tier S, PAY-09); Release M = P3; Release E = P4+P5; Release T = P6+P7. Trình tự mỗi release: code xong toàn bộ release → test tập trung → gate của release → pilot. Không chia nhỏ hơn release để chạy test sớm. Trong coding được đọc tài liệu, chuẩn bị test/fixtures/scripts, review code, formatter/linter/type-check/build cần thiết; không chạy unit/integration/E2E/visual/a11y/load/chaos/solver evaluation/benchmark trên code sản phẩm trước mốc code complete của release. Ngoại lệ được phép trước code complete:
- (i) **Spike/POC kiến trúc** ở P0/đầu P1: code thử bỏ đi trong thư mục `spikes/`, không merge vào sản phẩm, quy mô thu nhỏ, chỉ làm evidence chọn ADR-002/003/004/005/007/016; không thay benchmark/gate.
- (ii) Usability test trên wireframe/prototype.
- (iii) Static checks trong CI: build/format/lint/type-check, SAST/SCA/secret scan/SBOM/license (không chạy code sản phẩm).
- (iv) Nâng cấp runtime/bản vá bảo mật trên release đã phát hành, có verification riêng theo §10.

Contract tests chạy trong verification của release; trước merge tích hợp chỉ cần compatibility evidence (version/docs của contract).

**SEQ-02.** G0/design review/contract review và kiểm tra compile không phải bằng chứng test pass. Các G1–G6 là tiêu chí nghiệm thu tích lũy; đánh dấu pending trong coding, thực thi và đánh giá ở verification của release tương ứng sau code complete release đó (Release T đánh giá cùng G7 tại P7), theo dependency của checks. Không mở pilot production, thanh toán thật, xuất hóa đơn thật hoặc cutover trước khi các gate liên quan đạt và có quyền thực hiện.

**SEQ-03.** Code complete nghĩa là mọi ID trong scope có implementation, schema/migration, UI/API/job/permissions/config/audit/integration adapter/runbook cần thiết; không stub/TODO/mock-only thay chức năng thật. Có thể dùng partner sandbox thay production khi production chưa được cấp quyền, nhưng phải ghi rõ gap. Sau verification của release phát hiện lỗi thì sửa và chạy lại checks bị ảnh hưởng; không giấu failure hoặc coi “code xong” là đã hoàn tất sản phẩm.

**SEQ-04.** Trước gọi build/static command, đọc scripts/hooks để tránh chạy test ngầm. Không bật test-watch hoặc gọi workflow test trong coding; chuẩn bị suite và chỉ kích hoạt tại verification của release (trừ static checks CI theo SEQ-01 iii). Không sửa công cụ/hook cấp người dùng để né quy tắc.

**Cập nhật theo ủy quyền 07/12/2026:** lựa chọn thiết kế đã chốt tại [ERP-DECISIONS](ERP-DECISIONS.md), scope/workload trong [release manifest](release-manifest.json) và [workload manifest](workload-manifest.json). Các câu hỏi lựa chọn cũ tham chiếu quyết định này; evidence/legal/vendor/runtime chưa có vẫn pending, không tự pass G0/gate hoặc cấp quyền production. S1 là release bắt đầu; không đổi SEQ hay thu nhỏ scope.

## 2. Kiến trúc code baseline

Chọn **modular monolith + Clean Architecture thực dụng + vertical slices trong Application**. Một core transactional deployment/cell; module boundaries bằng namespaces/contracts và architecture checks. Chỉ tách service khi có ownership/load/release/security boundary đo được, qua ADR. Không mặc định 39 module = 39 microservices hoặc 156 project.

```text
src/
  backend/
    Erp.Api/                    # HTTP endpoints, auth transport, composition root
    Erp.Core/
      Modules/
        Finance/
          Domain/               # Entities, value objects, domain rules
          Application/
            PostJournal/        # Command, handler, validator, result
            GetTrialBalance/    # Query, handler, projection contract
          Contracts/            # Public in-process interfaces + DTO, versioned
        Inventory/              # Cùng pattern; không duplicate framework
        Sales/
        Purchasing/
        .../                    # Theo bounded contexts, không theo mỗi menu
      Processes/                # O2C/P2P orchestration qua module contracts
    Erp.Infrastructure/
      Persistence/              # ErpDbContext (unit-of-work), migrations, transaction scope, tenant-context interceptor
      Modules/                  # EF mappings và repositories cụ thể nếu cần
      Identity/Storage/Outbox/Jobs/Integrations/Configuration/
    Erp.Worker/                 # Background host, không logic domain riêng
    Erp.BuildingBlocks/         # Scope, clock, IDs, errors; nhỏ và ổn định
  web/
    erp/                        # React/Vite, private routes
    public/                     # Next.js website/docs public
    packages/
      design-system/            # Tokens, wrappers, shared components
      api-client/               # Generated từ OpenAPI; không sửa output bằng tay
      configuration-contracts/  # Schema/metadata versioned dùng chung
tests/
  architecture/ unit/ integration/ contracts/ e2e/ visual/ performance/ resilience/
deploy/                         # Containers, IaC, environment templates
docs/adr/                       # ADR có status, owner, consequences
spikes/                         # Spike P0/đầu P1 bỏ đi (SEQ-01 i); src/ không reference, không merge vào sản phẩm
plans/                          # Bộ requirements này
```

Đây là layout mục tiêu khi tạo code; không cần tạo empty project/folder trước scope. Với solution thật đã có, giữ convention và migration path được duyệt thay vì di chuyển hàng loạt để giống tree.

### 2.1 Dependency rules

- `Core → BuildingBlocks`; Core không tham chiếu ASP.NET/EF/provider SDK. Domain không gọi DB/HTTP/queue/config service; nhận policy/value cần thiết qua Application.
- `Infrastructure → Core/BuildingBlocks`; Api/Worker gọi Application và compose Infrastructure. Endpoints chỉ map/authenticate/authorize/validate transport/dispatch, không viết kế toán/SQL tại controller.
- Module chỉ ghi dữ liệu của mình qua handler/domain service. Cross-module đi public Contracts hoặc Processes; không reference entity nội bộ hoặc sửa table module khác trực tiếp.
- Một process cần invariant xuyên Finance/Inventory/Sales MAY dùng shared transaction trong cùng cell: một `ErpDbContext` + transaction tường minh do Application command handler mở là unit-of-work duy nhất. Không chuyển required atomicity sang eventual event vì muốn “đúng microservice”.
- Queries được projection/SQL tối ưu qua read abstraction và policy; không hydrate aggregate khổng lồ để hiển thị list. Query handlers không mutate domain.
- Không bắt buộc MediatR, generic repository hoặc event bus; không thêm wrapper unit-of-work riêng bọc ngoài `ErpDbContext` (DbContext đã là unit-of-work, xem rule trên). Chỉ thêm abstraction khi có boundary cụ thể. Không generic base controller/repository giấu quyền và state machine.
- Domain event nội bộ khác integration event; không publish external trước DB commit. DTO API không trả EF entity hoặc navigation graph trực tiếp.
- Shared kernel chỉ chứa khái niệm ổn định; không thành thư mục `Common` chứa mọi rule. Một module không được tham chiếu mọi module khác bằng service locator.

### 2.2 Coding conventions

Nullable reference types bật; async I/O có cancellation; clock/timezone explicit; domain errors có code ổn định, không nuốt exception. Không block async bằng `.Result`/`.Wait()`. Dependency injection qua constructor; scope/lifetime đúng; không giữ DbContext/scope/user token trong singleton.

Một command xử lý một use case, transaction boundary rõ; validators không tạo side effect. Mapping explicit ở ranh giới cần thiết. Thiết kế idempotency/concurrency trước mutation. Dùng chuẩn logging structured, không interpolate secret/PII; correlation qua HTTP/job/event. N+1/unbounded collections và retry lồng vô hạn là blocker.

Package versions central/pinned, lockfile theo tooling, reproducible build/SBOM. Database schema migration versioned; feature flags có owner/expiry. Business constants là named policy với effective version, không magic number rải code. Code comments giải thích rule/trade-off, không chép lại câu lệnh.

## 3. Database layout và schema conventions

Một PostgreSQL database/cell cho transactional core. Schemas theo ownership, ví dụ `platform`, `identity`, `master`, `sales`, `purchasing`, `inventory`, `finance`, `treasury`, `workflow`, `configuration`, `integration`; schema không là security boundary duy nhất. Một migration stream/cell do Infrastructure quản lý, module configurations nằm theo ownership.

| Quy tắc | Baseline MUST |
|---|---|
| Naming | `snake_case`; tên constraint/index có table/purpose; không reserved/mơ hồ như `data` cho mọi bảng |
| ID | UUIDv7 mặc định (chốt G0, ADR-013) được version driver/runtime hỗ trợ; API opaque string. `document_number` riêng theo legal numbering policy |
| Numbering | Loại chứng từ pháp lý bắt buộc liên tục: KHÔNG dùng PostgreSQL SEQUENCE; bảng `numbering_counter` `(tenant_id, company_id, doc_type, series, period)` khóa dòng `FOR UPDATE`, cấp số local lúc post/reserve_issue trong cùng transaction với pending/outbox; gọi provider sau commit theo ARCH §4.2; retry trả cùng số đã lưu, không tái cấp số kết quả unknown. Loại không bắt buộc liên tục MAY dùng sequence. POS offline (RET-05) cấp block trước theo thiết bị + quy trình hủy số có audit. Counter thuộc state tenant move. Owner số HĐĐT: TAX-12 |
| Scope | Tenant-shared có `tenant_id`; company-scoped có `tenant_id`, `company_id NOT NULL`; classification explicit |
| Foreign keys | Referenced key giữ tenant/company; company phải thuộc tenant. Cross-company reference chỉ ở entity được thiết kế cho intercompany |
| Version | `row_version bigint` hoặc mechanism được ADR chốt; compare-and-swap cho update, trả conflict thay lost update |
| Time | `timestamptz` UTC cho events/audit; `date` riêng cho business/posting; fiscal period/zone/effective dates explicit |
| Money | Baseline storage `numeric(28,8)` cho amounts/unit prices, currency code và currency scale policy riêng; không float. Posted amount có CHECK `amount = round(amount, minor_unit)` (minor_unit theo currency, qua cột scale snapshot hoặc trigger) |
| Quantity/rates | Baseline quantity `numeric(28,8)`, FX `numeric(28,12)`; validate range/overflow; thay precision cần ADR/migration. Tỷ giá lưu kèm quote basis/direction (vd. `1 USD = x VND` vs `1 VND = x USD`) và rate type/date/source |
| Rounding | Mặc định `MidpointRounding.AwayFromZero` (half-up) cho tiền; country pack MAY override qua policy version. Domain rounding policy + delta field; posted amount đúng minor units theo rule. Storage scale không là số decimals hiển thị mọi currency |
| Arithmetic | .NET `decimal` có giới hạn range/scale; từng field và phép tính phải có miền giá trị được ADR-004 duyệt, không suy numeric(28,s) luôn nhân/chia an toàn trong decimal. Chỉ round ở bước policy quy định, không tự cắt scale toán hạng hoặc đổi thứ tự chia làm mất chính xác để tránh overflow. Nếu miền hợp lệ vượt precision trung gian, dùng scaled integer/rational với `System.Numerics.BigInteger` theo ADR, rồi kiểm range và round khi chuyển về storage; overflow/underflow hoặc mất precision ngoài policy → domain error. Golden cases gồm tích lớn, rate rất nhỏ và kết quả sát midpoint |
| Lifecycle | Master deactivate/effective date; posted immutable; soft-delete không áp dụng như phép xóa nghiệp vụ tài chính |
| Extensibility | JSONB chỉ cho bounded metadata/custom fields có schema; core account/amount/status/scope là typed columns |
| Constraints | NOT NULL/CHECK/UNIQUE/FK + posting controls; validation UI không thay DB/service integrity |

Precision là baseline kỹ thuật, không thay policy tài chính. V1.0 từng nêu numeric examples; bảng này thống nhất default cho code mới, owner vẫn phải xác nhận phạm vi tiền/số lượng/rate tại ADR-004. API truyền decimal dưới dạng string, parse bằng decimal-safe path; frontend không dùng JS Number để tính authoritative totals.

### 3.1 Core entities tối thiểu

Các tên field dưới đây là contract thiết kế, không tuyên bố migration đã tồn tại. Mỗi bảng bổ sung scope/version/timestamps phù hợp; audit append-only tách khỏi business fields.

| Entity | Field/key nghiệp vụ tối thiểu |
|---|---|
| tenant / tenant_placement | id, code, name, state, home_region, cell_id, routing_version, plan_id, schema_version |
| group / group_member | group: code, name, reporting_currency, consolidation policy; member: company, ownership %/method, effective_from/to (cross-tenant member chỉ khi ADR-014 cho phép) |
| company / branch / fiscal_period | company: legal_name, tax_registration, country, functional_currency, calendar_id; branch: company, code, tax_registration riêng nếu chi nhánh phụ thuộc (FIN-19), address; period: ledger, dates, state (open/soft_closed/closed theo subledger), closed_by/at |
| ledger / account / dimension | ledger: company, type (primary/secondary/statutory), accounting standard, currency, CoA; account: CoA, code, type, normal side, postable, rounding/FX role, effective; dimension: type, value, required-by-account rule |
| tax_code / exchange_rate | tax_code: country pack, rate, type, account mapping, effective_from/to; exchange_rate: rate_type, from/to currency, quote basis/direction, rate, date, source |
| numbering_counter | tenant, company, doc_type, series/ký hiệu, period, next_number, row_version; block cấp trước cho POS offline và trạng thái hủy số |
| membership / role_assignment | user, tenant, company/action scope, role/policy version, effective/expiry, state |
| party / company_party | party_type, legal_name, registration, contacts; company terms/credit/tax overrides và bank references restricted |
| item / item_company / uom_conversion | SKU/type/base_uom/tracking policy; valuation/account mapping; rational/decimal conversion theo item |
| document_header / document_line | Mỗi bounded context có bảng typed riêng theo cùng pattern; number/state/dates/currency/partner/version; line item/account/UOM/qty/price/tax/dimensions/source |
| journal / journal_line | company/ledger/period/source/type/number/posting_date/policy_version/state; line account/dimensions/debit/credit/currency/functional amounts/rate snapshot; partition theo `posting_date` |
| ledger_balance_delta | account/period/dimension-set/ledger/currency, debit/credit delta, bucket/watermark; gộp định kỳ thành số dư (ARCH-TXN-04) |
| stock_movement / cost_layer | item/site/location/lot/serial/UOM/qty/value/source/status/ownership; layer remaining_qty/value và provenance |
| stock_reservation | order/line/item/location/status/reserved_qty/expiry/row_version; scope và business uniqueness |
| open_item / allocation | invoice/source/currency/original/open amount/due date; payment/note allocation amount/date/reversal link |
| payment_operation | business reference, idempotency reference, beneficiary snapshot, amount/currency, provider ref, state incl. unknown, timestamps |
| approval_instance / approval_step | workflow version/source/scope/state, actor/delegate, decision/reason/at, required quorum |
| config_revision | typed key/scope/schema/revision/value-or-secret-ref/status/base_revision/effectivity/checksum/approvals |
| outbox / inbox / outbox_dispatch_stream | Envelope/source/version/lease/retry/published_at; ordered stream_id/stream_seq, lease token và last-confirmed theo tenant/stream; consumer inbox/checkpoint + local business dedup theo ARCH §5.1. Index tìm được event cũ commit muộn, không dùng sliding lookback làm completeness guard |
| idempotency_record | unique scoped key `(tenant, company, principal/client, operation, key)` không hở do NULL ở tenant-scoped command; request hash/status (`in_progress`/`completed`/`failed`)/`owner_token`/`lease_until`/response/expiry; claim bằng transaction riêng, fencing + row lock theo ARCH-TXN-06; durable business uniqueness riêng |
| document_asset / audit_event | object reference/hash/classification/retention/ACL; actor/action/scope/reason/correlation/tamper evidence |

Thuật ngữ thống nhất là **ledger**; “book” trong tài liệu/code cũ là alias của ledger, trừ “asset book” của AST. `document_header/line` là **pattern**, không chỉ định một universal table chứa tất cả ERP dưới một JSON payload. Sales order, invoice, receipt, payroll, production order… có schema/state riêng. Tham chiếu polymorphic phải có policy/validator cụ thể; FK thực khi có thể, không dùng free-text reference thay quan hệ cần integrity.

### 3.2 Sở hữu dữ liệu theo nhóm module

| Nhóm | Aggregate/data chính | Rule trọng tâm |
|---|---|---|
| FND/IAM | Tenant, group, company, membership, grant | Scope, effectivity, residency, revoke |
| MDM | Party, item, currency/rate, account, UOM | Shared vs company overrides, version/history |
| WFL/DOC | Workflow/rules/instances, files/templates | SoD, signed callbacks, ACL/retention |
| CRM/SAL/AR | Lead/opportunity, quote/order/delivery/invoice/open item | Credit, fulfillment, billable quantities, revenue/tax |
| PUR/AP | Requisition/RFQ/PO/receipt/supplier invoice | Commitments, tolerances, match/hold |
| INV/WMS | Movement/layer/reservation/bin/pick/pack | Quantity/value, owner, lot/serial, locking |
| FIN/CAS/TAX/AST | Ledger/journal/period/numbering, bank/payment, tax facts, asset books | Balanced immutable posting, reconciliation, legal effectivity |
| BUD/CST/EPM | Budget/commitment/cost driver/scenario | Allocation, actual vs plan, version |
| PLN/MFG/QMS/MNT | Demand/BOM/routing/order/inspection/equipment/work order | Planning, traceability, WIP, capacity và safety controls |
| HRM/PAY | Person/employment/time/leave/pay run/payslip | PII/field ACL, statutory policy, maker/checker |
| PRJ/SVC | Project/WBS/resource/cost/contract/ticket/work log | Margin/WIP/billing, SLA, entitlement |
| RET/SCM | Register/shift/sale/tender/shipment/carrier | Offline constraints, reconciliation, ownership |
| ICO/CON/GRC | Paired transaction, ownership/package/elimination, risk/control/evidence | Cross-entity recovery, consolidation/SoD/audit |
| INT/BIA/OPS/EXT | Connector/job/checkpoint/mart/schema/extension | Replay, lineage, quotas, compatibility |
| UXD/CFG/WEB | UI preferences/config registry/publish revision/public projection | Không override authorization; public/private boundary |

## 4. Transaction và posting protocol

Một posting command MUST theo thứ tự:

1. Authenticate, resolve tenant/company, authorization hiện tại, rate/admission và idempotency fingerprint.
2. Claim idempotency bằng **transaction ngắn riêng, commit trước**, theo toàn bộ ARCH-TXN-06: hash kiểm ở mọi trạng thái; token mới mỗi claim/reclaim, terminal response replay, lease + bounded lock wait, reclaim không chiếm row đang khóa. Sau đó begin transaction nghiệp vụ; tenant-context interceptor set transaction-local context.
3. Lock theo nguồn chuẩn ARCH-TXN-05: **idempotency row** (kiểm token/hash/status/lease trước side effect, giữ tới commit) → dòng `fiscal_period` `FOR SHARE` (hoặc advisory lock shared company+period) → source document/journal header (version-check) → stock/balance resources → open items → `numbering_counter` `FOR UPDATE` **cuối cùng**; trong cùng loại theo scoped key tăng dần. Đóng kỳ lấy `FOR UPDATE` trên `fiscal_period` nên không race với posting; command chạm nhiều kỳ phải khóa đủ các kỳ theo thứ tự trước các resource sau.
4. Validate state/approval/open period/master/effectivity/credit/stock và policy snapshot; tính authoritative amounts bằng decimal; cấp số chứng từ từ counter.
5. Tạo journal/lines, stock/cost/open-item changes theo posting matrix; số dư ghi dạng delta `(account, period, dimension-set)` (không update một dòng tổng nóng); DB integrity bảo vệ scope/cân bằng/immutability.
6. Update source state/version; append audit/outbox và chuyển idempotency record sang `completed` kèm response (gồm số chứng từ), có điều kiện token/status, trong cùng transaction nghiệp vụ; commit durable. Sau rollback mới cleanup/ghi `failed` bằng transaction riêng có kiểm token theo ARCH-TXN-06. Commit chưa rõ kết quả → query status, không tự ghi failed hay gửi lại provider.
7. Trả operation/document reference; relay integration sau commit. Timeout sau commit được query status/retry idempotent, trả cùng số chứng từ, không tạo source mới.

DB MUST kiểm tra cân bằng journal theo ledger/company bằng constraint trigger `DEFERRABLE INITIALLY DEFERRED` trên **journal header** khi chuyển sang `posted`, SUM lines một lần cho journal đó; chặn header được INSERT thẳng ở trạng thái posted để né transition. Không dùng row trigger trên mỗi line tính lại SUM (O(n²)), không dùng CHECK từng row thay tổng nhiều rows. Statement-level trigger/transition table MAY tối ưu bước tập hợp journal bị chạm, **không thay kiểm tra cuối transaction**: một journal draft có thể được tạo qua nhiều statement và PostgreSQL không hỗ trợ deferred statement-level constraint trigger.

Mọi INSERT/UPDATE/DELETE line phải khóa parent journal header theo ARCH-TXN-05 và từ chối nếu parent posted; chuyển line sang header khác phải xét cả hai parent. Seal/post khóa cùng header, kiểm đủ line/account/dimension/precision/cân bằng rồi chuyển trạng thái; chặn cả thêm line vào journal posted, kể cả thêm một cặp Nợ/Có vẫn cân. REVOKE direct UPDATE/DELETE journal/journal_line và movement posted khỏi role app; chuyển state qua function có quyền tối thiểu. Trigger/function áp dụng cùng scope/RLS, `search_path` cố định nếu security-definer; function owner không được vô tình bỏ qua tenant/company policy. ADR-004 phải mô tả đường ghi và khóa của SQL trực tiếp, ORM, import/job cùng partition; kiểm chứng ở verification release.

Posting matrix mặc định cho trade fixture: receipt Dr inventory/Cr GRNI; supplier invoice Dr GRNI+input tax/Cr AP; sales invoice Dr AR/Cr revenue+output tax; shipment Dr COGS/Cr inventory; receipt payment Dr bank/Cr AR. Tax/revenue recognition/cutoff thực do policy country/contract; không ép mọi doanh nghiệp dùng cùng timing. Returns/reversal phản ánh nguồn và policy, không xóa journal.

## 5. API và client contract

Base path company data: `/api/v1/tenants/{tenantId}/companies/{companyId}/...`; tenant-shared master ở tenant route riêng; báo cáo tập đoàn/ICO/CON ở `/api/v1/tenants/{tenantId}/groups/{groupId}/...`, authorize trên group và lọc theo quyền từng company thành viên (không trả số liệu company người dùng không được xem). Mọi route parameter là input không tin cậy tới khi membership/ownership được xác minh. Không nhận company mặc định từ browser rồi bỏ server check.

| Pattern | Contract mặc định |
|---|---|
| Create draft | `POST /sales-orders`, decimal strings; trả `201`, ID/version/state và Location |
| Read/list | `GET /sales-orders/{id}` hoặc collection với allowlisted cursor/filter/sort; scoped projection, ETag/version |
| Edit draft | `PATCH /sales-orders/{id}` với `If-Match`; allowlist editable fields, không generic state patch |
| Commands | `POST /sales-orders/{id}/submit`, `/approve`, `/post`, `/cancel` theo state/role; không action nào tồn tại chỉ vì tên này được ví dụ |
| Financial retry | `Idempotency-Key` bắt buộc với mutation có business side effect; scope theo principal/client; same key/different body `422`; in-progress còn lease → `409` + `Retry-After`; terminal outcome/reference durable, replay luôn kiểm scope/action/field hiện tại và không trả cached PII đã mất quyền theo ARCH-TXN-06; hết lease reclaim theo §4, không mutation lần hai |
| Long work | `202 Accepted` + operation URL; status/progress/cancel/retryability/expiry và result scope-bound |
| Concurrency | Stale `If-Match` → `412`; business state conflict → `409`; validation → `422` theo error contract |
| Auth/error | `401` unauthenticated; disclosure policy mặc định: resource ngoài tenant/company → `404`; `403` chỉ khi resource trong scope người dùng thấy được nhưng thiếu quyền action; `429` admission; Problem Details/RFC 9457 + code/field errors/correlation, không stack trace |

Đây là **API thiết kế cho ERP sẽ xây**, không phải API đã có của framework/provider. Mỗi catalog capability phải có endpoint/job/UI mapping trước implementation; read-only/cấu hình/side-effect khác nhau, không sinh mọi route CRUD cho mọi entity.

Browser ERP dùng same-origin BFF/session cookie HttpOnly/Secure/SameSite phù hợp, anti-CSRF cho unsafe methods, CSP và explicit CORS/host allowlist. Partner API dùng OAuth scope phù hợp; không lưu access/refresh token vào localStorage mặc định. Deep-link/download/WebSocket/SSE đều xác minh scope nếu triển khai.

Integration envelope và outbox theo architecture; OpenAPI generated client không sửa tay, breaking change có version/deprecation. Schema/client generation là build step, không tự coi là contract tests pass.

## 6. DB configuration và vận hành chuẩn

Không có một bộ `postgresql.conf` tối ưu cho mọi hardware/provider. Agent MUST tạo environment-specific config bằng IaC, chỉ định engine/version/support/limits và dùng số đo ở verification của release để chốt. Không copy tuning value từ laptop vào production.

| Hạng mục | Required baseline |
|---|---|
| Network/TLS | Private network, firewall allowlist, verify TLS cert/hostname; không expose DB công khai |
| Roles | Migration/owner, runtime app, worker, read-only/reporting, backup/replication tách; app không owner/superuser/BYPASSRLS; least privilege + RLS/FORCE phù hợp |
| Session/context | Transaction-local tenant context do EF Core DbConnection/DbTransaction interceptor set bằng `SET LOCAL`/`set_config(..., true)` ngay sau begin; mọi read/write chạy trong transaction tường minh; không dùng session state không tương thích PgBouncer transaction pooling. PgBouncer ≥1.21 ở transaction mode, đặt `max_prepared_statements` > 0 nếu Npgsql auto-prepare, ngược lại tắt auto-prepare |
| Pool budget | Tổng app+worker+report connections qua proxy bounded dưới server capacity, còn dự phòng admin/replication; một pool budget/cell, không một pool độc lập không giới hạn cho mỗi tenant |
| Timeout | Connection/statement/lock/idle-in-transaction bounded theo workload; DB role riêng cho interactive/batch/report với `statement_timeout`/`work_mem`/`lock_timeout` khác nhau (`ALTER ROLE … SET`); report/export nặng sang replica/OLAP; cancellation end-to-end |
| Durability | `fsync`, WAL, commit durability theo SLA; không tắt để benchmark. Async replica khác vùng không mang RPO 0 |
| Memory | `shared_buffers`/cache theo RAM và managed guidance; `work_mem` budget tính theo concurrent operators/connections, không chỉ một query |
| Vacuum/stats | Autovacuum/analyze theo churn/table; transaction age/bloat/dead tuples monitoring; không tắt autovacuum |
| WAL/checkpoint | Capacity/retention theo write rate, replication lag và PITR; alert replication slot/WAL growth, không để disk full vì CDC |
| Logs | Slow query và lock/deadlock metrics, query fingerprints; không bật log toàn bộ SQL payload/PII/secret tùy tiện |
| Indexes | Composite scope+filter+sort, uniqueness đúng business scope; index bloat/write amplification tracked |
| Partition | Từ migration đầu: journal_line, stock_movement theo `posting_date`; audit_event, outbox theo `created_at`; bounded partition count; unique/FK/partition key constraints được giữ. RLS trên bảng cha, REVOKE truy cập trực tiếp partition con với role app; outbox chỉ DROP theo toàn bộ điều kiện ARCH §5.1 (đã xác nhận bền vững VÀ hết retention, không legal hold/in-flight/DLQ chưa bảo toàn) |
| Roles bổ sung | REVOKE `UPDATE`/`DELETE` journal/journal_line/stock_movement posted khỏi role app; RLS theo `company_id` cho bảng HR/payroll/bank/restricted company; field encryption key ref cho cột nhạy cảm |
| HA/backup | Provider topology/quorum/fencing, base+WAL backup, encryption/KMS, immutable copy và restore/DR procedure |
| Maintenance | Expand/contract, index online khi hỗ trợ, bounded backfill, migration lock guard; không table rewrite lớn trong app startup. Partition/RLS/trigger/function viết SQL thuần trong migration; control plane ghi schema version từng cell; app tương thích schema N/N-1, rollout theo release ring |
| Capacity | p95/p99, IOPS, DB/pool/lock wait, lag, WAL/backup growth, restore time và cost/tenant |

Default development MAY dùng container PostgreSQL đúng major, synthetic seed, volumes và credentials dev riêng. Production không dùng Docker Compose một node như bằng chứng HA. Secrets qua environment secret references/manager; repo chỉ chứa sample không có giá trị thật.

## 7. Index và partition decision records

Mỗi query hot MUST có file/query ID, scope, cardinality, sort/filter, expected page, candidate index và budget trước code. Verification của release mới chạy EXPLAIN/ANALYZE/load theo SEQ-01, ghi actual plan/rows/buffers/lock/IO. Index chỉ thêm nếu phục vụ access path/constraint cần thiết; không index mọi custom field.

journal_line, stock_movement (theo `posting_date`), audit_event và outbox (theo `created_at`) MUST partition theo time-range ngay từ migration đầu, vì chuyển bảng lớn sang partitioned về sau cần rewrite; bảng history khác partition khi có size/retention justification. Partition key phải xuất hiện trong uniqueness design theo PostgreSQL. Business reference uniqueness dùng constraint/dedup registry phù hợp scope nếu time partition làm unique key phức tạp; không làm yếu duplicate invoice/journal guard.

Số dư/read models có rebuild/reconcile; không dùng materialized totals không có watermark rồi coi đúng tuyệt đối. Tránh hot row: số dư GL ghi delta theo `(account, period, dimension-set)` vào `ledger_balance_delta`, job gộp định kỳ theo bucket; đọc số dư = gộp + delta chưa gộp, hoặc projection async kèm watermark. Lock order theo ARCH-TXN-05. Cell scale trước cross-shard ledger; một tenant vượt cell cần ADR riêng, không tự đổi Citus/Distributed SQL giữa chừng.

## 8. Thứ tự code và đầu ra từng work package

Thứ tự là dependency order, không là lệnh chạy test giữa chừng. Hoàn tất toàn bộ WP thuộc release mới verification. Trước WP-00 hoàn tất G0 technical evidence theo REQUIREMENTS/ERP-DECISIONS; lựa chọn đã chốt: S1, .NET10, PG18 CloudNativePG/FPT Cloud VN, Keycloak shared realm/cohort, policy service .NET nội bộ, UUIDv7 ở app. Code/SQL vẫn tương thích PG17/18. Không hỏi lại provider/major/IdP/engine; thay lựa chọn chỉ khi có evidence và ADR amendment, không tự hạ safety.

| Package | Code cần có | Artifact trước khi chuyển phần phụ thuộc |
|---|---|---|
| WP-00 | Solution skeleton, contracts, dependency conventions, env/IaC templates; agent harness nhóm H1 (§8.1) | Build/type-check được, harness H1 chặn đúng vi phạm mẫu, scope/ADR/design rõ; tests chưa chạy |
| WP-01 | Tenant/group/company/branch/IAM/RLS/context interceptor/config/audit, global directory và design system | Membership/policy/config contracts; app shell/routes/states |
| WP-02 | Master/calendar/ledger/CoA/dimension/tax_code/exchange_rate, numbering_counter, transaction/idempotency/outbox/jobs; partition từ đầu | Typed schema/migrations, command/query/error conventions |
| WP-03 | FIN/AR/AP/CAS/TAX/AST và opening balance/import | Posting matrix, journal integrity, report/read model, adapters |
| WP-04 | CRM/SAL/PUR/INV và O2C/P2P screens/processes | End-to-end code không stub; all state/permission/error paths |
| WP-05 | WMS/PLN/MFG/QMS/MNT hoặc PRJ/SVC theo scope; HRM/PAY khi chọn | Vertical algorithms/policies/UI/jobs/data migration |
| WP-06 | BUD/CST/ICO/CON/EPM/GRC và country packs theo scope | Ownership/FX/elimination/SoD rules, close/audit workflows |
| WP-07 | INT/BIA/EXT và public website/SEO/content | Connectors/contracts, ACL-safe data platform, public projection |
| WP-08 | Cells/HA/DR/restore (gồm khôi phục logic một tenant)/tenant move (danh mục state), archive sổ đã đóng, quotas/metering/observability, optimization hooks | IaC/runbooks/scripts, workload/fixtures, cost model inputs |
| WP-09 | Completeness audit toàn bộ code của release | Traceability mọi ID → code/migration/UI/API/job/config/test script; không stub/TODO blocker |
| WP-10 | **Sau code complete release: chạy toàn bộ test và nghiệm thu release** | Checks kết quả thật, fixes/regression, gate sign-off của release, release dossier |

WP-00..10 lặp lại cho từng release (S1/S2/M/E/T); mỗi release chỉ gồm WP thuộc phase của nó. Không biến WP-03 thành một sản phẩm pilot production trước WP-10 của release đang giao. Nếu user đổi scope, ghi quyết định vào task/plan; không tự diễn giải rút scope chỉ để sớm báo xong.

**Bổ sung 15/12/2026 — đa ngôn ngữ:** remediation S1 gồm registry/config allowlist `vi/ja/zh-TW/ko/en`, đủ resource và toàn bộ UI/route title/formatter/IME contract theo [EXPERIENCE §6.2](ERP-EXPERIENCE.md). WP-01 cập nhật nền locale và cấu hình; các WP chức năng cập nhật chuỗi của scope mình; WP-09 kiểm completeness cả 5 ngôn ngữ trước code complete; WP-10 kiểm X-06/X-15 trên cả 5 sau code complete toàn S1. Release sau kế thừa cùng contract. Hiện chỉ bổ sung plan; không coi resource vi/en sẵn có là đã hoàn tất yêu cầu mới hoặc mở runtime gate.

### 8.1 Agent harness và test harness

Mục đích: biến các luật MUST của AGENTS.md/plan thành kiểm soát tự động, không chỉ dựa vào việc agent đọc tài liệu. Harness là code của repo, có owner, version và review như code sản phẩm; nới một luật harness MUST có ADR/ghi quyết định người dùng, không tự tắt để vượt build.

**H1 — Ép luật (WP-00, bắt buộc trước WP-01).** Chỉ dùng kiểm tra tĩnh hoặc chặn lệnh, không chạy code sản phẩm nên không vi phạm SEQ-01.

| ID | Kiểm soát | Cơ chế baseline |
|---|---|---|
| H1-01 | Chặn runtime test/benchmark khi release chưa code complete (`dotnet test`, vitest, playwright, k6…); ngoại lệ chỉ spike đúng SEQ-01(i) | Agent hook đọc `release-state.json` (release, phase, `code_complete`, người xác nhận, manifest/checksum và evidence WP-09). Kiểm cwd/target/references của spike, không chỉ tên thư mục; không cho src/ reference spike hoặc chạy suite sản phẩm qua wrapper |
| H1-02 | Chặn push/force/reset hard, deploy, migration lên DB thật, gửi dữ liệu ra ngoài (AGENTS 9) | Permission deny + hook; danh sách lệnh trong repo |
| H1-03 | Tiền/số lượng/tỷ giá không dùng `double`/`float`; rounding qua helper chuẩn (BP §3) | Roslyn analyzer + ESLint rule cho client, lỗi build |
| H1-04 | Query/DbContext không bypass tenant interceptor; raw SQL parameterized; không `IgnoreQueryFilters` ngoài allowlist có lý do | Roslyn analyzer + allowlist có review |
| H1-05 | Dependency direction giữa module/layer theo §2.1 | Analyzer/MSBuild rule kiểm tra project reference và namespace |
| H1-06 | Migration: scope đúng classification (tenant-shared không buộc company_id), RLS/index/partition theo §3/§7; cấm DDL phá dữ liệu không có ADR; posted có controls §4 | `squawk` + phân tích tĩnh SQL sinh từ migration, không kết nối/apply migration lên DB trước code complete. Đọc pg_catalog/áp migration/kiểm trigger và RLS thực tế thuộc H3 tại WP-10 |
| H1-07 | PR/task ghi ID, tenant/company scope, quyền, tác động kế toán, bằng chứng (AGENTS 4) | PR template + CI check |
| H1-08 | Traceability: ID trong code/test/migration tồn tại trong catalog; báo ID của release chưa có code; manifest S1 gồm lát S1 | Script đọc ERP-FUNCTION-CATALOG + manifest (VERIFICATION §8.2) |
| H1-09 | Secret/SAST/SCA/SBOM/license | CI static checks (OPS-08) |

**H2 — Hỗ trợ agent (WP-00..01, mở rộng dần).**
- Skill/template sinh vertical slice đúng §2 (endpoint, command, validator, posting, outbox, audit, permission, UI route, fixture rỗng).
- Skill thêm posting rule: dòng posting matrix + fixture Nợ/Có kỳ vọng + tham chiếu ID.
- Skill ADR theo mẫu ARCH §9.
- Subagent review chuyên biệt trước merge: tenant/company isolation; tính đúng kế toán (cân bằng, đảo/điều chỉnh, idempotency, numbering). Review là bằng chứng bổ sung, không thay gate.
- Context theo phạm vi: mỗi module có file hướng dẫn ngắn trỏ về ID catalog/ADR liên quan; hook đầu phiên nạp `release-state.json` và ID đang làm.

**H3 — Test harness (viết trong coding, chạy ở WP-10 theo SEQ-01).**
- Môi trường tạm: Testcontainers PostgreSQL đúng major production đã chốt ở ADR-005 + PgBouncer như production. Chuẩn bị matrix PG17 + PG18 cho contract tương thích đã cam kết; **chỉ chạy ở WP-10**, không khởi chạy container/runtime test từ build/static CI trước code complete.
- Fixture loader theo tenant/company/period; golden dataset kế toán/thuế (VERIFICATION §3–4) có owner ký.
- Data generator deterministic theo seed và phân bố §4 REQUIREMENTS, tới quy mô 1 tỷ records/1 triệu accounts cho G6.
- Kịch bản k6 L1–L8, tiện ích fault injection/chaos/DR, báo cáo kết quả gắn ID và gate.

## 9. Checklist trước tuyên bố code complete

- Mỗi ID scope có code thật và trạng thái implementation riêng với trạng thái test. Test chưa chạy phải ghi pending, không “DONE” toàn diện.
- Entity/field/state/permission/API/event/posting/config/migration được map; endpoint/menu không orphan.
- UI đủ normal/loading/empty/error/conflict/pending/permission/mobile và keyboard paths; không chỉ homepage đẹp.
- No plaintext secrets, no permissive tenant fallback, no arbitrary SQL/JS custom rules, no posted edit, no fake success cho payment/posting.
- Có fixtures/check scripts và môi trường verification của release đã chuẩn bị; không chạy chúng trước code complete (trừ ngoại lệ SEQ-01).
- External/country/vendor gaps được ghi rõ. Không dùng mock-only integration làm bằng chứng production adapter hoàn chỉnh.

## 10. Quản trị maintainability sau phát hành

Giữ module owner/contract/changelog; dependency và security patches có support window. Mỗi thay đổi phải cập nhật ADR/contract/config schema khi ảnh hưởng, giữ compatibility cho rolling upgrade và consumers. Deprecation có migration/expiry, không giữ flag/workaround vô thời hạn.

Architecture checks ở verification của release kiểm tra dependency direction/circular imports/module access; review diff ưu tiên rule ở đúng domain và query budget. Tách service/schema chỉ khi có requirement/measurement, không vì file dài. Onboarding developer phải đi từ task/catalog đến slice tương ứng mà không cần đọc toàn bộ codebase.

Support lifecycle MUST có owner/calendar; rà dependency/provider support ít nhất mỗi quý, lập kế hoạch major upgrade đủ sớm trước EOL, mục tiêu trước EOL ít nhất 6 tháng theo scope/hợp đồng. Dự án nhiều năm không được giữ nguyên .NET/PostgreSQL của ngày lập plan tới khi hết hỗ trợ. **Milestone bắt buộc:** .NET 10 LTS hết hỗ trợ 14/11/2028, MUST nâng lên LTS kế tiếp (.NET 12) cùng EF Core/Npgsql provider tương ứng như **việc bảo trì runtime riêng**, tách khỏi release M và không phụ thuộc M code complete: nâng trên nhánh release đã phát hành, verification riêng (toàn bộ regression + perf baseline + security), hạn chót production 05/2028 (≥6 tháng trước EOL); là ngoại lệ (iv) của SEQ-01. Nâng version bằng ADR/migration/compatibility; toàn bộ scope upgrade code xong rồi mới chạy verification tương ứng, không tự nâng dependency ngầm.

## 11. Handoff để agent triển khai nhất quán

Các artifact khởi động đã có: [quyết định](ERP-DECISIONS.md), [country pack/fixture contract](ERP-COUNTRY-PACK-VN.md), [scope](release-manifest.json), [workload](workload-manifest.json), [release state](../release-state.json). Giữ manifest 112 full ID + 11 slice của S1, không tự tạo lại một scope nhỏ hơn. `harness_enforced=false` cho tới khi H1 được implement; một file state không tự chặn lệnh. Trạng thái design baseline không là code complete hay runtime gate pass.

Trước thiết kế một luồng nghiệp vụ, tra [ERP-BUSINESS-PRACTICES](ERP-BUSINESS-PRACTICES.md) và nguồn tương ứng. VErp là tham chiếu read-only về flow/state/field/exception; dùng quy tắc đã chọn để soạn thiết kế cụ thể, không sao chép SQL Server/Angular, các hook SQL/JS hoặc đường sửa/xóa approved sang target. Đọc source không được báo thành runtime verification; giữ nguyên stack, scope/tier và SEQ của release. Chỉ hỏi owner cho policy/mâu thuẫn còn ảnh hưởng đáng kể, không yêu cầu họ tự thiết kế lại ERP.

Khi triển khai, agent MUST dùng và đối chiếu plans/release-manifest.json đã chốt, mặc định bắt đầu S1; bổ sung task/design/code/test traceability từ ID catalog, không hỏi lại scope/mặc định đã được ủy quyền; không tự bỏ vertical/khó khăn để báo hoàn thành. Ghi requirement/ADR/route/schema/contract/config và owner cho phần được giao. Trạng thái riêng: `planned`, `designed`, `implemented_tests_pending`, `accepted`, `blocked_with_reason`; không dùng một DONE che cả code và test chưa chạy.

Các baseline kỹ thuật đã ghi đủ để tự xử lý lựa chọn thông thường. Quyết định thay đổi API public, authorization/data boundary, kế toán/thuế, residency hoặc scope phải cập nhật spec/ADR và xác nhận owner phù hợp. Không tự hứa giảm rework về zero; final evidence là điều kiện chấp nhận thực tế.

Lệnh giao việc tham khảo:

```text
Đọc AGENTS.md và bộ required specification trong plans/ERP-*.md.
Triển khai toàn bộ release tôi giao (S1/S2/M/E/T) theo catalog và blueprint; giữ các ID và MUST.
Tạo scope/traceability manifest, thực hiện WP-00..09 theo dependency và tự xử lý việc kỹ thuật thông thường.
Code xong toàn bộ release rồi mới chạy WP-10: test tập trung, sửa lỗi và kiểm chứng lại phần ảnh hưởng tới khi đạt gate của release.
Không tự thu nhỏ scope, bỏ validation/tenant isolation, báo test pass khi chưa chạy hoặc tự commit/push/deploy.
Báo rõ các quyết định domain/legal/provider còn thiếu; tiếp tục phần độc lập, không tự bịa rule hoặc số benchmark.
```
