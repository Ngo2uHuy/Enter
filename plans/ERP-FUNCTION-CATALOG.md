# Catalog chức năng ERP — yêu cầu bắt buộc theo phạm vi release

Phiên bản 1.4, ngày 07/12/2026. Dùng cùng [yêu cầu](ERP-REQUIREMENTS.md), [kiến trúc](ERP-ARCHITECTURE.md), [blueprint](ERP-IMPLEMENTATION-BLUEPRINT.md), [UI/UX–SEO–config](ERP-EXPERIENCE.md), [thuật toán](ERP-ALGORITHMS.md) và [kiểm chứng](ERP-VERIFICATION.md). Tổng: 39 module, 378 capability.

## Hợp đồng dùng chung cho mọi ID

Mỗi dòng là một capability có ID ổn định và điều kiện nghiệm thu tối thiểu; agent MUST chuyển thành thiết kế/task đầy đủ trước coding theo §5 của yêu cầu. MUST code xong toàn bộ scope được giao rồi mới chạy các nghiệm thu/test tập trung; trong coding chỉ chuẩn bị fixtures/scripts và review/static/build cần thiết. Đây là catalog baseline, không phải tuyên bố bao phủ mọi ngành/quốc gia trên thế giới. Một capability có thể cần nhiều màn hình, endpoint và job; không đồng nhất một dòng với một API CRUD.

**S/M/E/T**: tier tối thiểu; tier cao kế thừa tier thấp **trong module được chọn**. Module ngành/payroll/AI có thể không được chọn cho một release. Không tự mở rộng scope vì thấy tier của khách hàng cao hơn. Role ghi ở mỗi module là role nghiệp vụ được phép trong company/tenant được cấp; không phải quyền toàn nền tảng. Finance/payroll/bank/admin phải có SoD và step-up theo policy.

**Lát S1 (S-slice)**: phần tối thiểu của một ID tier M/E mà tier S cần làm nền; ID giữ nguyên tier, phần ngoài lát vẫn thuộc tier gốc. S1 = mọi ID tier S trừ CRM/WEB/BIA/PAY-09 + các lát S1 ghi trong từng ID; manifest S1 (X-14/H1-08) MUST gồm lát S1.

Mọi ID MUST kế thừa: authorization server-side; tenant/company scope; validation; state/version conflict; audit; idempotency cho mutation có side effect; localization; error contract; import/export quyền tương đương UI; pagination/quota; test từ chối truy cập trái quyền. Nghiệm thu trong bảng **bổ sung** các yêu cầu chung này, không thay thế chúng.

**Localization bắt buộc từ S1 (bổ sung 15/12/2026):** UI của mọi ID thuộc release MUST có đủ `vi`, `ja`, `zh-TW` (phồn thể Đài Loan), `ko`, `en`, mặc định `vi`, theo REQ-BIZ-09 và [EXPERIENCE §6.2](ERP-EXPERIENCE.md). UXD-01/02/03/05/09/10 sở hữu trải nghiệm/nhãn/IME; CFG-01/02/03/07/08 sở hữu registry/validation/scope/change cho `ui.locale`; acceptance X-06/X-15. Đây là điều kiện dùng chung của ID hiện có, không thêm capability/tier hoặc chuyển WEB-07/country pack ngoài scope vào S1.

Thiết kế quy trình mặc định dùng [ERP-BUSINESS-PRACTICES](ERP-BUSINESS-PRACTICES.md), đối chiếu VErp trong `D:\Source` và nguồn ERP/case study chính thức. Agent map BP-ID → ID catalog → nguồn → quyết định → state/field/permission/posting/fixture; không hỏi người dùng định nghĩa lại các luồng đã có căn cứ. BP-ID không là capability mới, không đổi 378 ID/tier/release; đặc thù ngành và các phần mới chỉ có plan trong VErp không tự được coi là chức năng đã triển khai hoặc bắt buộc ở S1.

Trước G0, mỗi ID thuộc S1/S2 (tier S và mọi lát S1) có posting/tác động kế toán MUST có dòng trong **posting matrix** ([ERP-POSTING-MATRIX.md](ERP-POSTING-MATRIX.md), baseline thiết kế theo ERP-DECISIONS, chuyên môn xác minh statutory binding trước activation/phát hành) (bút toán kỳ vọng Nợ/Có theo pack quốc gia, ví dụ pack VN) và **permission theo action** ([ERP-PERMISSION-MATRIX.md](ERP-PERMISSION-MATRIX.md), baseline thiết kế quyền đã chọn; review/deny tests xem/tạo/duyệt/post/đảo/xuất vẫn bắt buộc); ID tier khác bổ sung các dòng này trước gate release tương ứng. Numbering chứng từ pháp lý MUST liên tục theo ký hiệu/loại/kỳ, được cấp trong cùng transaction posting; retry idempotent trả lại cùng số, không cấp số mới. Mọi điểm pháp lý VN trong catalog là rule của country pack VN, có phiên bản theo ngày hiệu lực và cần chuyên gia xác minh trong legal register (RESEARCH §5); không coi là đã chốt.

Chủ sở hữu (owner) cho các cặp chồng chéo: hóa đơn bán — TAX-12 sở hữu số/ký/phát hành HĐĐT, SAL-06 chỉ tạo yêu cầu xuất hóa đơn, AR-01 ghi công nợ; hóa đơn mua — PUR-05 chỉ đối chiếu 2/3 chiều, match/hold (không sinh bút toán), AP-01 là chủ duy nhất post hóa đơn NCC và mở công nợ; credit limit — SAL-04 kiểm tra khi lập đơn, dùng hạn mức AR-06; OCR — DOC-05 (EXT-05 dùng lại); SoD — IAM-06 owner rule, GRC-02 owner review/báo cáo; rule engine — CFG-05 (WFL-06 dùng lại); planning — EPM-01..04 owner, BUD-07..08 owner kiểm soát cam kết.

State mặc định cho chứng từ: `draft → submitted → approved → posted/completed`; có `rejected/cancelled/reversed` theo domain. Không ép tất cả module dùng chung enum. Mỗi chức năng MUST chốt precondition/state/actor và error path trong task. Posted không quay về draft bằng API thường. Duyệt không đồng nghĩa được thực hiện thanh toán thật.

Trường dữ liệu tối thiểu dùng lại theo domain: ID/scope, business reference, business/posting date, state/version, actor/timestamps; money có currency/rounding, journal có debit/credit/account/dimensions; quantity có UOM/precision; file có content hash/classification. Trường cụ thể và accounting mapping MUST được domain owner chốt, không để agent tự suy luật.

Phase gợi ý theo module là thời điểm bắt đầu; capability tier cao của cùng module có thể tới P4/P7 mới làm. Mọi ID khi chọn vào release cần happy path, failure path và scope test; không chấp nhận chỉ tạo menu trống.

**Ủy quyền chốt baseline (1.4):** ERP-DECISIONS và release/workload manifests đã có; agent tự hoàn thiện thiết kế/task từ nguồn. Các cụm draft/chờ owner trong bản cũ không yêu cầu hỏi lại lựa chọn thông thường: design do agent chọn/review, statutory binding/pháp lý do chuyên gia xác minh trước activation/phát hành. Không tự ký thay hoặc bỏ TT58/positive conformance; code-complete/gate vẫn đòi implementation/evidence thật.

## 01. FND — Tổ chức, tenant và subscription

Role: platform operator, tenant admin, company admin theo scope. Bắt đầu P1; phụ thuộc IAM/OPS.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| FND-01 | S | Provision tenant với region, plan, owner và trạng thái onboarding | Retry provisioning không tạo tenant/database thứ hai |
| FND-02 | S | Khai báo group/legal entity, mã thuế, currency, fiscal calendar | Chặn mã pháp nhân trùng trong scope; đổi currency sau posting bị kiểm soát |
| FND-03 | S | Branch/site/department/cost center và hiệu lực cây tổ chức | Chặn vòng lặp; báo cáo lịch sử dùng cơ cấu đúng kỳ |
| FND-04 | S | Warehouse/location thuộc company/site, không nhầm pháp nhân | User kho A không xem số tồn kho B trái quyền |
| FND-05 | S | Membership và chuyển context tenant/company rõ ràng | Đổi context không tái dùng cache/token dữ liệu company cũ |
| FND-06 | S | Entitlement user/module/storage/API và grace policy | Hết quota không làm dở dang transaction đã được tiếp nhận |
| FND-07 | M | Configuration inheritance group/company/site có override | Hiển thị nguồn cấu hình; override không ảnh hưởng company khác |
| FND-08 | E | Tenant placement và dedicated deployment có routing version | Chặn write từ routing cũ sau khi cutover cell |
| FND-09 | E | Suspend, offboard, export và retention/legal hold | Suspend chặn mutation; không xóa dữ liệu đang legal hold |
| FND-10 | T | Data residency và lịch phát hành theo tenant | Job, backup, analytics không vượt vùng được phép |

## 02. IAM — Identity, quyền và phân tách nhiệm vụ

Role: security admin, tenant admin, auditor; không tự cấp quyền nhạy cảm cho mình. P1.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| IAM-01 | S | Đăng nhập OIDC, MFA theo policy, session/logout/revocation | Token hết hạn/revoked không dùng tiếp qua API hoặc job |
| IAM-02 | S | Mời user, kích hoạt, khóa và kết thúc membership | Link mời có expiry, dùng một lần, đúng tenant/người nhận |
| IAM-03 | S | Role/permission theo module/action và company | API từ chối dù UI bị gọi trực tiếp với quyền thiếu |
| IAM-04 | M | ABAC theo kho, department, amount và ownership. Lát S1: scope theo chi nhánh/kho/own (B/O) dùng bởi FND-04 và permission matrix | Hai user cùng role nhưng khác scope nhận đúng dữ liệu |
| IAM-05 | M | Mask field nhạy cảm và quyền export riêng. Lát S1: mask field nhạy cảm (lương, TK ngân hàng, CCCD) | PII bị che cả API, search, report và file export |
| IAM-06 | E | SoD rule (owner rule; GRC-02 owner review/báo cáo): tạo/duyệt/trả tiền, sửa ngân hàng/chi tiền. Lát S1: kiểm SoD lúc cấp quyền và lúc giao dịch cho SOD-01..16 (permission matrix §5) | Phát hiện conflict trực tiếp và qua role kế thừa/delegation |
| IAM-07 | E | Enterprise SSO/federation và domain policy | User bị disable tại IdP mất quyền trong thời hạn policy |
| IAM-08 | E | SCIM provisioning/deprovisioning và group mapping | Retry group/user sync không nhân membership; revoke có audit |
| IAM-09 | E | Access review, quyền tạm thời và break-glass | Quyền hết hạn tự thu hồi; break-glass bắt buộc lý do/cảnh báo |
| IAM-10 | T | Privileged access và bằng chứng kiểm soát liên vùng | Mọi privileged session truy được ticket, scope và người cấp |

## 03. MDM — Master data

Role: data steward, sales/purchase master admin, finance master admin. P1/P2.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| MDM-01 | S | Party dùng chung customer/supplier/contact, company overrides | Không nhân party khi một đối tác vừa mua vừa bán |
| MDM-02 | S | Item/service/SKU, category, trạng thái và tài khoản mặc định | Item ngừng bán bị chặn order mới, vẫn xem được lịch sử |
| MDM-03 | S | UOM và conversion theo item có precision | Chuyển thùng–cái và rounding không tạo tồn âm giả |
| MDM-04 | S | Currency/rate type/effective date và nguồn tỷ giá | Chứng từ posted giữ rate snapshot khi bảng tỷ giá đổi |
| MDM-05 | S | Payment terms, calendars, address/tax registration; địa chỉ dùng đơn vị hành chính có hiệu lực theo ngày (NQ202/2025/QH15: 34 tỉnh, bỏ cấp huyện từ 01/7/2025; mã ĐVHC theo QĐ19/2025/QĐ-TTg, hiệu lực theo ngày); MST cá nhân = số định danh cá nhân (người nước ngoài vẫn dùng MST) — theo RESEARCH §5.1 — chờ chuyên gia ký | Due date đúng ngày nghỉ/cutoff theo policy được cấu hình |
| MDM-06 | S | Chart of accounts và dimensions theo company/book | Chặn xóa account đã dùng; dimension bắt buộc khi posting; CoA mẫu TT99/TT133 có phiên bản, tenant tự mở TK cấp 2/3 (TT99 bỏ cấp 2 của 111/112/156/211/213/334/511/521…), mapping theo năm tài chính (xem POSTING-MATRIX §5, Q14) |
| MDM-07 | M | Variant, lot/serial policy, barcode/GS1 mapping | Serial uniqueness theo scope; barcode trùng được xử lý rõ |
| MDM-08 | M | Master approval, effective dating và dedup/merge. Lát S1: merge party trùng (`mdm.party.merge`) không mất chứng từ | Merge không làm mất chứng từ; sửa bank detail cần kiểm soát |
| MDM-09 | E | Group template, local mapping và data ownership | Publish template không ghi đè override đã được duyệt |
| MDM-10 | T | Global identifiers và phân phối master qua nhiều vùng | Version conflict được phát hiện; dữ liệu không vượt residency |

## 04. WFL — Workflow và rule

Role: process owner, approver, requester; P1 cho duyệt cơ bản, P3+ cho orchestration.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| WFL-01 | S | Submit/approve/reject có lý do và lịch sử | Người tạo không tự duyệt khi policy cấm |
| WFL-02 | M | Duyệt nhiều cấp theo amount/company/category. Lát S1: duyệt theo ngưỡng N0/N1/N2 tuần tự | Số tiền vượt ngưỡng không bỏ qua cấp duyệt bắt buộc |
| WFL-03 | M | Duyệt song song, quorum và thứ tự điều kiện | Callback trùng không hoàn tất hai lần hoặc thiếu quorum |
| WFL-04 | M | Delegation có scope/expiry, escalation/SLA. Lát S1: delegation duyệt có scope/hạn, áp SoD như người ủy quyền (dùng bởi WFL-01, PERM D10) | Hết ủy quyền không thể tiếp tục phê duyệt instance mới |
| WFL-05 | M | Version rule, effective date và in-flight policy | Instance đang chạy giữ hoặc migrate version theo quyết định đã audit |
| WFL-06 | E | Decision table, simulation và giải thích kết quả (dùng rule engine của CFG-05) | Cùng input/version cho cùng quyết định; rule mâu thuẫn bị báo |
| WFL-07 | E | Long-running workflow có retry/timeout/compensation | Crash/restart tiếp tục đúng bước; side effect không bị nhân đôi |
| WFL-08 | T | BPMN/DMN interchange nếu nằm trong hợp đồng | Import/export round-trip trên engine đã chọn và có conformance test |

## 05. DOC — Tài liệu và cộng tác

Role: document owner, business user theo quyền chứng từ, records admin. P1/P2.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| DOC-01 | S | Attachment versioned, checksum, giới hạn loại/kích thước | File độc hại/quá cỡ bị quarantine/chặn trước khi chia sẻ |
| DOC-02 | S | Document template, PDF và snapshot nội dung phát hành | Render lại bản đã phát hành không âm thầm dùng template mới |
| DOC-03 | S | Comment/mention/task gắn chứng từ và policy người nhận | Notification không gửi nội dung company trái quyền |
| DOC-04 | S | Tìm kiếm metadata/nội dung theo quyền | Kết quả và snippet không lộ file restricted |
| DOC-05 | M | OCR/scan vào draft có kiểm tra người dùng (owner OCR; EXT-05 dùng lại) | OCR sai tiền/thuế không được tự posting |
| DOC-06 | S | E-sign/chữ ký số qua provider (gồm ký từ xa/HSM; cần cho HĐĐT; NĐ23/2025 — theo RESEARCH §5.1 — chờ chuyên gia ký) và evidence package | Kiểm tra status/hash/certificate theo scope; callback trùng an toàn |
| DOC-07 | E | Retention, legal hold, audit và archive; thời hạn lưu tối thiểu theo Luật Kế toán/NĐ174/2016 là mặc định của pack VN, không cho cấu hình ngắn hơn (cần xác minh) | Xóa theo lịch không vượt legal hold hoặc kỳ lưu bắt buộc |
| DOC-08 | T | Records/discovery export theo case và chain of custody | Export có manifest/hash/quyền và audit người truy xuất |

## 06. CRM — Khách hàng và cơ hội

Role: sales representative/manager, customer service, privacy owner. P2; sâu hơn theo gói.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| CRM-01 | S | Lead, nguồn, owner và phát hiện trùng | Convert lead không tạo customer trùng ngoài policy |
| CRM-02 | S | Account/contact, consent và lịch sử tương tác | Opt-out được tôn trọng khi tạo campaign/notification |
| CRM-03 | S | Opportunity, pipeline/stage, probability và expected close | Không đổi stage bỏ qua field/approval bắt buộc |
| CRM-04 | S | Activity/task/meeting và follow-up | Reminder đúng timezone và quyền owner/delegate |
| CRM-05 | M | Territory/team assignment và handover | Chuyển owner không làm lộ dữ liệu territory khác |
| CRM-06 | M | Campaign/source attribution và conversion | Báo cáo phân biệt lead, opportunity và doanh thu đã ghi nhận |
| CRM-07 | M | Sales forecast, quota và version snapshot | Forecast không thay booked revenue trong báo cáo tài chính |
| CRM-08 | E | Customer 360, cross-company permission và duplicate policy | Group view chỉ tổng hợp company được phép và có lineage |

## 07. SAL — Bán hàng, order-to-cash

Role: sales, sales approver, warehouse, billing; FIN/AR thực hiện ghi sổ. P2.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| SAL-01 | S | Quote/version, validity, price/tax/discount | Quote hết hạn hoặc đổi giá phải tái xác nhận theo policy |
| SAL-02 | S | Sales order, line/UOM/delivery date và amendment | Đơn được duyệt giữ version; sửa amount kích hoạt lại duyệt |
| SAL-03 | S | Price list, tier price, promo và discount limit | Không cộng discount vượt hạn; rounding theo currency |
| SAL-04 | S | Credit check khi lập đơn dựa exposure, overdue và hold; dùng hạn mức do AR-06 quản lý, hạn mức cơ bản (theo khách hàng) tự chứa ở S | Hai order đồng thời không vượt hạn mức do race condition |
| SAL-05 | S | Reservation, partial delivery và backorder | Tổng giao không vượt ordered quantity trừ tolerance được duyệt; hàng gửi bán/chưa chuyển quyền kiểm soát hạch toán 157 (xem PM-013); hàng đã giao chưa xuất hóa đơn cuối kỳ theo chính sách ghi nhận doanh thu (xem Q16, cùng SAL-06) |
| SAL-06 | S | Yêu cầu xuất hóa đơn theo shipment/order và revenue/tax mapping (phát hành/số/ký dùng engine TAX-12; ghi công nợ ở AR-01) | Retry invoice không lập hai hóa đơn cho cùng billable quantity |
| SAL-07 | S | Return/RMA, credit note và reverse stock/cost | Trả một phần đối soát đúng quantity/value/tax gốc |
| SAL-08 | M | Blanket contract, releases và pricing agreement | Release không vượt commitment/validity theo contract |
| SAL-09 | E | Revenue schedule, contract obligations/deferred revenue | Tổng recognize/defer khớp contract và policy kế toán đã duyệt |
| SAL-10 | E | Cross-company/drop-ship sales chain | SO/PO/delivery/invoice liên kết, không nhận doanh thu hai lần |

## 08. PUR — Mua hàng, procure-to-pay

Role: requester, buyer, approver, receiver, AP; SoD bắt buộc. P2.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| PUR-01 | S | Purchase requisition theo department/cost center; hold theo budget chỉ khi module BUD được bật (tier M+) | Requisition thiếu quyền bị hold; thiếu budget bị hold theo policy khi BUD bật |
| PUR-02 | M | RFQ, supplier bids và comparison có audit | So sánh cùng currency/UOM/tax basis; lưu tiêu chí chọn |
| PUR-03 | S | Purchase order, giá, terms và approval | Change order sau duyệt có version và tái duyệt cần thiết |
| PUR-04 | S | Goods receipt/service acceptance, partial/tolerance | Không nhận vượt tolerance hoặc sai company/warehouse |
| PUR-05 | S | Supplier invoice với 2-way/3-way match: chỉ match/hold, không sinh bút toán (post hóa đơn NCC thuộc AP-01) | Sai giá/quantity/receipt bị block trước payment |
| PUR-06 | S | Purchase return/debit note và liên kết receipt | Reverse tồn/thuế/công nợ đúng quantity còn được trả |
| PUR-07 | M | Supplier onboarding/risk/bank validation | Đổi bank detail không được người đó tự duyệt payout |
| PUR-08 | M | Blanket PO/contract/release và commitment | Budget commitment được release đúng khi invoice/cancel |
| PUR-09 | M | Landed cost allocation freight/duty theo policy | Tổng phân bổ bằng chi phí nguồn, rounding được xử lý |
| PUR-10 | E | Strategic sourcing và supplier performance | KPI on-time/quality có nguồn và không tự ý đổi kỳ lịch sử |

## 09. INV — Inventory và định giá

Role: inventory controller, warehouse operator, cost accountant. P2; phụ thuộc MDM/FIN.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| INV-01 | S | On-hand/reserved/available theo location/UOM | Available tính đúng concurrent reservation, không oversell |
| INV-02 | S | Receipt/issue/movement immutable với source reference | Replay không sinh movement thứ hai |
| INV-03 | S | Transfer trong company, in-transit và xác nhận nhận | Không tăng tồn đích khi chưa hoàn thành bước theo policy |
| INV-04 | S | Adjustment có reason, approve và GL mapping | Tổng quantity/value delta khớp journal điều chỉnh |
| INV-05 | S | Physical count, freeze/cutoff và variance | Movement lúc kiểm kê được phân kỳ, không đếm hai lần |
| INV-06 | S | Phương pháp giá theo chính sách từng item/book: FIFO, bình quân gia quyền cuối kỳ, bình quân tức thời (di động), thực tế đích danh; chỉ hỗ trợ kê khai thường xuyên (TT99 bỏ TK 611/631); chứng từ lùi ngày trong kỳ đang mở được recost forward ở tier S (INV-11 giữ recost lớn/xuyên kỳ) | Golden dataset receipt/issue/backdate cho valuation mong đợi |
| INV-07 | M | Standard cost, cost version và variance | Đổi standard cost có hiệu lực, variance trace tới transaction |
| INV-08 | M | Lot/serial/expiry và truy xuất hai chiều | Tìm được supplier receipt và customer delivery của lot lỗi |
| INV-09 | M | Quality/quarantine/blocked stock status | Stock bị hold không được allocate/issue cho khách |
| INV-10 | M | Consignment/customer-owned/supplier-owned stock | Tồn sở hữu bên khác không cộng sai vào tài sản company |
| INV-11 | E | Revaluation, cost close và recost lớn/xuyên kỳ/kỳ đã đóng (backdate trong kỳ mở thuộc INV-06) | Revaluation không sửa journal cũ; chặn kỳ khóa hoặc tạo adjustment |
| INV-12 | E | Inventory–GL reconciliation theo book/company | Quantity/value/movement và control accounts đối soát tới chứng từ |
| INV-13 | S | Phiếu xuất kho kiêm vận chuyển nội bộ điện tử khi chuyển kho giữa chi nhánh/tỉnh (rule pack VN, cần xác minh) | Chứng từ liên kết transfer; số liên tục theo ký hiệu; retry không phát hành trùng |

## 10. WMS — Quản lý kho nâng cao

Role: warehouse supervisor/operator, logistics; chọn vertical P3.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| WMS-01 | M | Bin/zone/capacity và directed putaway | Không putaway hàng không tương thích hoặc vượt capacity policy |
| WMS-02 | M | Mobile barcode receipt/putaway/issue | Scan trùng/offline sync không nhân movement |
| WMS-03 | M | Wave/batch/zone picking và task assignment | Một stock unit không cấp cho hai task xung đột |
| WMS-04 | M | FEFO/FIFO picking, replenishment và exceptions | Lot hết hạn/bị hold không được chọn ngoài override audit |
| WMS-05 | M | Packing, carton/pallet/SSCC và kiểm tra giao | Packed quantity khớp picked/shipped quantity |
| WMS-06 | M | Cycle count theo ABC/risk và recount approval | Counter không tự duyệt variance vượt ngưỡng |
| WMS-07 | E | Cross-docking, yard/dock appointment và ASN | Trace receipt → shipment không tạo tồn không có thật |
| WMS-08 | T | Automation/3PL/MHE integration qua adapter | Duplicate/out-of-order message không double pick/ship |

## 11. FIN — General ledger, sổ và khóa kỳ

Role: accountant, chief accountant, controller; SoD và period controls bắt buộc. P2; multi-book P4.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| FIN-01 | S | Chart of accounts, ledger và dimension rules | Không post vào account inactive/summary hoặc thiếu dimension |
| FIN-02 | S | Fiscal year/period, soft/hard close và reopen; soft-close chỉ role kế toán trưởng/closer được post adjustment; reopen là quyền riêng, có lý do và audit; đóng kỳ từng subledger AR/AP/INV trước GL | Posting vào kỳ hard-close bị chặn cả import/job/admin business API; không đóng GL khi subledger còn mở |
| FIN-03 | S | Manual journal, attachment, maker/checker; tại tier S là owner chi phí lương: template "import bảng lương tổng hợp" (Nợ 622/627/641/642 – Có 334; trích BH; khấu trừ TNCN) cho tới khi PAY-02/06 (tier M) có (xem PM-096..100) | Journal lệch debit/credit không commit bất kỳ line nào |
| FIN-04 | S | Automatic posting từ subledger, mapping version | Một source/version chỉ tạo journal hợp lệ một lần |
| FIN-05 | S | Recurring journal/accrual và reversal schedule | Retry scheduler không ghi trùng; reversal đúng kỳ mở |
| FIN-06 | S | Journal reversal/correction có reference/reason | Bản posted gốc còn nguyên; audit nối được chuỗi điều chỉnh |
| FIN-07 | S | Trial balance, GL detail, balance sheet và P&L | Report tie-out debit/credit và drill-down tới source |
| FIN-08 | S | Cash flow theo phương pháp được chọn; mặc định pack VN hỗ trợ cả phương pháp trực tiếp và gián tiếp | Cash flow reconcile với biến động cash và mapping được duyệt |
| FIN-09 | S | Chênh lệch tỷ giá đã thực hiện và đánh giá lại cuối kỳ (FX revaluation/settlement, realized/unrealized); rule chọn tỷ giá thực tế (tỷ giá mua/bán của NHTM nơi giao dịch, áp cho tài sản/nợ phải trả) là rule pack VN, có phiên bản theo ngày hiệu lực, cần chuyên gia xác minh; chênh lệch đánh giá lại cấu hình ghi qua 413 rồi kết chuyển hoặc ghi thẳng 515/635, mặc định theo posting matrix (xem PM-112..114, Q4) | Dataset nhiều rate/partial settlement không tính FX hai lần |
| FIN-10 | M | Allocations theo driver, effective rule và rounding | Tổng allocate bằng nguồn, có residual policy và reversal |
| FIN-11 | M | Close checklist, dependencies và owner sign-off | Không close khi subledger còn unreconciled exception bắt buộc |
| FIN-12 | M | Subledger control và reconciliation automation | AR/AP/stock/asset control accounts khớp từng kỳ/company |
| FIN-13 | E | Parallel books/multi-GAAP và adjustment ledger (giữ tier E; không thuộc baseline S của pack VN) | Local/IFRS adjustments tách nguồn, không ghi đè book gốc |
| FIN-14 | E | Multi-currency, translation và presentation rules | Historical/average/closing rates theo account policy đã duyệt |
| FIN-15 | E | Group chart mapping và consolidation package | Mapping có hiệu lực; unmapped account làm fail package |
| FIN-16 | T | Continuous close, ledger integrity và audit evidence | Rerun report as-of cho cùng kết quả từ snapshot/posted history |
| FIN-17 | S | BCTC theo mẫu VN (B01–B09, thuyết minh), sổ kế toán theo hình thức ghi sổ, mẫu chứng từ bắt buộc (phiếu thu/chi, nhập/xuất kho), xuất XML nộp BCTC; hỗ trợ ba chế độ: TT99/2025 (từ 01/01/2026), TT133/2016 (DNNVV tự chọn), TT58/2026 (DN siêu nhỏ, từ 01/7/2026); BCTC theo mẫu của chế độ áp dụng (TT99 đổi tên Bảng cân đối kế toán → Báo cáo tình hình tài chính); mẫu/schema là rule pack VN có phiên bản — theo RESEARCH §5.1 — chờ chuyên gia ký | Báo cáo/sổ tie-out với TB và GL; mẫu đúng version theo ngày hiệu lực; XML qua validator, không coi export là đã nộp |
| FIN-18 | S | Kết chuyển cuối kỳ xác định KQKD (911→421), chuyển LNCPP năm trước/năm nay khi sang năm | Kết chuyển có journal tham chiếu, chạy lại không tạo trùng; số dư 911 về 0 sau kết chuyển; chặn khi kỳ khóa |
| FIN-19 | S | Chi nhánh hạch toán phụ thuộc: sổ chi nhánh, 136/336, đối chiếu nội bộ, kê khai GTGT nơi chi nhánh khác tỉnh (rule pack VN) | 136/336 giữa trụ sở–chi nhánh khớp và loại trừ khi tổng hợp; sổ chi nhánh tách theo scope được cấp |
| FIN-20 | S | Quy đổi BCTC sang VND khi đơn vị tiền tệ kế toán là ngoại tệ (là quy đổi báo cáo/translation, không phải bút toán sổ; chênh lệch trình bày trong vốn chủ sở hữu; xem PM-122) | Tỷ giá quy đổi theo loại tài khoản/policy có phiên bản; BCTC quy đổi cân và đối chiếu được với bản gốc |
| FIN-21 | S | Dự phòng nợ phải thu khó đòi, giảm giá HTK, tổn thất đầu tư (theo pack VN; TT48/2019 effective_to 31/12/2026, rule 2027 chờ văn bản mới — theo RESEARCH §5.1 — chờ chuyên gia ký) | Trích lập/hoàn nhập có journal, cơ sở tính và phê duyệt; không vượt mức theo rule pack có hiệu lực |

## 12. AR — Công nợ phải thu

Role: AR accountant, credit controller, collector. P2.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| AR-01 | S | Customer invoice/open item, installment/due date | Tổng installment bằng invoice, due date đúng terms |
| AR-02 | S | Receipt, partial allocation và unapplied cash | Allocate không vượt open amount; retry không giảm nợ hai lần; chiết khấu thanh toán cho khách (Nợ 635/Có 131) xem PM-011 |
| AR-03 | S | Credit/debit note và invoice reference | Note vượt số được điều chỉnh bị chặn hoặc duyệt riêng |
| AR-04 | S | Aging/as-of, customer statement và drill-down | Payment sau ngày as-of không làm sai aging lịch sử |
| AR-05 | M | Collection/dunning, disputes và promise-to-pay | Invoice disputed được xử lý theo policy, không gửi nhắc sai |
| AR-06 | M | Credit limit/exposure và hold/release (hạn mức cơ bản đã tự chứa ở SAL-04 tier S; đây là quản trị nâng cao) | Exposure gồm open order/invoice theo policy, không cộng trùng |
| AR-07 | M | Write-off/provision và approval | Vượt ngưỡng phải duyệt; GL và aging reconcile sau write-off |
| AR-08 | E | Expected credit loss/model inputs nếu thuộc scope | Kết quả model có version, assumptions và accountant sign-off |

## 13. AP — Công nợ phải trả

Role: AP accountant, buyer, payment approver tách biệt. P2.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| AP-01 | S | Supplier invoice, tax, due schedule và source match; chủ duy nhất post hóa đơn NCC và mở công nợ (match/hold từ PUR-05) | Chặn invoice trùng supplier/reference theo policy; chiết khấu thanh toán được hưởng (Nợ 331/Có 515) xem PM-032 |
| AP-02 | S | Hold/release theo match exception/dispute | Invoice hold không vào payment run ngoài override được duyệt |
| AP-03 | S | Advance/prepayment và settlement với invoice | Apply không vượt tiền ứng hoặc outstanding |
| AP-04 | S | Supplier credit/debit note và return allocation | Công nợ/thuế khớp chứng từ mua trả lại |
| AP-05 | S | Aging/as-of và supplier statement reconciliation | Giao dịch sau cutoff không đổi aging kỳ trước |
| AP-06 | M | Payment proposal theo due date, discount và cash budget | Không trả hai lần invoice trong hai proposal đồng thời |
| AP-07 | M | Withholding/retention và chứng từ liên quan | Net/gross/withheld reconcile theo country pack |
| AP-08 | E | Supplier financing/payment factory integration | Trạng thái accepted/settled/failed phân biệt và đối soát được |
| AP-09 | S | Tạm ứng/hoàn ứng nhân viên (141), công tác phí, expense claim có duyệt | Hoàn ứng không vượt số đã tạm ứng ngoài chênh lệch được duyệt; claim trùng chứng từ bị chặn; người tạo không tự duyệt |
| AP-10 | S | Kiểm soát hóa đơn đầu vào: tải/đối chiếu với cổng cơ quan thuế, kiểm trạng thái MST người bán, điều kiện khấu trừ GTGT (thanh toán không dùng tiền mặt từ 5 triệu gồm thuế, cộng dồn các lần mua cùng người bán trong ngày — NĐ181/2025, TT69/2025 (chưa có nguồn chính thức); áp cả chi phí được trừ TNDN theo Luật 67/2025, NĐ320/2025; rule pack VN theo RESEARCH §5.1 — chờ chuyên gia ký) | Hóa đơn thiếu điều kiện khấu trừ bị chặn theo rule hợp lệ; review chỉ thay phân loại khi có evidence đáp ứng điều kiện, không override luật bằng lý do tự do; đối chiếu lưu nguồn/thời điểm |

## 14. CAS — Cash, bank và treasury

Role: cashier, treasury, bank reconciler, payment approver; SoD. P2; treasury nâng cao P4.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| CAS-01 | S | Cash/bank account, currency, signer và GL mapping | Đổi account/signer cần quyền, không làm đổi journal lịch sử |
| CAS-02 | S | Cash receipt/payment và chứng từ quỹ | Không chi vượt policy/period; tiền và GL cân bằng |
| CAS-03 | S | Transfer giữa cash/bank accounts có clearing | Hai đầu transfer reconcile, hỗ trợ phí/khác currency |
| CAS-04 | S | Bank statement import và duplicate detection | Import cùng statement hai lần không tạo bank line mới |
| CAS-05 | S | Auto/manual bank reconciliation và undo có audit | Matched amount không dùng lại, GL khác bank được báo |
| CAS-06 | M | Payment batch, maker/checker và file/API bank. Lát S1: xuất file thanh toán ngân hàng (export, không kết nối API ngân hàng) | Tạo batch không đồng nghĩa đã thanh toán; chỉ gửi theo quyền |
| CAS-07 | M | Payment status callbacks, retry và uncertain outcome | Timeout không tự gửi payment mới; query/reconcile bank trước |
| CAS-08 | E | Cash position/forecast theo company/currency | Phân biệt actual/forecast/available và watermark |
| CAS-09 | E | Treasury nâng cao: guarantees, FX exposure/hedging trong scope (vay cơ bản ở CAS-11) | Accrual và settlement khớp schedule/policy được duyệt |
| CAS-10 | T | Cash pooling/netting/payment factory theo luật địa phương | Mỗi pháp nhân có journal/tax/approval và đối soát riêng |
| CAS-11 | S | Vay ngân hàng cơ bản, lịch trả gốc/lãi, dồn tích lãi vay | Lịch gốc/lãi khớp hợp đồng; dồn tích và giải ngân/trả nợ có journal, chạy lại không ghi trùng |

## 15. TAX — Thuế và hóa đơn điện tử

Role: tax accountant, chief accountant, authorized signer. P2 theo quốc gia đầu; không suy luật từ tên field.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| TAX-01 | S | Tax code/rate/base/effective date và rounding | Invoice hai kỳ thuế dùng đúng rule theo ngày áp dụng |
| TAX-02 | S | VAT input/output facts và invoice reconciliation | Tax register tie-out với source invoice và GL |
| TAX-03 | S | E-invoice issue qua adapter/provider/certificate | Lưu request/status/identifier; retry không phát hành trùng |
| TAX-04 | S | Xử lý sai sót hóa đơn: không "hủy"; sai sót xử lý bằng điều chỉnh hoặc thay thế (NĐ254/2026, TT91/2026 (chưa có nguồn chính thức)), các lần sửa sau giữ cùng phương thức; HĐ máy tính tiền và tài sản phải đăng ký quyền sở hữu sai → bắt buộc thay thế (trừ trả hàng); sai tên/địa chỉ chỉ gửi Mẫu 04/SS-HĐĐT. Rule pack VN theo kỳ (NĐ70/2025: 01/6/2025–30/6/2026; NĐ254/2026 từ 01/7/2026) — theo RESEARCH §5.1 — chờ chuyên gia ký | Liên kết đầy đủ hóa đơn gốc, trạng thái và lý do; lần sửa sau không đổi phương thức |
| TAX-05 | S | Tax return working papers và export schema chính thức | Validator sandbox chấp nhận đúng version; không coi export là đã nộp |
| TAX-06 | S | Withholding, reverse charge/import tax khi applicable; thuế suất GTGT theo hiệu lực (Luật 48/2024 sửa bởi Luật 149/2025, 09/2026; NĐ181/2025; NQ204/2025 thuế suất 8% đến 31/12/2026 — theo RESEARCH §5.1 — chờ chuyên gia ký) | Golden cases được chuyên gia tax ký, không áp chung mọi nước |
| TAX-07 | E | Multi-jurisdiction registrations, rules và calendars | Tách tax registration/legal entity và ngày hiệu lực |
| TAX-08 | T | Country pack rollout, legal update và audit evidence | Regression theo version cũ/mới; không hồi tố trái chính sách |
| TAX-09 | S | TNDN tạm nộp/quyết toán, chi phí không được trừ (rule pack VN); thuế hoãn lại: tier M | Tờ khai/working paper tie-out với GL; chi phí không được trừ có mã lý do và truy được chứng từ |
| TAX-10 | S | Thuế nhà thầu (rule pack VN, cần chuyên gia xác minh) | Golden cases được chuyên gia tax ký; số thuế/net-gross khớp chứng từ thanh toán |
| TAX-11 | S | Quyết toán TNCN (Luật 109/2025, NĐ253/2026), chứng từ khấu trừ TNCN điện tử, ký số, gửi người nhận và cơ quan thuế trong ngày lập (NĐ254/2026 Điều 22–29); khấu trừ 10% thu nhập vãng lai từ 5 triệu/lần — theo RESEARCH §5.1 — chờ chuyên gia ký | Số khấu trừ khớp payroll/chi trả; chứng từ có số liên tục và không phát hành trùng khi retry |
| TAX-12 | S | Vòng đời HĐĐT VN: đăng ký sử dụng, ký hiệu/mẫu số, có mã/không mã CQT, bảng tổng hợp dữ liệu, thông báo sai sót, thời điểm lập, HĐĐT khởi tạo từ máy tính tiền (bắt buộc cho người bán trực tiếp đến người tiêu dùng theo danh mục ngành và hộ/cá nhân kinh doanh doanh thu > 1 tỷ/năm; không bắt buộc ký số); thêm trường hình thức thanh toán; XML theo QĐ1233/QĐ-CT (phiên bản thông điệp cấu hình theo hiệu lực, thay QĐ1450/QĐ1306); số hóa đơn liên tục không nhảy số theo ký hiệu. Owner số/ký/phát hành HĐĐT (SAL-06 chỉ yêu cầu, AR-01 ghi công nợ) | Không nhảy/trùng số theo ký hiệu; retry trả lại cùng số/mã; trạng thái CQT lưu đủ; rule có phiên bản theo hiệu lực (NĐ254/2026 + TT91/2026 từ 01/7/2026) — theo RESEARCH §5.1 — chờ chuyên gia ký |
| TAX-13 | E | Hồ sơ giao dịch liên kết / transfer pricing (NĐ255/2026 từ kỳ tính thuế 2026 (chưa có nguồn chính thức); NĐ132/2020 + NĐ20/2025 cho kỳ ≤ 2025 — theo RESEARCH §5.1 — chờ chuyên gia ký) | Hồ sơ truy được giao dịch ICO nguồn; số liệu khớp GL theo kỳ |

## 16. AST — Fixed assets và leases

Role: asset accountant, custodian, approver. P2 cơ bản; lease/complex books P4.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| AST-01 | S | Asset register, group, location, custodian và source | Asset truy được invoice/capitalization và company sở hữu |
| AST-02 | S | Capitalization từ AP/CIP và component split | Tổng capitalized không vượt chi phí hợp lệ được phân bổ |
| AST-03 | S | Depreciation method, useful life, residual và calendar | Schedule/golden cases đúng partial period và rounding |
| AST-04 | S | Depreciation posting có rerun/idempotency | Chạy lại kỳ không tạo journal khấu hao trùng |
| AST-05 | M | Transfer, count, impairment/revaluation và approval | Không sửa lịch sử cost; adjustment có journal/reference |
| AST-06 | S | Disposal/sale/scrap và gain/loss | Asset dừng depreciate đúng ngày; proceeds/NBV/GL khớp |
| AST-07 | E | Multi-book asset và tax/accounting difference | Schedule từng book độc lập, reconciliation rõ |
| AST-08 | E | Lease contract, liability/ROU và modification nếu applicable | Schedule/discount/rate và journal được accountant duyệt |
| AST-09 | S | Công cụ dụng cụ và chi phí chờ phân bổ (TK 242, tên theo TT99; TT133 gọi "Chi phí trả trước"; xem PM-074..077), theo dõi CCDC đang dùng | Lịch phân bổ khớp tổng; chạy lại kỳ không ghi trùng; CCDC truy được người/vị trí dùng |

## 17. BUD — Ngân sách và kiểm soát cam kết

Role: budget owner, department head, controller. P3.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| BUD-01 | M | Budget theo period/account/cost center/project | Tổng allocation khớp approved envelope |
| BUD-02 | M | Version, draft/submitted/approved và freeze | Approved version không sửa trực tiếp; revision có audit |
| BUD-03 | M | Budget check warning/hard-stop theo transaction | Hai request đồng thời không tiêu vượt hard limit |
| BUD-04 | M | Commitment/encumbrance từ PR/PO | Invoice/cancel giải phóng đúng, không đếm committed + actual hai lần |
| BUD-05 | M | Transfer/reallocation và approval | Không chuyển từ budget restricted ngoài authority |
| BUD-06 | M | Actual vs budget, variance và drill-down | Actual reconcile GL; forecast tách actual rõ |
| BUD-07 | E | Top-down/bottom-up group budget và currency (planning dùng engine EPM; BUD giữ kiểm soát cam kết) | Group rollup theo mapping/rate/version được chốt |
| BUD-08 | E | Rolling forecast và scenario (planning dùng engine EPM-01..04) | Scenario không thay approved budget hoặc journal thật |

## 18. CST — Costing và management accounting

Role: cost accountant, operations controller. P3; phụ thuộc FIN/INV/PRJ/MFG theo ngành.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| CST-01 | M | Cost center/profit center và effective hierarchy | Report kỳ cũ dùng đúng hierarchy snapshot |
| CST-02 | M | Cost elements, pools, drivers và rates | Driver thiếu/zero có exception rõ, không chia 0 |
| CST-03 | M | Standard cost rollup BOM/routing/overhead | Cycle BOM bị chặn; tổng cost truy được input/version |
| CST-04 | M | Actual cost theo job/order/project và WIP | Material/labor/overhead reconcile nguồn và GL |
| CST-05 | M | Allocation/apportionment có simulation và posting | Simulation không ghi sổ; rounding residual có policy |
| CST-06 | M | Variance price/usage/yield/labor/overhead | Tổng variance reconcile standard so với actual |
| CST-07 | E | Product/customer/channel profitability | Revenue/COGS/allocated cost có lineage, không cộng trùng |
| CST-08 | E | Period cost close, reopen và reprocessing | Backdated cost tạo adjustment versioned, không âm thầm sửa kỳ khóa |

## 19. PLN — Demand, supply planning và MRP

Role: demand planner, material planner, production planner. Vertical P3.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| PLN-01 | M | Demand forecast và sales/order demand | Phân biệt forecast và firm order; consumption không double demand |
| PLN-02 | M | Safety stock/reorder point/lead time theo site | Tính cả available, inbound và reservations đúng cutoff |
| PLN-03 | M | MPS/MRP explosion, netting và lot sizing | Golden BOM/lead time cho planned order đúng lượng/ngày |
| PLN-04 | M | Planned purchase/production/transfer proposals | Planner duyệt mới tạo order; retry không nhân order |
| PLN-05 | M | Pegging và shortage/exception messages | Truy từ shortage tới demand/source/BOM level |
| PLN-06 | E | Capacity planning và finite scheduling khi scope yêu cầu | Không lập lịch cùng resource vượt capacity/calendar đã cấu hình |
| PLN-07 | E | S&OP scenario, approval và consensus plan | Scenario không sửa live order trước publish có quyền |
| PLN-08 | T | Multi-echelon/network planning và constrained supply | Phân bổ shortage theo rule có giải thích; benchmark quy mô mạng |

## 20. MFG — Manufacturing

Role: engineer, planner, shop-floor operator, production/cost controller. Chỉ vertical P3+.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| MFG-01 | M | BOM/version/effective date và alternative material | Chặn cycle/invalid quantity; order giữ BOM snapshot |
| MFG-02 | M | Routing/operation/work center/calendar/capacity | Routing đổi không làm sửa work order đã released |
| MFG-03 | M | Production order, release, split và close | Không release thiếu master/approval; close kiểm tra WIP |
| MFG-04 | M | Material reservation/issue/return và backflush | Backflush retry không double consume; shortage có exception |
| MFG-05 | M | Labor/machine time, progress và downtime | Time trùng/overlap xử lý theo policy, cost trace được |
| MFG-06 | M | Finished goods, scrap/rework và yield | Quantity/material balance và WIP/FG posting reconcile |
| MFG-07 | M | Subcontract operation và material sent/returned | Hàng ở subcontractor được theo dõi quyền sở hữu và value |
| MFG-08 | E | Engineering change, approval và effectivity | ECN không áp sai batch/serial/order đã freeze |
| MFG-09 | E | Process/batch, co/by-products nếu vertical được chọn | Cost allocation và genealogy được domain owner duyệt |
| MFG-10 | T | MES/plant integration theo boundary ISA-95 | Out-of-order/replayed event không sinh sản lượng/consumption trùng |

## 21. QMS — Quality và truy xuất

Role: quality inspector/manager, warehouse, supplier quality. Vertical P3.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| QMS-01 | M | Inspection plan/specification/sampling có version | Lot dùng đúng spec có hiệu lực tại inspection |
| QMS-02 | M | Incoming/in-process/final inspection và results | Out-of-spec không tự release stock/order |
| QMS-03 | M | Quarantine/release/reject với quyền riêng | Stock hold bị chặn picking và production issue |
| QMS-04 | M | Nonconformance, disposition/rework/scrap | Quyết định trace tới lot, stock/cost movement và approver |
| QMS-05 | E | CAPA root cause, action, verification và overdue | Đóng CAPA cần evidence và verification role |
| QMS-06 | E | Supplier/customer complaint và quality score | Complaint truy tới receipt/shipment/inspection nguồn |
| QMS-07 | E | Certificate of analysis/conformance và test instrument | Report giữ spec/result snapshot, instrument còn calibration |
| QMS-08 | T | Recall/genealogy và compliance evidence ngành | Tìm đủ upstream/downstream lot trong test recall được định thời |

## 22. MNT — Maintenance/EAM

Role: maintenance planner/technician, asset owner, safety approver. P3 theo gói.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| MNT-01 | M | Equipment hierarchy, meter và criticality | Equipment gắn asset/site đúng company và không tạo cycle |
| MNT-02 | M | Service request/failure code và priority | Tạo work order giữ nguồn và không nhân khi retry |
| MNT-03 | M | Preventive maintenance theo lịch/meter | Scheduler không bỏ hoặc tạo đôi lần bảo dưỡng tới hạn |
| MNT-04 | M | Work order, assignment, spare/labor và downtime | Spare issue và labor cost reconcile order/GL |
| MNT-05 | M | Spare reservation/reorder và return | Không sử dụng part đã reserved cho công việc khác trái policy |
| MNT-06 | E | Permit-to-work/lockout checklist theo ngành | Không start công việc cần permit khi chưa được cấp |
| MNT-07 | E | Reliability KPI MTBF/MTTR và failure analysis | KPI định nghĩa rõ downtime/event exclusion, trace tới log |
| MNT-08 | T | Condition monitoring/predictive suggestion | Sensor/model không tự tạo lệnh nguy hiểm; cảnh báo có provenance |

## 23. HRM — Nhân sự và thời gian làm việc

Role: HR admin, manager, employee self-service; dữ liệu nhạy cảm có field policy. P3 theo gói.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| HRM-01 | M | Employee/person, employment và company assignment | Nhiều hợp đồng không nhân person; không lộ hồ sơ tenant khác |
| HRM-02 | M | Position/job/grade và org history có hiệu lực | Manager/reporting line kỳ trước tái dựng được |
| HRM-03 | M | Contract/onboarding/offboarding và checklist | Offboarding thu hồi quyền theo thời hạn policy |
| HRM-04 | M | Leave policy, accrual, request và approval | Concurrent leave không trừ balance hai lần hoặc vượt policy |
| HRM-05 | M | Shift/calendar/attendance và exception correction | Timezone/ca qua nửa đêm/DST được test |
| HRM-06 | M | Timesheet/overtime có approval và payroll/project mapping | Không đưa giờ chưa duyệt vào payroll/cost ngoài policy |
| HRM-07 | M | Employee self-service và document requests | Employee chỉ xem/sửa field được phép của mình |
| HRM-08 | E | Recruitment, offer và transfer theo workflow | Hồ sơ ứng viên có consent/retention; quyết định có người phụ trách |
| HRM-09 | E | Performance/learning/skills trong scope | Review confidential không lộ qua search/export/manager cũ |
| HRM-10 | T | Global assignment/workforce planning và local constraints | Dữ liệu nhân sự xuyên biên giới tuân policy/residency đã duyệt |

## 24. PAY — Payroll, benefit và statutory

Role: payroll processor, payroll approver, treasury; SoD. P3 theo quốc gia; không mặc định luật toàn cầu.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| PAY-01 | M | Pay elements/formula/effective date và contract inputs | Input đổi sau cutoff tạo revision có kiểm soát |
| PAY-02 | M | Payroll run, proration, overtime và rounding (tier S: chi phí lương ghi qua FIN-03 import bảng lương tổng hợp, xem PM-097) | Golden cases nghỉ/đổi lương/ca qua tháng được chuyên gia duyệt |
| PAY-03 | M | PIT/social insurance/benefits theo country pack | Rule có hiệu lực đúng kỳ, không hardcode rate vĩnh viễn |
| PAY-04 | M | Payslip, confidentiality và employee access | Manager không thấy lương ngoài scope; link payslip có expiry |
| PAY-05 | M | Review/approve/lock payroll và audit | Processor không tự approve; locked run không sửa trực tiếp |
| PAY-06 | M | Bank payout proposal và GL/cost allocation | Net pay + deductions + employer cost reconcile; chưa gửi bank tự động |
| PAY-07 | E | Retro/off-cycle adjustment và year-end reconciliation | Không sửa payslip gốc; delta truy được kỳ/nguyên nhân |
| PAY-08 | T | Multi-country payroll orchestration/provider integration | Mỗi nước có owner, rule version, sign-off và evidence riêng |
| PAY-09 | S | BHXH/BHYT/BHTN VN: báo tăng/giảm lao động, trần BHXH/BHYT = 20 × lương cơ sở có hiệu lực theo ngày (NĐ161/2026: 46,8 triệu trước 01/7/2026, 50,6 triệu từ 01/7/2026), trần BHTN = 20 × lương tối thiểu vùng (NĐ293/2025), tham số theo bảng hiệu lực không hardcode; KPCĐ, giảm trừ gia cảnh, xuất file cho cơ quan BHXH; hạch toán chi phí lương/BH tại S qua FIN-03 (PM-097..100; BHTN TT133 = 3385, TT99 = 3386); tỷ lệ đóng chi tiết chưa xác minh (rule pack VN có phiên bản, theo RESEARCH §5.1 — chờ chuyên gia ký) | S2 nhận dữ liệu người tham gia/kỳ/lương đóng/BH từ nguồn đã duyệt qua import tối thiểu có PII ACL, version và reconcile; không phụ thuộc payroll engine PAY-01..06 hay HRM đầy đủ ở M. Golden cases được chuyên gia duyệt; file khớp nguồn lương/BH, không tự tính lại payroll khi thiếu engine |

## 25. PRJ — Project accounting và quản lý dự án

Role: project manager, resource manager, project accountant. Vertical P3.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| PRJ-01 | M | Project/WBS, milestones, contract và company | WBS không cycle; cross-company cost phải có rule rõ |
| PRJ-02 | M | Project budget/baseline/change order | Thay baseline có approval, không che variance lịch sử |
| PRJ-03 | M | Resource capacity/booking và rate cards | Không overbook ngoài tolerance/override được duyệt |
| PRJ-04 | M | Timesheet/expense/material/subcontract cost capture | Nguồn ghi vào project và GL đúng một lần |
| PRJ-05 | M | T&M/fixed-price/milestone billing và retention | Một billable item không vào hai invoice active |
| PRJ-06 | E | WIP, revenue recognition và contract asset/liability | Schedule và adjustments khớp policy, không suy doanh thu từ invoice đơn thuần |
| PRJ-07 | E | Estimate-to-complete, margin và forecast | Actual reconcile GL; forecast có version/assumptions |
| PRJ-08 | E | Project close/reopen và unbilled/open commitments | Không close khi còn exception bắt buộc chưa xử lý |

## 26. SVC — Dịch vụ và field service

Role: service dispatcher/technician, contract manager, billing. Vertical P3.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| SVC-01 | M | Installed base, warranty và service entitlement | Equipment hết entitlement không tự được miễn phí ngoài policy |
| SVC-02 | M | Service ticket, severity, SLA và escalation | SLA tính theo calendar/timezone/paused state rõ ràng |
| SVC-03 | M | Service contract, recurring schedule và renewals | Renewal/retry không tạo trùng kỳ dịch vụ hoặc invoice |
| SVC-04 | M | Dispatch, skills, travel và appointment | Technician không nhận hai task xung đột ngoài override |
| SVC-05 | M | Mobile work log, parts/time, customer acceptance | Offline sync dùng version/idempotency, conflict có xử lý |
| SVC-06 | M | Service billing, warranty claim và third-party recovery | Phân biệt billable/warranty/internal cost và reconcile |
| SVC-07 | E | Spare depot/repair/RMA và serial history | Serial theo được gửi/nhận/sửa/thay thế và chủ sở hữu |
| SVC-08 | T | Partner service network và delegated access | Partner chỉ xem work order/field đã được chia sẻ |

## 27. RET — POS, retail và omnichannel

Role: cashier, store manager, retail accountant; chỉ vertical được chọn, P3+.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| RET-01 | M | Store/register/shift, opening float và permissions | Một register không có ca hoạt động xung đột |
| RET-02 | M | POS sale, promotion, tender/split payment | Tổng tender bằng amount due; không lưu dữ liệu thẻ nhạy cảm |
| RET-03 | M | Return/exchange/refund với source và limits | Không refund quá giá trị còn lại hoặc bỏ approval |
| RET-04 | M | Cash drawer reconciliation và shift close | Over/short có reason/approval và journal |
| RET-05 | M | Offline selling với quota và sync policy | Sync trùng không tạo hai sale; oversell risk được công bố |
| RET-06 | E | Omnichannel order, click-and-collect và stock reservation | Một order/channel không bị fulfill hai lần |
| RET-07 | E | Loyalty/gift card/voucher liability | Redemption đồng thời không tiêu vượt balance |
| RET-08 | T | Payment provider/fiscal device/country adapters (HĐĐT máy tính tiền VN ở TAX-12; RET-08 giữ adapter fiscal device nước ngoài) | Reconcile POS–provider–bank–GL; lỗi external không bị coi settled |

## 28. SCM — Logistics, fulfillment và supply network

Role: logistics planner, transport coordinator, trade specialist. Vertical P3/P4.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| SCM-01 | M | Shipment/load, carrier, route và dispatch | Shipment chỉ chứa hàng đủ điều kiện và đúng company |
| SCM-02 | M | Freight rate/charge và cost allocation | Quote/actual freight phân biệt, allocation reconcile nguồn |
| SCM-03 | M | Track/trace, ETA, proof of delivery và exceptions | Callback cũ không làm trạng thái giao hàng lùi sai |
| SCM-04 | M | Returns logistics và reverse shipment | Return khớp RMA/receipt và ownership stock |
| SCM-05 | E | 3PL/EDI/ASN integration và partner mapping | Message trùng/sai UOM bị dedup hoặc quarantine |
| SCM-06 | E | Import/export, incoterms, duty và documents | Thuế/cost/ownership theo policy được chuyên gia duyệt |
| SCM-07 | E | Supplier/customer portal với explicit sharing | Partner không xem price/stock/company ngoài contract |
| SCM-08 | T | Network fulfillment/allocation và disruption scenarios | Shortage allocation có priority, explainability và audit |

## 29. ICO — Intercompany

Role: accountants tại mỗi bên, group controller; P4.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| ICO-01 | E | Trading partner mapping giữa legal entities | Chặn pairing sai tenant/company hoặc partner inactive |
| ICO-02 | E | Intercompany SO/PO/invoice mirrored có link | Mỗi bên có chứng từ/legal state riêng, retry không nhân bản |
| ICO-03 | E | Intercompany stock transfer với ownership/tax | In-transit, receipt và COGS mỗi bên reconcile |
| ICO-04 | E | Intercompany service/recharge và transfer price | Method/effective policy lưu lại; không tự suy mức giá pháp lý |
| ICO-05 | E | Due-to/due-from, currency và FX | Balance counterpart khớp theo currency/cutoff hoặc có exception |
| ICO-06 | E | Matching/reconciliation và dispute workflow | Unmatched amount truy nguồn, owner và aging |
| ICO-07 | E | Netting/settlement proposal có approval | Netting không bỏ qua tax/legal/payment permissions của mỗi bên |
| ICO-08 | T | Cross-cell orchestration và recovery | Một bên đã posted, bên kia lỗi có pending/retry/adjustment rõ |

## 30. CON — Consolidation và group close

Role: consolidation accountant, group controller, group approver; P4/P7.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| CON-01 | E | Consolidation scope, ownership và effective dates | Cơ cấu đổi giữa kỳ áp đúng policy, tái dựng kỳ cũ được |
| CON-02 | E | Local-to-group chart/dimension mapping và package | Account unmapped/blocking exception ngăn package hoàn tất |
| CON-03 | E | Collect/validate financial packages và close calendar | Source version/watermark cố định, late changes tạo revision |
| CON-04 | E | FX translation, historical rates và CTA | Golden case cash/equity/P&L translate đúng policy |
| CON-05 | E | Eliminate intercompany balance/revenue/expense | Elimination có counterpart/source, rerun không double eliminate |
| CON-06 | E | Unrealized profit elimination trong stock/assets | Amount truy tới transaction và unwind đúng khi realization |
| CON-07 | E | Consolidation journals và approval book riêng | Không sửa local ledger để làm đẹp số hợp nhất |
| CON-08 | E | Consolidated BS/P&L/cash flow và NCI trong scope | Báo cáo tie-out tới package/elimination và tổng equity |
| CON-09 | T | Multi-level ownership, acquisitions/disposals và equity method | Golden cases được chuyên gia IFRS/local GAAP ký xác nhận |
| CON-10 | T | Group close lock, restatement và audit trail | As-published report giữ nguyên; restatement có version/reason |

## 31. EPM — Planning và quản trị hiệu quả tập đoàn

Role: FP&A analyst, budget owner, group finance; P4 theo gói.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| EPM-01 | E | Driver-based financial planning theo entity/scenario (EPM-01..04 owner planning; BUD owner kiểm soát cam kết) | Formula dependency cycle bị chặn; input/version rõ |
| EPM-02 | E | Integrated P&L/balance sheet/cash-flow forecast | Scenario balance sheet cân; cash roll-forward khớp |
| EPM-03 | E | Workforce/capex/revenue planning | Dữ liệu workforce restricted không lộ qua budget report |
| EPM-04 | E | Scenario, sensitivity và what-if simulation | Simulation không post journal hoặc đổi live budget |
| EPM-05 | E | Plan submissions, review và locking | Đơn vị chỉ sửa slice được cấp, lock ngăn overwrite |
| EPM-06 | E | Group rollup và FX/mapping | Không cộng trùng entity nhiều ownership path |
| EPM-07 | E | KPI/scorecard, target và commentary | Định nghĩa KPI và source/watermark hiển thị được |
| EPM-08 | T | Board/reporting pack và management narrative | Published version có snapshot, approval và access review |

## 32. GRC — Governance, risk và compliance

Role: risk owner, internal control, internal/external auditor; P4/P7.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| GRC-01 | E | Risk/control register, owner và assessment | Control map tới process/role/evidence, không chỉ text checklist |
| GRC-02 | E | SoD conflicts, mitigation và periodic review (dùng rule của IAM-06). Lát S1: ghi ngoại lệ CB (chủ rủi ro, hạn, lý do) + audit; báo cáo/review định kỳ giữ tier E | Exception có expiry/approver, tự báo khi hết hạn |
| GRC-03 | E | Control testing, evidence và remediation | Tester độc lập theo policy; evidence bất biến/tamper-evident |
| GRC-04 | E | Audit engagement, sampling, findings và follow-up | Auditor read-only theo company/time window và audit truy cập |
| GRC-05 | E | Policy attestation/training và deadline | Lưu version policy đã xác nhận, không thay bằng bản mới |
| GRC-06 | E | Privacy nâng cao: requests, consent/retention và legal hold (phần tối thiểu ở GRC-09; căn cứ Luật 91/2025 + NĐ356/2025) | Xóa PII theo quyền không phá lịch sử kế toán phải lưu |
| GRC-07 | T | Continuous controls/anomaly alerts | Alert có input/rule và false-positive workflow, không tự kết tội |
| GRC-08 | T | Compliance evidence mapping theo jurisdiction/framework | Báo cáo phân biệt self-assessment và chứng nhận độc lập |
| GRC-09 | S | Bảo vệ dữ liệu cá nhân tối thiểu cho mọi tenant: consent, yêu cầu của chủ thể dữ liệu, ghi nhận/thông báo vi phạm, DPA khi vendor là bên xử lý, hồ sơ đánh giá tác động (căn cứ Luật BVDLCN 91/2025 + NĐ356/2025 (chưa có nguồn chính thức), Luật An ninh mạng 116/2025 + NĐ333/2026 (chưa có nguồn chính thức); thay NĐ13/2023, NĐ53/2022 — theo RESEARCH §5.1 — chờ chuyên gia ký) | Yêu cầu chủ thể có SLA/trạng thái/audit; xóa PII không phá lịch sử kế toán phải lưu; vi phạm có timeline ghi nhận |

## 33. INT — API, integration và data migration

Role: integration admin, partner client, data migration owner. P1 tối thiểu; P5 đầy đủ.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| INT-01 | S | Import/export master/chứng từ có template và dry-run | Sai từng dòng được báo; cùng validation với UI |
| INT-02 | M | Versioned business API/OpenAPI và scoped credentials | Client không gọi action/company ngoài grants |
| INT-03 | M | Webhook ký, replay window, retries và delivery log | Duplicate/replayed/forged payload không tạo side effect sai |
| INT-04 | M | Outbox/inbox, event schema version và replay. Lát S1: transactional outbox + relay | Crash sau commit trước publish vẫn đưa event đúng một nghiệp vụ |
| INT-05 | M | Connector bank/e-invoice/e-commerce/HR qua adapter | Contract test sandbox; không ghi secret vào logs |
| INT-06 | E | EDI/UBL/Peppol/GS1 theo đối tác đã chọn | Schema và semantic validator đúng profile/version |
| INT-07 | E | CDC/data pipeline, checkpoint và error quarantine | Resume không mất/trùng row; lag/watermark được đo |
| INT-08 | E | Migration lớn: mapping, opening balances và lineage (cutover tối thiểu SME ở INT-11) | Count/hash/tổng tiền/tồn kho/source reference reconcile |
| INT-09 | E | Rehearsal/cutover/freeze và rollback plan cho migration lớn (tham chiếu INT-11) | Thực tập rollback trước go-live, chốt external side effects |
| INT-10 | T | Integration catalog, compatibility và partner certification | Breaking change có deprecation window và consumer contract tests |
| INT-11 | S | Import số dư đầu kỳ và cutover tối thiểu cho SME (GL, công nợ chi tiết, tồn kho, TSCĐ/CCDC), có reconcile count/tổng tiền | Tổng nợ/có đầu kỳ cân; chi tiết công nợ/tồn/TSCĐ khớp số dư GL; import lại không tạo trùng |

## 34. BIA — Reporting, BI và data governance

Role: business analyst, report designer, data steward; P2 operational, P5 analytical.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| BIA-01 | S | Operational reports/filter/as-of/drill-down | Scope và số liệu tie-out với source/ledger cùng cutoff |
| BIA-02 | S | Dashboard theo role với freshness indicator | Không hiển thị stale balance như real-time confirmed |
| BIA-03 | M | Report builder có semantic model và query budget | Không cho raw SQL vượt policy; chặn unbounded query |
| BIA-04 | M | Scheduled/async report, export và secure delivery | Quyền được kiểm tra lại lúc chạy và lúc tải file |
| BIA-05 | E | Warehouse/OLAP marts tách OLTP | ETL/CDC reconciliation phát hiện missing/duplicate/late event |
| BIA-06 | E | Metrics catalog/lineage/data quality | KPI khác định nghĩa không bị đặt cùng tên mà thiếu version |
| BIA-07 | E | Row/column security downstream và certified dataset | User không dùng BI để vượt quyền HR/finance/company |
| BIA-08 | T | Cross-cell governed analytics và residency | Dữ liệu restricted chỉ aggregate/share theo contract hợp lệ |

## 35. OPS — Vận hành nền tảng và độ tin cậy

Role: platform operator, SRE, security/on-call; quyền dữ liệu nghiệp vụ tách biệt. P1–P7.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| OPS-01 | S | CI/CD, environment, migration và rollback | Deploy lỗi rollback app an toàn, schema vẫn tương thích |
| OPS-02 | S | Metrics/logs/traces, health và alert ownership | Trace được một posting lỗi, không lộ secret/PII |
| OPS-03 | S | Backup/PITR/restore và encryption keys | Restore dataset kiểm chứng bằng balances/checksums thực |
| OPS-04 | S | Tenant quotas, rate limit và async backpressure | Tenant noisy không làm mất SLO các tenant khác theo profile |
| OPS-05 | M | Job scheduler, retry/DLQ và operator recovery. Lát S1: job runner nền (retry, lịch) | Re-run job có idempotency và audit, không cần sửa DB tay |
| OPS-06 | E | HA failover/fencing và DR runbook nâng cao; baseline HA ở tier S: HA đồng bộ multi-AZ tại VN (managed hoặc tự vận hành CloudNativePG theo ADR-005) synchronous standby + PITR để đạt SLO §4.1. Lát S1: HA đồng bộ multi-AZ + backup/PITR + DR khác vùng baseline theo SLO mọi tier | Kill primary/AZ/region theo scope đạt RPO/RTO đã chốt |
| OPS-07 | E | Cell provisioning, placement và tenant move | Không split-brain; routing switch có final reconcile |
| OPS-08 | S | Security scans/SBOM/patch/license inventory từ P1 | Không phát hành dependency có blocker chưa xử lý/duyệt |
| OPS-09 | T | Release rings/canary và backward compatibility | Mixed version app/consumer không làm mất hoặc diễn giải sai dữ liệu |
| OPS-10 | T | Capacity/cost planning, game day và support handover | Có evidence workload 1 tỷ rows, runbook và on-call thực tập |

## 36. EXT — Extension, automation và AI tùy chọn

Role: tenant configurator, approved developer, business reviewer; P3+ nếu được chọn. AI không phải điều kiện bắt buộc của ERP S/M/E/T.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| EXT-01 | M | Custom fields/type/validation, layouts và visibility | Không tạo field tùy ý vượt size/index budget hoặc lộ PII |
| EXT-02 | M | Rule/notification automation với scope và quota | Loop/retry không gây bão job hoặc side effect trùng |
| EXT-03 | E | Extension APIs/plugins có sandbox và version contract | Plugin không truy DB/secret ngoài grants, timeout được cô lập |
| EXT-04 | E | Package deployment, test và rollback theo tenant | Nâng package không fork core hoặc phá tenant khác |
| EXT-05 | M | OCR/extraction/assistant tạo draft có provenance (dùng engine OCR của DOC-05) | Người dùng kiểm tra số tiền/thuế trước approve/post |
| EXT-06 | E | Semantic search/Q&A trên dữ liệu được cấp quyền | Prompt injection không vượt ACL; câu trả lời dẫn nguồn đúng scope |
| EXT-07 | E | Forecast/anomaly suggestions có version/evaluation | Model không tự thanh toán, chốt lương hoặc quyết định HR nhạy cảm |
| EXT-08 | T | AI governance: provider residency, consent, audit, budget | Không truyền dữ liệu ngoài policy; có disable/fallback và đánh giá chất lượng |

## 37. UXD — Design system và trải nghiệm ERP

Role: design owner, frontend engineer, business user theo role/company. P1–P7; yêu cầu nền tảng áp dụng mọi module, không tạo một UI app riêng cho mỗi module. Specification chi tiết tại ERP-EXPERIENCE.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| UXD-01 | S | Design tokens, accessible primitives, typography/spacing/status thống nhất | Visual review đủ hover/focus/error/disabled, tiếng Việt và tiền lớn |
| UXD-02 | S | App shell/sidebar/company selector và navigation context | Đổi company không leak cache/draft/selection; context luôn rõ |
| UXD-03 | S | Role workspace, tasks/exceptions/KPI và drill-down | User đến đúng việc ưu tiên; không thấy dữ liệu/menu trái quyền |
| UXD-04 | S | Server-driven grid, keyboard, filters/sort/columns và density | 100-row profile mượt, focus đúng, totals/page/global phân biệt |
| UXD-05 | S | Document form/lines/totals/timeline và state-aware actions | Không nhầm lưu/duyệt/posted; lỗi giữ input và hướng dẫn sửa |
| UXD-06 | M | Command palette, shortcuts, recent/favorites | Exact code tìm đúng scope; shortcut không chặn accessibility/browser |
| UXD-07 | M | Saved/shared views và personal layouts có quyền | Shared view không chia dữ liệu/quyền ngoài grant; reset được |
| UXD-08 | S | Responsive/mobile task patterns, scan/approval theo scope | Dùng được ở 390/1024/1440px, không mất primary action |
| UXD-09 | S | Accessibility keyboard/focus/reader/contrast/zoom | Audit WCAG scope, manual tasks và automated checks ở verification release |
| UXD-10 | S | Loading/empty/offline/pending/conflict/error/recovery states | Không success giả khi timeout posting/payment; retry idempotent |
| UXD-11 | S | Route/code splitting, bounded DOM/cache/prefetch và UI telemetry | Đạt budget UX/CWV; report có device/network/cold-warm profile |
| UXD-12 | S | Guided onboarding/help và role-based usability review | Task completion target đạt; không có critical company/money error |

## 38. CFG — Cấu hình động và metadata có kiểm soát

Role: platform/tenant/company configurator, finance/security approver, user preferences; mỗi loại có quyền riêng. P1 nền tảng, mở rộng theo scope. FND-07/WFL/EXT dùng lại engine này, không viết ba hệ thống config trùng nhau.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| CFG-01 | S | Typed registry/key/schema/default/allowed scopes/guardrails | Unknown key/type/scope bị chặn; secret không nằm client bundle |
| CFG-02 | S | Deterministic inheritance platform/country/tenant/group/company/branch | Resolved value truy được nguồn; company không weaken mandatory control |
| CFG-03 | S | Schema/domain validation và explicit merge policy từng key | Conflict/array/type migration không bị deep-merge im lặng |
| CFG-04 | M | Dynamic form/field/layout metadata với stable IDs/index budget | Ẩn field không bypass validation/ACL; bỏ field có migration |
| CFG-05 | M | Rule engine owner: side-effect-free rule expressions trên allowlist | Không eval JS/SQL; có depth/time/resource limits |
| CFG-06 | M | Preview/diff/simulation và impact analysis | Chỉ xem scope được phép; preview không mutate posted/live data |
| CFG-07 | S | Approval/scheduled publish/effective date cho config nhạy cảm | Maker/checker đúng, race publish phát hiện bằng revision |
| CFG-08 | S | Revision/audit/rollback tạo version mới | Không sửa lịch sử hoặc hồi tố posted documents |
| CFG-09 | M | Feature flags/cohorts/kill switch và stable rollout | Assignment sticky; flag không cấp quyền/entitlement |
| CFG-10 | M | Propagation/outbox/cache version/last-known-valid policy | Revoke/security fail-closed khi cần; đo lag và không leak tenant |
| CFG-11 | S | Document/job/workflow policy snapshots và in-flight migration | Historical calculation tái dựng được; authorization vẫn là quyền hiện tại |
| CFG-12 | M | Import/export config package có validation/dry-run/diff | Export không secret/PII; apply đúng scope, không ghi đè im lặng |
| CFG-13 | S | Secret references/sensitive config/access audit | Không plaintext trong UI/log/export; rotation có version và owner |
| CFG-14 | E | Schema compatibility/country pack migration và drift detection | Mixed versions đúng contract; drift báo owner, rollback có kiểm soát |

## 39. WEB — Public website, nội dung và SEO

Role: marketing/content editor, reviewer/publisher, platform security; tenant publishing khi scope chọn. P1/P5 code, P7 verification. Đây là public surface của nền tảng, không mở ERP private cho search engine.

| ID | Tier | Chức năng và quy tắc tối thiểu | Nghiệm thu bổ sung |
|---|---|---|---|
| WEB-01 | S | Product/tier/module/industry public pages theo capability thật | HTML có nội dung, navigation/CTA rõ, không claims chưa chứng minh |
| WEB-02 | S | CMS/content revisions, review/publish/archive và protected preview | Unpublished/preview không index/cache public, rollback revision được |
| WEB-03 | S | Public SSR/SSG/ISR và bounded CDN caching | View-source có nội dung; private payload không vào public cache |
| WEB-04 | S | Unique title/description/semantic headings/OpenGraph | Metadata đúng page/locale, không lộ tên/tổng tiền chứng từ private |
| WEB-05 | S | Canonical/redirect/404/410 và query-parameter policy | Không soft-404/redirect loop/URL explosion/internal-search indexing |
| WEB-06 | S | Sitemap/robots/indexability và public-private route matrix | Sitemap chỉ canonical public; robots không dùng thay auth/noindex |
| WEB-07 | M | Multilingual URLs/hreflang và localization workflow | Reciprocal/self tags đúng, bản dịch không canonical sai ngôn ngữ |
| WEB-08 | S | Eligible structured data và validation | Không fake reviews/rating/certification hoặc hứa rich result |
| WEB-09 | S | Public CWV/image/font/bundle optimization và RUM | Đạt target hoặc công bố gap, tách mobile/desktop/field-lab |
| WEB-10 | S | Public docs/release notes/trust content và internal links | Docs không chứa secrets/private data, broken/deprecated routes có policy |
| WEB-11 | E | Tenant opt-in catalog/storefront/custom domain khi chọn | DNS ownership/TLS/host/cache isolation, không auto-publish master data |
| WEB-12 | S | SEO/analytics monitoring có consent và crawl audit | Không PII/token trong event/URL; không hứa thứ hạng hoặc index deadline |

## Quy tắc hoàn thành catalog

Một ID chỉ được đánh dấu DONE khi: scope/tier đã chọn, thiết kế nghiệp vụ được owner xác nhận khi cần, code + migration + policy + audit đầy đủ, nghiệm thu riêng và dùng chung pass, evidence có thể tái kiểm tra. Menu/mock/endpoint rỗng hoặc demo happy-path không là hoàn thành chức năng.

Module/ID mới phải có owner, dependency, minimum tier, gate, nghiệm thu và mapping nguồn nghiệp vụ; đánh giá ảnh hưởng catalog/architecture/verification cùng lúc. Vertical đặc thù như ngân hàng, bảo hiểm, dược, xây dựng chuyên sâu, dầu khí hoặc public sector cần discovery riêng, không được mặc nhiên tuyên bố đã bao phủ bởi catalog này.
