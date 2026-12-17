# ERP — yêu cầu bắt buộc và kế hoạch triển khai

## Primary goal

Xây dựng nền tảng ERP phục vụ nhiều tổ chức và nhiều công ty, từ doanh nghiệp nhỏ đến tập đoàn, với nghiệp vụ, dữ liệu và quyền truy cập nhất quán. Hệ thống mục tiêu hỗ trợ 1 triệu tài khoản và 1 tỷ bản ghi theo workload đã thống nhất, có bằng chứng về tính đúng, hiệu năng và khả năng phục hồi trước phát hành.

Phiên bản tài liệu: 1.4.1 — ngày 07/12/2026, Asia/Saigon. Trạng thái: **required specification cho agent; chưa có implementation hoặc benchmark ERP mới**. Đây là greenfield application plan trong repository Git đã khởi tạo. VErp tại `D:\Source` là nguồn tham khảo nghiệp vụ theo yêu cầu người dùng; không phải code của ứng dụng mới hoặc bằng chứng target đã được triển khai.

## 1. Cách đọc và hiệu lực yêu cầu

- **MUST**: yêu cầu bắt buộc trong phạm vi release được giao. **SHOULD**: mặc định thực hiện; bỏ qua phải có lý do và bằng chứng. **MAY**: tùy chọn, chỉ làm khi được đưa vào scope.
- Yêu cầu người dùng: nhiều công ty, các mức Small Business/Mid-market/Enterprise/Tier 1, 1 triệu người dùng, 1 tỷ data, nghiên cứu công nghệ hiện hành, chi tiết module/chức năng, chuẩn ERP, lưu Markdown để agent làm theo.
- Bổ sung trực tiếp: UI/UX đẹp, dễ dùng và tốc độ cao; SEO public web; cấu hình động; thuật toán phù hợp; code/database architecture dễ maintain. **MUST code xong toàn bộ scope của release được giao (S1 = P1 + lõi P2 + lát S1, S2 = phần tier S còn lại, M=P3, E=P4+P5, T=P6+P7 — định nghĩa ở §7) rồi mới chạy test tập trung**, không tự chia nhỏ hơn release để né trình tự này. Chi tiết SEQ trong blueprint có hiệu lực thay các chỉ dẫn timing test trước đây.
- Các số DAU, RPS, số tenant, SLA/SLO, timeline và stack dưới đây là **baseline thiết kế do plan đề xuất**. P0/P1 xác nhận bằng discovery/tài liệu và chốt input đo; runtime benchmark chỉ sau code complete của release theo SEQ (trừ spike kiến trúc thu nhỏ ở P0/đầu P1 làm evidence ADR). Không mô tả giả định như yêu cầu người dùng đã xác nhận hoặc số đo thực tế.
- Mọi MUST của chức năng chỉ trở thành điều kiện phát hành khi chức năng/module được chọn vào release. Một release Small Business không bị buộc triển khai toàn bộ Tier 1.
- Pháp luật tùy quốc gia, ngành, ngày hiệu lực. Chuẩn tham chiếu không tự tạo chứng nhận hoặc nghĩa vụ pháp lý. Không tuyên bố “đạt ISO/IFRS/Tier 1” chỉ vì dùng stack hoặc hoàn thành checklist.
- Bộ tài liệu dùng cùng nhau: [kiến trúc](ERP-ARCHITECTURE.md), [blueprint code/DB/API](ERP-IMPLEMENTATION-BLUEPRINT.md), [UI/UX–SEO–config](ERP-EXPERIENCE.md), [thuật toán](ERP-ALGORITHMS.md), [catalog chức năng](ERP-FUNCTION-CATALOG.md), [kiểm chứng](ERP-VERIFICATION.md), [nghiên cứu/nguồn](ERP-RESEARCH.md). Khi có xung đột, ưu tiên yêu cầu mới và ghi quyết định; không tùy ý chọn một tài liệu.
- Baseline nghiệp vụ đã chọn nằm tại [ERP-BUSINESS-PRACTICES](ERP-BUSINESS-PRACTICES.md): đối chiếu source VErp và tài liệu/case study công khai. Dùng cho thiết kế thông thường, không tự mở scope hoặc coi cách một doanh nghiệp vận hành là nghĩa vụ pháp lý chung.

**Cập nhật theo ủy quyền 07/12/2026:** lựa chọn thiết kế đã chốt tại [ERP-DECISIONS](ERP-DECISIONS.md), scope/workload trong [release manifest](release-manifest.json) và [workload manifest](workload-manifest.json). Các câu hỏi lựa chọn cũ tham chiếu quyết định này; evidence/legal/vendor/runtime chưa có vẫn pending, không tự pass G0/gate hoặc cấp quyền production. S1 là release bắt đầu; không đổi SEQ hay thu nhỏ scope.

## 2. Bốn mức sản phẩm

Danh sách tiếng Anh/Việt được ghép thành bốn mức; không phải bảy hệ thống độc lập. Cùng codebase và mô hình dữ liệu, mở năng lực theo entitlement, cấu hình và gói triển khai. “Tier 1” là phân khúc/năng lực triển khai ERP cấp tập đoàn, không có một tiêu chuẩn kỹ thuật duy nhất chứng nhận mọi sản phẩm Tier 1.

| Mức | Khách hàng điển hình | Năng lực tối thiểu | Đặc điểm triển khai |
|---|---|---|---|
| S — Small Business ERP / ERP doanh nghiệp nhỏ | Một hoặc vài pháp nhân, quy trình gọn | Finance, AR/AP, cash, tax bản địa, sales, purchase, stock, tài sản cơ bản, CRM cơ bản (CRM-01..04), báo cáo, phân quyền, import; nghiệp vụ VN: BCTC/sổ kế toán VN, CCDC, tạm ứng, HĐĐT, BHXH, privacy tối thiểu, số dư đầu kỳ/cutover | Shared SaaS; preset nghiệp vụ; onboarding nhanh; kiểm soát tenant/company đầy đủ |
| M — Mid-market ERP / ERP doanh nghiệp vừa | Nhiều phòng ban, kho, chi nhánh; sản xuất/dịch vụ | S + ngân sách/giá thành, WMS, sản xuất/MRP hoặc project/service, HR/payroll theo gói, API, workflow nhiều cấp | Cấu hình theo công ty, hạn mức/duyệt, tích hợp ngân hàng/e-invoice, BI |
| E — Enterprise ERP / ERP doanh nghiệp lớn, tập đoàn | Nhiều pháp nhân, quốc gia hoặc đơn vị vận hành | M + intercompany, consolidation, multi-GAAP (FIN-13), treasury, governance, advanced planning, SSO, localization nhiều nước | Cell hoặc database riêng khi cần; data residency; sandbox; lịch nâng cấp/DR theo hợp đồng |
| T — Tier 1 ERP | Tập đoàn toàn cầu, nghiệp vụ/ngành phức tạp | E + ownership nhiều tầng, nhiều kỳ/quốc gia, phân tách nhiệm vụ, vận hành đa vùng, ecosystem và triển khai cấp tập đoàn | Deployment stamps/cells; cô lập tải; DR có diễn tập; quản trị thay đổi và hỗ trợ toàn cầu |

Mức sản phẩm không được suy ra chỉ từ số nhân viên. Giới hạn user, company, dung lượng, thời gian lưu và API MUST là entitlement cấu hình; không hardcode vào nghiệp vụ và không dùng entitlement thay authorization.

## 3. Tenant, tập đoàn và công ty

**REQ-ORG-01.** Tenant là ranh giới khách hàng và bảo mật SaaS. Một tenant có một hoặc nhiều group; mỗi group chứa nhiều legal entity. Một group không được kéo dữ liệu tenant khác vào báo cáo chỉ vì có cùng chủ sở hữu.

**REQ-ORG-02.** Legal entity là pháp nhân; branch/site/plant/warehouse là đơn vị vận hành. Một tenant có thể chứa nhiều tập đoàn độc lập. Legal entity có mã số thuế, jurisdiction, functional currency, lịch tài chính và ledger riêng; branch hạch toán phụ thuộc phải khai báo rõ, không tự coi mọi branch là một pháp nhân.

**REQ-ORG-03.** Một user có thể được mời vào nhiều tenant/company. Mỗi request, job, event, export, file, cache entry và search document MUST có scope xác minh phía server. Membership tại tenant A không cho phép truy cập tenant B.

**REQ-ORG-04.** Dùng riêng `tenant_id`, `company_id`, `branch_id`, `ledger_id`, `fiscal_period_id`; không dùng một `organization_id` mơ hồ cho mọi ý nghĩa. Khóa/foreign key ràng buộc không tham chiếu chéo tenant/company sai quy tắc.

**REQ-ORG-05.** Dữ liệu dùng chung như party/item có tenant scope và company overrides có chủ đích. Dữ liệu HR nhạy cảm, ngân hàng, sổ kế toán MUST có quyền chuyên biệt. Group view được tổng hợp từ các company được cấp quyền.

**REQ-ORG-06.** Company A bán cho B là hai giao dịch pháp lý liên kết, không phải cập nhật một cột company. Chứng từ, thuế, tỷ giá, ghi nhận doanh thu/chi phí và xử lý lỗi của hai bên MUST độc lập nhưng đối soát được.

## 4. Baseline dung lượng và workload

“1 tỷ data” được chốt cho thiết kế theo ủy quyền là **1 tỷ bản ghi nghiệp vụ cộng dồn trên toàn hệ thống**, không phải 1 tỷ giao dịch/giây, mỗi bảng 1 tỷ dòng hay 1 tỷ file. “1 triệu người dùng” được diễn giải là tài khoản đăng ký trên toàn nền tảng. OQ-01 đã chọn tại ERP-DECISIONS; nếu evidence thực tế yêu cầu nghĩa khác, lập ADR/amend sizing và budget, không gọi target là benchmark.

| Tham số | Baseline đề xuất | Cách xác minh |
|---|---|---|
| Tổng tài khoản | 1.000.000 | Dataset cardinality thực; không giả định tất cả active |
| Tenant / legal entity | 10.000 / 20.000 | Dùng phân bố lệch, một số khách hàng rất lớn |
| DAU / user tương tác đồng thời | 200.000 / 50.000 | Lấy từ hệ thống legacy/khảo sát P0 trước pilot; telemetry pilot dùng hiệu chỉnh release sau |
| Đỉnh tương tác | 10.000 API request/s trong 60 phút | 50.000 active user, trung bình 1 request/5s; loại trừ CDN asset |
| Burst | 30.000 request/s trong 15 phút | Queue, admission control và degrade có kiểm soát |
| Request mix tại đỉnh | 90% read, 10% mutation | Không suy mutation = posting hoặc một DB write |
| Financial posting tại đỉnh | 100 journal/s là đỉnh ngắn (burst ≤ 5–10 phút, ≈ 30.000–60.000 journal/burst), trung bình 6 lines/journal | Khoảng 600 ledger lines/s trong burst; test riêng batch close |
| Tổng bản ghi | 1 tỷ, bao gồm header/line/movement/master; event/log/file tính riêng | Dataset builder công bố tỷ trọng; không nhân bản một dòng |
| Dữ liệu hot | Giả định 15–30%; còn lại vẫn cần truy vấn theo quyền | Theo retention pháp lý và truy cập thật; không xóa để test nhanh |
| Tenant lớn nhất | Profile stress chiếm 15% request | Dedicated cell/quotas; test noisy neighbor |

Không dùng peak posting kéo dài 24/7 hoặc 60 phút để suy diễn sản lượng bình thường (100 journal/s × 3.600 s = 360.000/giờ). Ví dụ giả định cần xác minh: 300.000 journal/ngày (gồm vài burst đỉnh ≤ 10 phút) × 6 lines = 1.800.000 ledger lines/ngày; 1 tỷ **tổng** dòng có thể đạt sớm hơn bởi stock, order và tax; audit/event/telemetry có budget riêng. P0 MUST chốt tốc độ tăng, tỷ trọng bảng và thời gian lưu.

Nếu yêu cầu là **1 triệu user đồng thời**, với cùng nhịp 5 giây sẽ là khoảng **200.000 request/s**, khác baseline 20 lần. Không được tuyên bố đáp ứng kịch bản đó bằng kết quả test 50.000 active user.

### 4.1 SLO mục tiêu — chưa phải cam kết đã đạt

| Luồng | Mục tiêu đề xuất, đo từ client/gateway theo profile chuẩn |
|---|---|
| CRUD/list có filter/index | p95 ≤ 300 ms; p99 ≤ 1 s, page ≤ 100 dòng |
| Lưu chứng từ nhỏ | p95 ≤ 700 ms; p99 ≤ 2 s, tối đa 100 lines |
| Ghi sổ chứng từ đơn | p95 ≤ 1 s; p99 ≤ 3 s, gồm commit durable trong cell |
| Dashboard operational | p95 ≤ 2 s; ghi rõ thời điểm dữ liệu |
| Consolidation/report lớn | Async job; có trạng thái, cancel và ETA theo loại; benchmark riêng |
| BI freshness | p95 lag ≤ 60 s, p99 ≤ 5 phút trong tải chuẩn; không dùng BI làm số dư authoritative |
| Availability S/M | 99,9%/tháng, định nghĩa trong hợp đồng sau P0 |
| Availability E/T | 99,95%/tháng cho tier được vận hành tương ứng; 99,99% chỉ sau đánh giá ngân sách/DR riêng |
| HA trong vùng | Mục tiêu RPO 0 cho commit đã acknowledged với synchronous durability; RTO ≤ 5 phút khi mất một AZ. Áp cho mọi tier, đạt bằng baseline HA ở tier S (OPS-06: HA đồng bộ multi-AZ tại VN — managed hoặc CloudNativePG — sync standby + PITR) |
| DR khác vùng | Mục tiêu RPO ≤ 5 phút, RTO ≤ 60 phút; diễn tập mới được công bố; áp cho mọi tier theo baseline HA ở tier S (OPS-06), nâng cấp theo hợp đồng |

MUST công bố percentile, số mẫu, error rate, thời gian chạy, network, cold/warm cache và dataset. Timeout, 429/503 và retry không được giấu khỏi báo cáo; availability đo cả dependency thiết yếu. Báo cáo đối soát tức thời đi qua ledger/read model có watermark bảo đảm, không đọc replica lag rồi hiển thị như dữ liệu mới nhất.

## 5. Phạm vi chức năng và cách chuyển thành task

[Catalog](ERP-FUNCTION-CATALOG.md) là danh mục yêu cầu theo ID, tier tối thiểu và nghiệm thu riêng. Các module ngành chỉ bắt buộc khi release chọn ngành đó; bán lẻ, sản xuất, dịch vụ không bắt buộc cùng triển khai cho mọi tenant.

Mỗi task triển khai MUST có: ID catalog; vai trò; trigger/precondition; main flow; lỗi/ngoại lệ; field/schema/precision; state machine; authorization tenant/company; audit; API/event contract; mapping kế toán nếu có; test; migration và rollback. Chỉ ghi “CRUD module” không đáp ứng yêu cầu này.

Mỗi release MUST có ma trận `ID → task → code → migration → test → evidence`. Chức năng chưa có thiết kế nghiệp vụ đủ rõ không được agent tự đặt quy tắc thuế/kế toán. Agent được tự quyết naming và triển khai thông thường trong baseline.

### 5.1 Chuẩn dùng chung cho mọi chức năng

- **REQ-BIZ-01**: quyền server-side và dữ liệu scope bắt buộc; export, search, report, background job áp dụng cùng policy.
- **REQ-BIZ-02**: mọi chứng từ có state machine; chặn chuyển trạng thái trái luật, sửa bản đã duyệt/posted theo policy.
- **REQ-BIZ-03**: thao tác thay đổi có audit actor, scope, timestamp UTC, reason, correlation và before/after phù hợp; che PII/secret.
- **REQ-BIZ-04**: transaction nghiệp vụ nhất quán; retry không tạo thêm thanh toán, journal, receipt, stock movement hoặc event ngoài ý muốn.
- **REQ-BIZ-05**: optimistic concurrency/version; báo conflict thay vì ghi đè thay đổi người khác. Stock allocation dùng cơ chế atomic phù hợp.
- **REQ-BIZ-06**: UI/CSV/import/API/job dùng chung validation; bulk xử lý có kết quả từng dòng, dry-run và cơ chế resume.
- **REQ-BIZ-07**: số tiền/số lượng/tỷ giá dùng decimal với precision, scale và rounding theo domain; không dùng float/double cho giá trị tiền. Không áp một scale cho mọi currency.
- **REQ-BIZ-08**: tài liệu/line liên kết end-to-end, drill-down báo cáo tới chứng từ nguồn; hỗ trợ correction/reversal thay xóa dấu vết.
- **REQ-BIZ-09**: localization version theo quốc gia và ngày hiệu lực; ERP private từ S1 MUST hỗ trợ đủ **Tiếng Việt (`vi`), 日本語 (`ja`), 繁體中文 — Đài Loan (`zh-TW`), 한국어 (`ko`), English (`en`)**, mặc định Tiếng Việt. Phạm vi dịch, locale/fallback, cấu hình và acceptance theo [ERP-EXPERIENCE §6.2](ERP-EXPERIENCE.md), [ERP-VERIFICATION X-15](ERP-VERIFICATION.md); áp dụng tiếp cho chức năng mới của mỗi release. Giữ timezone/IANA, Unicode, accessibility WCAG 2.2 AA cho luồng chính. Ngôn ngữ giao diện không thay country pack, functional currency hoặc luật kế toán/thuế của company; public multilingual URLs vẫn theo tier/release WEB-07.
- **REQ-BIZ-10**: giao dịch thật hoặc kết nối production ngoài hệ thống cần quyền riêng; approval workflow trong ERP không tự cấp quyền cho agent vận hành tài khoản ngoài.
- **REQ-BIZ-11**: dùng BP-01..14 và mapping nguồn L/B/C trong ERP-BUSINESS-PRACTICES làm mặc định cho chức năng thuộc scope; agent tự chuẩn bị state/field/permission/posting/acceptance có căn cứ, không yêu cầu người dùng tự định nghĩa lại nghiệp vụ đã có nguồn. Khác biệt ảnh hưởng kế toán/quyền/pháp lý phải có quyết định đúng owner; luật VN và dữ liệu đã posted không bị nới lỏng để giống source/vendor.

## 6. Chuẩn ERP và nghiệp vụ nền

Không có một ISO duy nhất định nghĩa đủ “ERP chuẩn”. MUST kết hợp quy trình, kiểm soát, mô hình dữ liệu và localization; xem nguồn/giới hạn trong [nghiên cứu](ERP-RESEARCH.md).

| Nhóm | Baseline áp dụng | Yêu cầu triển khai |
|---|---|---|
| Quy trình | APQC Process Classification Framework làm taxonomy tham chiếu; O2C, P2P, R2R, plan-to-produce, hire-to-retire, acquire-to-retire | Owner, trạng thái, chứng từ, kiểm soát, KPI và điểm ghi sổ cho mỗi flow |
| Kế toán | Double-entry; functional/presentation/transaction currency; subledger–GL; period controls | Ledger cân bằng, đối soát, immutable posting, adjustments có lý do |
| Báo cáo | IFRS/IAS và GAAP/local rules theo phạm vi pháp nhân | Chart mapping/multi-book; chuyên gia xác minh chính sách và disclosures |
| Việt Nam | VAS, chế độ kế toán áp dụng, thuế, hóa đơn điện tử, BHXH và bảo vệ dữ liệu hiện hành | Country pack có version/ngày hiệu lực; không hardcode một thông tư làm chuẩn vĩnh viễn |
| Kiểm soát | COSO; SoD; SOX chỉ khi doanh nghiệp thuộc phạm vi | Maker/checker; cấm tự duyệt, conflict matrix và exception có thời hạn |
| An toàn | ISO/IEC 27001; OWASP ASVS 5.0 và API Security Top 10 | Control mapping và test; ASVS L2 mặc định, L3 theo threat model cho phần rủi ro cao |
| Liên tục | ISO 22301 làm khung tham chiếu | BIA, backup, restore, DR và runbook có diễn tập |
| Chất lượng | ISO/IEC 25010:2023 làm taxonomy | Performance, reliability, security, maintainability có tiêu chí đo |
| Workflow | BPMN 2.0.2, DMN 1.5 khi cần khả năng trao đổi mô hình | Không cam kết Temporal tự chạy BPMN; chọn engine/adapter riêng nếu khách hàng cần import/export chuẩn |
| Identity | OIDC/OAuth 2.0 theo BCP hiện hành, SAML federation, SCIM 2.0 nếu enterprise provisioning | IdP quản lý đăng nhập; ứng dụng quản lý quyền nghiệp vụ |
| Hàng hóa/tích hợp | GS1 GTIN/GLN/SSCC, UBL 2.4/Peppol BIS theo đối tác, OpenAPI/AsyncAPI/CloudEvents theo version đã pin | Không ép hóa đơn VN dùng UBL; adapter local tuân thủ schema thực tế |
| Sản xuất | ISA-95/IEC 62264 khi tích hợp MES/plant | Ranh giới ERP/MES/SCADA rõ; ERP không điều khiển realtime thiết bị |

## 7. Các giai đoạn triển khai và gate

Thời gian dưới đây là ước lượng lập kế hoạch, có phần song song; không phải cộng tuần thành cam kết. Các phase là dependency order để code. Theo SEQ-01 (định nghĩa lại 07/12/2026, người dùng đồng ý), “phạm vi được giao” là một **release theo tier**: Release S1 = P1 + phần lõi P2 (mọi ID tier S trừ CRM, WEB, BIA và PAY-09) + **lát S1** của các ID tier khác, ghi trong catalog: OPS-06 (HA đồng bộ multi-AZ + backup/PITR + DR khác vùng baseline), IAM-06 (kiểm SoD lúc cấp + lúc giao dịch), IAM-04 (scope chi nhánh/kho/own), IAM-05 (mask field nhạy cảm), WFL-02 (duyệt theo ngưỡng N0/N1/N2), INT-04 (outbox + relay), OPS-05 (job runner), CAS-06 (xuất file thanh toán ngân hàng), WFL-04 (delegation có scope/hạn), MDM-08 (merge party), GRC-02 (ngoại lệ CB); manifest S1 (VER X-14, BLUEPRINT H1-08) MUST gồm lát S1 → gate G1, G2 (phần S1) + G6 ở quy mô target của S + checklist release G7 → pilot S1. Release S2 = phần tier S còn lại (CRM-01..04, WEB tier S, BIA tier S, PAY-09) → G2 phần còn lại + regression G1–G2 + checklist G7. Lý do tách: rút ngắn thời gian tới pilot và giảm khối lượng test dồn một lần; S1 đủ cho SME thay phần mềm kế toán/mua bán/kho. Release M = P3 → G3 (+ regression G1–G2, G6 quy mô M). Release E = P4+P5 → G4, G5. Release T = P6+P7 → G6 đầy đủ, G7 đầy đủ. MUST code xong toàn bộ release rồi mới chạy verification tập trung → gate → pilot; không tự chia nhỏ hơn release. P7 là verification của release T. G0/design/contract review thực hiện trước; gate của release pending trong coding và được đánh giá ở verification của release đó. Ngoại lệ trước code complete: (i) spike/POC kiến trúc ở P0/đầu P1, code bỏ đi trong `spikes/`, quy mô thu nhỏ, chỉ evidence ADR-002/003/004/005/007/016, không thay gate; (ii) usability formative trên wireframe/prototype ở G0; (iii) static checks trong CI: build/format/lint/type-check, SAST/SCA/secret scan/SBOM/license. Contract tests chạy ở verification release; trước merge tích hợp chỉ cần compatibility evidence. Chưa đạt gate không được pilot/cutover production. Không tự coi build thành công là test pass.

### P0 — Documentation discovery và chốt nghiệp vụ, 4–6 tuần

**Quy ước scope/gate dùng chung cho §7.** Danh sách lát S1 chuẩn lấy từ các dòng có nhãn `Lát S1` trong catalog: IAM-04/05/06, MDM-08, WFL-02/04, CAS-06, GRC-02, INT-04, OPS-05/06 (11 ID tại v1.3.1). Lát OPS-06 gồm HA/PITR **và DR khác vùng baseline**, theo SLO mọi tier đã nêu ở §4.1; phần nâng cao giữ tier E. Release S1 vẫn phải có các báo cáo FIN/TAX/AR/AP/kho và workspace UXD trong scope; hoãn BIA không cho phép bỏ báo cáo tài chính cốt lõi. PAY-09 ở S2 dùng input lương/BH đã duyệt từ import khi payroll engine M chưa có.

Mọi release S1/S2/M/E/T có G6 theo manifest tải đã duyệt và checklist G7, đồng thời regression các gate/capability đã phát hành bị ảnh hưởng (VERIFICATION §6.2/§8). Cụ thể E còn cần regression G1–G3; S2 cần đánh giá tác động tải/HA/DR chứ không chỉ SEO. Không yêu cầu mọi release sớm chạy full-scale T, cũng không cho phép bỏ recovery/financial-load bắt buộc bằng cách ghi gap. Bằng chứng cũ chỉ tái dùng khi build/input/môi trường liên quan không đổi và có impact review. Code S2 trong lúc verification S1 phải ở nhánh/build/migration manifest tách biệt; fixes S1 được tích hợp và kiểm lại phần ảnh hưởng, không làm build S1 đang kiểm chứng thay đổi ngầm.

**How this serves the primary goal:** Xác định đúng doanh nghiệp, dữ liệu và mức dịch vụ cần phục vụ trước khi đầu tư triển khai.

Đọc nguồn trong ERP-RESEARCH, khảo sát owner tài chính/vận hành/IT; lập capability map theo ID catalog, user journey và country matrix. Chốt registered/concurrent, data nghĩa gì, retention, cloud/on-prem, ngành, quốc gia, ngân sách, migration và gói đầu tiên. Dựng process map O2C/P2P/R2R cùng chart of accounts mẫu và posting matrix được kế toán duyệt. Phase 0 research ban đầu đã có trong bộ tài liệu; discovery với khách hàng thực vẫn chưa thực hiện.

Đầu ra: requirements đã review, glossary, domain/context map, country pack scope, sizing sheet; các ADR đã chọn tại ERP-DECISIONS, technical evidence cần thu ở G0 (**danh sách áp dụng chuẩn**, file khác tham chiếu mục này): ADR-001..007, ADR-009, ADR-010, ADR-011, ADR-013, ADR-014, ADR-015 và ADR-016 (Identity provider) — evidence spike còn pending, chỉ chạy theo ngoại lệ SEQ-01; ADR-007 chốt partition/unique/FK cho release đầu, cell/sharding nâng cao vẫn theo release sau; ADR-005 đã chọn FPT Cloud/PG18 CloudNativePG tại VN theo ERP-DECISIONS, code vẫn MUST tương thích PG17 và PG18, production pin major đã chọn; posting matrix ([ERP-POSTING-MATRIX.md](ERP-POSTING-MATRIX.md), baseline thiết kế agent đã chọn; chuyên môn xác minh trước statutory activation/phát hành) + permission theo action ([ERP-PERMISSION-MATRIX.md](ERP-PERMISSION-MATRIX.md), baseline thiết kế đã chọn; security review/deny tests vẫn bắt buộc) cho ID tier S **và mọi lát S1**; ma trận residency dữ liệu (loại dữ liệu × vị trí lưu) theo thiết kế all-VN, pháp chế xác minh trước dùng dữ liệu production; legal register VN đã có owner; usability formative trên prototype. **Gate G0:** lựa chọn thiết kế theo ERP-DECISIONS đã được agent chốt; gate còn cần technical threat-model/spike/prototype evidence thật, không được tự ghi pass. Các câu yêu cầu chuyên gia duyệt trước coding ở bản cũ áp dụng thành professional statutory verification trước activation/phát hành theo §12, không thay bằng chữ ký agent. ADR cho chức năng tương lai phải ghi rõ giới hạn chưa triển khai; không yêu cầu hoàn tất thiết kế runtime của release sau. Không mặc định IFRS thay local GAAP. Checklist đầu vào và trạng thái thực ở §12.

### P1 — Foundation và walking skeleton, 6–10 tuần

**How this serves the primary goal:** Đảm bảo mọi công ty dùng hệ thống với đúng quyền và khả năng truy vết ngay từ tính năng đầu tiên.

Triển khai FND/IAM/MDM/WFL/DOC và OPS tối thiểu: tenant/company, identity, RBAC/ABAC, audit, migration, CI/CD, observability, backup. Làm lát cắt sales order → inventory → GL mẫu bằng dữ liệu synthetic. Đọc [kiến trúc §§1–8](ERP-ARCHITECTURE.md) và sources T01–T10 trước chọn API/framework; pin compatibility matrix. Không build mọi service một lúc.

Đầu ra coding: nền tảng, design system, config registry và scripts/fixtures cho tenant escape/idempotency/restore, chưa chạy tests tập trung (chỉ static checks và spike ngoại lệ SEQ-01). **Gate G1 đánh giá ở verification release S1:** không có lỗ hổng isolation nghiêm trọng; round-trip UI/API/DB/audit chạy; posting cân bằng, rollback đúng, shell/keyboard/a11y/config isolation đạt.

### P2 — Small Business ERP hoàn chỉnh, 12–20 tuần

**How this serves the primary goal:** Doanh nghiệp nhỏ thực hiện được một chu kỳ bán–mua–kho–kế toán–khóa sổ thực tế.

Triển khai capability tier S trong catalog theo hai release: **S1** gồm mọi ID tier S trừ CRM, WEB, BIA và PAY-09 + lát S1 (§7), có INT-11 (số dư đầu kỳ/cutover SME), country pack đầu tiên, import dữ liệu đầu kỳ và báo cáo. UAT-02a (P2P không budget) và UAT-09a (vòng đời TSCĐ không chuyển tài sản) thuộc G2 của S1; UAT-02 đầy đủ (budget) và UAT-09 đầy đủ (chuyển tài sản) thuộc G3. Ưu tiên FIN/AR/AP/CAS trước hoặc cùng SAL/PUR/INV để tránh chứng từ không có posting model. Đọc posting invariants và use cases trong ERP-VERIFICATION. Chuẩn bị e-invoice/bank adapter và sandbox; chỉ chạy xác minh tích hợp ở verification release S1. **S2** gồm CRM-01..04, mọi ID WEB tier S (hiện WEB-01..06, 08, 09, 10, 12), BIA tier S và PAY-09 (BHXH dùng dữ liệu lương được duyệt/import; payroll engine vẫn ở M); code sau khi S1 code complete, có thể song song với verification S1.

Đầu ra coding: Small Business ERP đầy đủ cùng kế hoạch/dataset pilot 3–5 doanh nghiệp; chưa mở production pilot. **Gate G2 (phần S1, gồm UAT-02a/09a, ở verification release S1 cùng G1, G6 quy mô S và checklist G7; phần CRM/WEB/BIA/PAY-09 ở verification release S2):** O2C/P2P/R2R, trial balance, GL-subledger, stock–GL, tax và UX task completion pass; sau test đạt mới pilot hai kỳ mô phỏng và kỳ đóng thực được cho phép. Không bypass period/approval.

### P3 — Mid-market theo ngành ưu tiên, 12–24 tuần

**How this serves the primary goal:** Doanh nghiệp vừa quản lý được kho, sản xuất hoặc dự án với chi phí và kiểm soát liên phòng ban.

Chọn manufacturing làm vertical mẫu đầu, cùng distribution/WMS; manifest roadmap giữ đủ mọi ID tier M, module optional theo entitlement tenant, PRJ/SVC/RET vẫn thuộc release M tương ứng thay vì bị bỏ; triển khai WMS/CST/BUD/PLN/MFG/QMS/MNT hoặc PRJ/SVC theo scope. HR/PAY triển khai khi có owner/payroll localization. Vertical bán lẻ RET (RET-01..05 tier M: POS, ca, return, offline) và SCM (SCM-01..04 tier M: shipment, freight, track/trace, reverse logistics) có thể chọn làm vertical đầu ở P3 theo ngành pilot; RET-06..07 và SCM-05..07 (tier E) thuộc P4, RET-08/SCM-08 (tier T) thuộc P6/P7. Thực hiện capability tier M của module đã chọn; không bắt mọi khách hàng mua mọi vertical.

Đầu ra coding: quy trình ngành end-to-end, planning/costing/connector versioned và fixtures. **Gate G3 ở verification release M (kèm regression G1–G2, G6 quy mô M):** cost rollup, yield/variance, traceability hoặc project margin khớp dataset chuẩn; benchmark workflow thực, không chỉ CRUD.

### P4 — Enterprise finance và tập đoàn, 16–28 tuần

**How this serves the primary goal:** Các pháp nhân và tập đoàn vận hành liên công ty, khóa sổ và hợp nhất có kiểm soát.

Triển khai ICO/CON/EPM/GRC, treasury nâng cao, multi-book, country pack bổ sung; SSO/SCIM và dedicated database/cell. Đọc IAS/IFRS source liên quan cùng policy được chuyên gia chốt; chuẩn bị fixtures ownership/FX/eliminations/NCI/cơ cấu để chạy ở verification release E. Không ghép số dư nhiều công ty rồi gọi là hợp nhất.

Đầu ra: group close pack, intercompany reconciliation, audit/control matrix. **Gate G4 (release E):** bảng cân đối hợp nhất, P&L, cash flow/disclosures trong scope đối soát tới ledger; dữ liệu restricted company không lọt vào group view trái quyền.

### P5 — Tích hợp, dữ liệu phân tích và di trú, 8–16 tuần

**How this serves the primary goal:** Người dùng và đối tác khai thác dữ liệu đúng, cập nhật và có đường chuyển dữ liệu từ hệ thống cũ.

Triển khai INT/BI và migration toolkit, async reports/search/CDC khi có nhu cầu; chuẩn bị rehearsal toàn bộ lịch sử được chọn để chạy ở verification release E. Tách OLAP khỏi OLTP. Nâng transport từ outbox worker lên Kafka khi ordering/replay/throughput thực sự yêu cầu; áp dụng source T07, không giả định exactly-once xuyên bank/DB. Code phần WEB nâng cao (ngoài WEB tier S đã làm ở P2), route matrix và cache boundary.

Đầu ra: API catalog, data contracts, lineage, read-model watermark, migration rehearsal và rollback. **Gate G5 (release E):** reconcile nguồn–đích theo count/hash/tổng tiền/số lượng; replay không nhân giao dịch; lag và quyền downstream có bằng chứng.

### P6 — Performance, cell và resilience, 10–18 tuần

**How this serves the primary goal:** Hệ thống chịu được quy mô mục tiêu mà vẫn giữ đúng số dư và cô lập khách hàng.

Code capacity/optimization/cell/routing/quotas/HA/DR trong scope và chuẩn bị scripts/dataset 1 tỷ records, 1 triệu accounts cùng workload §4. SQL/index/partition có design budget trước; EXPLAIN/benchmark/AZ/region/PITR/tenant-move/noisy-neighbor checks chỉ chạy ở verification release T (spike P0 thu nhỏ theo SEQ-01 là ngoại lệ). Citus cần compatibility/transaction design rõ, không chọn chỉ vì số dòng.

Đầu ra coding: sizing model, dashboards, scripts/fixtures/runbooks. **Gate G6 (đầy đủ ở release T; quy mô target của S/M đã kiểm ở release tương ứng):** có soak/chaos/DR/load evidence đạt workload/SLO đã phê duyệt hoặc ghi rõ gap; không công bố “1 triệu concurrent” từ test account count.

### P7 — Tier 1 và kiểm chứng release T, 12–24 tuần cho lần đầu

**How this serves the primary goal:** Tập đoàn có thể triển khai và vận hành ổn định trên các quốc gia, đơn vị và đợt nâng cấp của mình.

Hoàn tất code mọi capability còn lại của release T, gồm tier T được chọn, governance, multi-region residency/DR, extension, localization và support. Audit code complete theo blueprint. **Chỉ sau mốc này** chạy verification release T: unit/integration/contract/E2E/UI/a11y/SEO/usability/performance/security/migration/replay/close/disaster/upgrade và đánh giá G6, G7 đầy đủ (G1–G5 đã đạt ở release S/M/E tương ứng, chạy regression). Sửa failure, chạy lại checks bị ảnh hưởng; không cắt bỏ correctness để báo pass.

Đầu ra: release dossier, UAT ký bởi owner, operations runbook, đào tạo và cutover rehearsal. **Gate G7:** không còn lỗi Sev1/Sev2 mở (Sev1: mất/sai dữ liệu tài chính, rò rỉ tenant, ngừng dịch vụ toàn bộ; Sev2: chức năng lõi hỏng không có workaround; Sev3: lỗi có workaround; Sev4: cosmetic — chi tiết ERP-VERIFICATION), kiểm soát tài chính và isolation pass, SLA/country pack/support scope được chốt; rollout canary có rollback. Công bố Tier 1 phải mô tả năng lực đã có và phạm vi triển khai thực tế.

## 8. Nhân sự, thời gian và chi phí cần lập

Ước lượng theo sản phẩm mới, không phải chỉ customize ERP có sẵn:

| Mốc | Cửa sổ tham khảo từ kickoff | Năng lực đội ngũ tham khảo |
|---|---|---|
| S1 pilot kế toán/thuế/mua bán/kho VN (sau verification release S1) | 10–13 tháng | 15–20 người core + kế toán, tax, security và domain owner tham gia |
| S2 bổ sung CRM/website/BI cơ bản/BHXH (sau verification release S2) | 13–16 tháng | Cùng đội S1, thêm frontend/SEO |
| M có một vertical đủ sâu | 16–22 tháng | 20–35 người, bao gồm QA automation, DBA/SRE, BA và triển khai |
| E nhiều công ty/quốc gia trong scope | 18–30 tháng | 35–60 người, đội localization, data migration và integration |
| T trong phạm vi tập đoàn đầu tiên | 30–48+ tháng | Tùy ngành/quốc gia/di trú; cần program và đội vận hành lâu dài |

Milestone kỹ thuật: bắt đầu trên .NET 10 LTS; nâng lên LTS kế tiếp (.NET 12, dự kiến phát hành 11/2027 — cần xác minh) là **việc bảo trì runtime riêng, tách khỏi release M và không phụ thuộc M code complete**: nâng trên nhánh release đã phát hành, verification riêng (toàn bộ regression + perf baseline + security), hạn chót production 05/2028 (≥6 tháng trước EOL .NET 10 LTS 14/11/2028 theo .erp-research/dotnet.txt); chi tiết BLUEPRINT §10. Không cộng số nhân sự các hàng. P0 MUST lập RACI và funding theo release. Chi phí MUST gồm engineering, QA/domain/legal, cloud HA/DR, observability, backup/WAL, egress, connector/e-invoice, IdP, licenses, support và migration. Đã chọn hạ tầng tại VN nhưng chưa có provider, topology hợp đồng, báo giá và benchmark nên không đưa con số tiền “tối ưu” giả định.

## 9. Quyết định thiết kế đã chọn — OQ-01..11

| ID | Cần chốt | Mặc định lập plan | Gate chót |
|---|---|---|---|
| OQ-01 | Người dùng đăng ký hay concurrent; data là gì | 1 triệu registered accounts, 1 tỷ business rows toàn nền tảng; concurrent/peak đúng REQUIREMENTS §4, chi tiết target từng release trong workload manifest; không 1 triệu concurrent | G0 |
| OQ-02 | Ngành và 1–2 customer pilot đầu | S1 trade/distribution VN; ba fixture tenants ở §1, đề xuất 3–5 doanh nghiệp pilot sau gate. Chưa tuyển/chứng minh pilot thật không là lý do bắt người dùng định nghĩa lại luồng chuẩn | G0 |
| OQ-03 | Quốc gia, GAAP, tax/payroll/e-invoice | VN đầu tiên, VND/calendar-year mặc định; foreign functional currency/regime selection vẫn support đúng ID. IFRS/consolidation/multi-country theo tier E/T | G0 |
| OQ-04 | SaaS, private cloud hay on-prem; residency | SaaS FPT HN + DR HCM, mọi data classes kể cả IdP/telemetry/backups nằm vùng VN được phép; geo labels là logic, không bịa mã region API vendor | G0 |
| OQ-05 | Kỹ năng đội ngũ, ngân sách, build hay buy | Giữ build/.NET và shared architecture; không mở lại Java/SQL Server/Angular. Budget §3 là planning cap, không khoản chi được phê duyệt | G0 cho lựa chọn thiết kế |
| OQ-06 | Retention, tốc độ tăng, attachments | Retention §3, growth T baseline 300.000 journal/ngày ×6 lines cùng table distribution VERIFICATION; tenant hot 15%, hot data 20% baseline. Đo bytes/index/WAL/growth ở verification, không suy từ row count ra disk cố định | G0 |
| OQ-07 | SLA, RPO/RTO, giờ bảo trì | S/M availability 99,9%, E/T 99,95%; HA RPO0/RTO5m, region DR RPO5m/RTO60m; planned maintenance nhật chủ nhật 00:00–02:00 Asia/Ho_Chi_Minh, vẫn công bố tác động availability thực và chỉ thao tác khi được phép | G0 cho pilot; G6 cho scale |
| OQ-08 | Cross-tenant business/group và tenant takeover | Không share cross-tenant mặc định; federation ADR-014 có sharing contract/minimal package, takeover/offboard cần identity/ownership proof và audit | Trước chức năng liên quan; ADR-014 chốt tại G0 |
| OQ-09 | Multi-GAAP, ownership, FX, ngành đặc thù | E: primary local ledger + adjustment ledger IFRS, functional/presentation rates theo account policy, effective ownership và approved consolidation packages; framework thuật toán hiện có, legal/accounting conformance vẫn phải kiểm | G4 |
| OQ-10 | Integration partner và quyền kết nối thật | Provider/adapter theo ADR-009; bank file S1, API M. Credentials/cert/provider contract là external evidence, không placeholder token hoặc mock-only thay adapter hoàn chỉnh | Trước G2/G5 tương ứng |
| OQ-11 | Chế độ kế toán áp dụng: ba chế độ — TT 99/2025 (thay TT 200, từ 01/01/2026), TT 133/2016 (DNNVV tự chọn), TT 58/2026 (DN siêu nhỏ, thay TT 132/2018, từ 01/7/2026) — theo RESEARCH §5.1 — chờ chuyên gia ký | Ba regime profile vẫn giữ S1, mặc định TT99. TT58 design và fixtures đã có, numeric accounts/mẫu pháp lý còn `legal_binding_pending` do chưa lấy được nguồn gốc; không bỏ scope hoặc gọi placeholder là statutory conformance | G0 |

## 10. Cách quản trị thay đổi tài liệu

MUST ghi changelog khi đổi requirement, catalog ID, tier, posting rule, SLO hoặc ADR. Giữ ID ổn định; không tái sử dụng ID bị bỏ cho chức năng khác. Chức năng bỏ phải đánh dấu deprecated và giải thích migration. Agent sửa code MUST cập nhật phần tài liệu bị thay đổi trong cùng task; kết luận test phải dẫn evidence thực.

### Changelog

| Ngày | Phiên bản | Thay đổi |
|---|---|---|
| 07/12/2026 | 1.0 | Baseline greenfield, bốn tier, nhiều tenant/company, workload giả định, catalog và gate cho agent |
| 07/12/2026 | 1.2 | Blueprint code/DB/API, UI/UX–SEO–dynamic config, thuật toán, 39 module/360 capability; code toàn bộ scope trước test tập trung |
| 07/12/2026 | 1.3 | Rà soát toàn bộ plan: định nghĩa lại SEQ theo release (người dùng đồng ý); bổ sung 18 capability VN (378 tổng); sửa tier S cho FX/privacy/HĐĐT/SBOM/HA; sửa numbering, idempotency, khóa kỳ, rounding; ADR-014; legal register ứng viên; gate có exit criteria; agent/test harness H1–H3 (BLUEPRINT §8.1, X-17); thêm ERP-POSTING-MATRIX.md và ERP-PERMISSION-MATRIX.md (draft AI, đầu ra G0, chờ kế toán trưởng/owner bảo mật duyệt). Đợt sửa review: lock order thống nhất theo ARCH-TXN-05 (counter cuối); S1 gồm lát S1 (OPS-06, IAM-04/05/06, WFL-02/04, INT-04, OPS-05, CAS-06, MDM-08, GRC-02); danh sách ADR chốt G0 chuẩn ở §7 P0, thêm ADR-016 IdP; code tương thích PG17+PG18, major production chốt ở ADR-005; idempotency claim/lease bằng transaction riêng; gate §8.1 VER gắn release, tách UAT-02a/09a vào G2; ADR-002 accepted không POC lại Java; nâng .NET 12 là bảo trì runtime riêng hạn 05/2028 |
| 07/12/2026 | 1.3.1 | Đồng bộ 11 lát S1/permission và dependency PAY-09; bổ sung ADR-007 tại G0; fencing/lock idempotency, chặn append journal posted, bảo toàn outbox và ranh giới cấp số-provider; bỏ bypass SoD/khấu trừ thuế; sửa PM-092..095/120; HA/DR/load theo release, UAT S2, offline revoke và approval binding; ghi gap TT58/legal/vendor và checklist readiness §12. Không đổi catalog ID/tier, SEQ hoặc mục tiêu full-scale; chưa chạy test ERP |
| 07/12/2026 | 1.3.2 | Theo yêu cầu người dùng, lấy nghiệp vụ VErp tại D:\Source kết hợp tài liệu ERP/case study công khai làm baseline BP-01..14; thêm REQ-BIZ-11, mapping nguồn/acceptance và hướng dẫn agent; sửa PM-041 chuyển kho nội bộ; cập nhật trạng thái Git/readiness. Giữ 378 capability/tier/release, stack và SEQ; không chạy test ERP, không thay legal sign-off |
| 07/12/2026 | 1.4 | Người dùng giao tự quyết toàn bộ và rà soát lần cuối để bắt đầu code: chốt 16 ADR/18 Q/13 D/11 OQ, S1 manifest112 full+11 slice, workload từng release, country-pack mapping/fixtures và UX/roles/budget. Q9 chọn GL opening đầy đủ một lần, detail không post GL; Q18 provider-owned legal invoice number. Tách agent design decision khỏi statutory approval trước phát hành; technical/runtime gates vẫn pending, không giảm scope/SEQ hoặc giả evidence |
| 07/12/2026 | 1.4.1 | Review readiness trước code: replay idempotency reauthorize/reproject, không cache PII vượt quyền; outbox late-commit discovery, stream lease/sequence/checkpoint và cleanup fence/recheck; bổ sung threat model/G0 entry checklist tại DECISIONS §9; ghi inventory SDK/Node/Docker, khởi động Docker Linux Engine đã cài. Giữ scope/tier/SEQ, G0 evidence vẫn pending, không chạy ERP tests |

## 11. Yêu cầu bổ sung bắt buộc cho chất lượng sản phẩm

**REQ-EXP-01.** UI/UX dùng design system và page patterns trong ERP-EXPERIENCE, có company context rõ, keyboard/grid/document workflow, localization/accessibility và trạng thái lỗi/pending/conflict đầy đủ. Đánh giá đẹp bằng visual review; dễ dùng bằng task completion, không chỉ ảnh homepage.

**REQ-EXP-02.** Public SEO dùng rendering/indexability/canonical/sitemap/metadata có quản trị; private ERP giữ auth/noindex/cache boundary. Không xuất bản dữ liệu tenant mặc định.

**REQ-CFG-01.** Cấu hình động typed, scope/effective version, preview/approval/audit/rollback; không arbitrary eval hoặc dùng feature flag thay authorization. Money/tax/posted history không đổi theo user preference.

**REQ-ALG-01.** Thuật toán áp dụng theo ERP-ALGORITHMS và nghiệp vụ, deterministic/traceable; nâng solver/model chỉ khi có điều kiện, budget và evaluation ở verification của release.

**REQ-MNT-01.** Code theo blueprint: dependency direction, bounded contexts, vertical slices, shared ACID nơi cần, typed contracts, migrations/DB roles/pool/index/partition/HA được quản trị. Không tự tạo microservice hoặc abstraction không có nhu cầu.

**REQ-SEQ-01.** Code complete toàn bộ release được giao (S1, S2, M=P3, E=P4+P5, T=P6+P7 như §7) trước test tập trung; gate theo release như §7. G0/spec/ADR/domain review được thực hiện trong thiết kế; runtime tests/benchmarks chỉ sau code complete của release, ngoại lệ (i)–(iv) đúng BLUEPRINT SEQ-01, gồm spike kiến trúc bỏ đi, usability prototype, static CI và bảo trì runtime/bảo mật release đã phát hành. Không đưa production khi gate chưa đạt.

Ba nhóm UXD/CFG/WEB bổ sung vào catalog đưa tổng lên **39 module, 378 capability**; ALG-01..32 là cross-cutting algorithm requirements, không cộng vào capability count. Blueprint có WP-00..10 để giao agent theo dependency mà giữ đúng sequencing.

## 12. Readiness đã chốt để khởi động S1 — 07/12/2026

Review readiness mới nhất ở [ERP-DECISIONS §9](ERP-DECISIONS.md): môi trường đã được kiểm tra, design/threat model có record; P0 spike/formative chưa chạy nên G0 còn pending và WP-00 chưa mở. Có thể bắt đầu các hoạt động P0 được phép.

**Phần plan/design đã hoàn thiện theo ủy quyền tự quyết của người dùng.** Quyết định tại [ERP-DECISIONS](ERP-DECISIONS.md); [release manifest](release-manifest.json) giữ đủ 378 capability và S1 112 full + 11 slice; [workload manifest](workload-manifest.json) chốt target; [country pack VN](ERP-COUNTRY-PACK-VN.md) có mapping/report/fixture contracts cả ba profile. Không còn mục yêu cầu người dùng tự chọn lại nghiệp vụ, stack, provider thiết kế, ngưỡng quyền hoặc tải mặc định.

| Nhóm | Quyết định/đầu ra đã có | Evidence còn phải thu đúng thời điểm |
|---|---|---|
| Scope | S1 trade VN; S2/M/E/T giữ đủ roadmap tier; ID/owner role/accounting impact/acceptance trong manifest | P0/WP-00..09 bổ sung task/code/API/schema/test traceability thật; không coi manifest planned là code complete |
| Nghiệp vụ/kế toán | BP-01..14, Q1..18; moving average default, FX/rounding/cutoff/GL opening một lần, report/fixture theo pack | Chuyên môn xác minh statutory bindings và policy applicability trước activation/phát hành; golden/runtime tests sau code complete |
| TT58/legal | Mapping role/report registry + VN-F01..07 đã mô tả; primary TT99, TT133/TT58 riêng, không fallback | TT58 numeric/form/source binding vẫn legal_binding_pending; không bịa TK/mẫu hoặc gắn nhãn synthetic thành hợp lệ. Đủ scope S1 phải hoàn tất positive statutory conformance trước acceptance |
| Quyền | D1..13, policy .NET nội bộ, N0=0/N1=50 triệu/N2=500 triệu, role/scoped grant/SoD, signer binding theo company | Thực hiện technical threat-model review, deny/concurrency/export tests và pentest ở thời điểm quy định; danh tính/certificate/ủy quyền thật trước ký thật |
| Provider/DB | FPT Cloud VN, PG18 CloudNativePG/Barman Cloud, Keycloak tự vận hành; backup/HA/DR/retention và planning cap đã chọn | Provider phải đáp ứng failure domains/quorum/residency/SLA/storage/KMS/cost; spike G0 theo ngoại lệ SEQ, contracts/sandbox/credentials trước adapter verification/production. Không tự mua/deploy |
| UX/tải | 5 task/route/wireframe, device/network và L1..L8 theo release đã chọn | Formative prototype G0 chưa chạy; summative/runtime/soak/HA/DR chỉ verification release. Target không là số đo hoặc cam kết đã đạt |
| Khởi động | Git đã có, release-state.json là S1/P0/design_baseline_decided, code_complete=false, runtime_tests_allowed=false | Hoàn tất G0 review/spike/formative evidence trước WP-00; H1 chưa implement thì không tuyên bố hook đã chặn test; code xong toàn S1 rồi WP-10 |

Theo ủy quyền mới, các yêu cầu cũ “kế toán/chuyên gia duyệt thiết kế trước G0” được tách rõ: agent tự chọn và review **baseline thiết kế**; xác minh/chữ ký **pháp lý và statutory binding** vẫn bắt buộc trước activation/phát hành theo AGENTS 8, không bị agent tự thay thế. G0 technical evidence và G1..G7 vẫn pending tới kiểm chứng thật, không tự pass từ tài liệu.

Task hiện tại chỉ hoàn thiện plan/manifest và kiểm tra tài liệu; không triển khai ERP application, chạy test ERP, sửa D:\Source, commit/push/deploy hoặc vận hành tài khoản thật. Bước thực hiện kế tiếp đã xác định là P0 evidence → WP-00..09 toàn S1 → WP-10; không cần một vòng hỏi lại các lựa chọn đã chốt.
