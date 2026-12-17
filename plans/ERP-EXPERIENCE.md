# Required specification — UI/UX, website SEO và cấu hình động

Phiên bản 1.4, ngày 07/12/2026. Đây là thiết kế phải triển khai khi capability nằm trong scope; chưa có giao diện hoặc benchmark được thực hiện. Đọc [requirements](ERP-REQUIREMENTS.md), [catalog](ERP-FUNCTION-CATALOG.md), [algorithms](ERP-ALGORITHMS.md) và [verification](ERP-VERIFICATION.md).

## 1. Kết quả người dùng cần nhận được

ERP MUST dễ học, thao tác nhanh, hiển thị rõ công ty đang làm việc và trạng thái chứng từ. “Đẹp” được cụ thể hóa bằng design tokens, layout, trạng thái và visual review; “dễ dùng/nhanh” được đo bằng task completion, lỗi thao tác, thời gian phản hồi và accessibility. Không dùng dashboard nhiều biểu đồ để thay chức năng làm việc.

Mặc định xây hai surface: **ERP private workspace** và **public website/docs**. Cùng design tokens và brand; deployment/cache/auth boundary tách rõ. Không SSR/cache công khai dữ liệu payroll, tài chính hoặc công ty để lấy điểm SEO.

### 1.1 UI technology baseline

| Nhu cầu | Lựa chọn mặc định | Quy tắc |
|---|---|---|
| ERP application | React + TypeScript + Vite | SPA có route-level lazy loading; không chuyển toàn bộ ERP sang SSR chỉ vì website cần SEO |
| Public website | Next.js phiên bản stable còn hỗ trợ, SSG cho nội dung ổn định, SSR/ISR khi thực sự cần | App/API private tách origin; pin version và explicit cache policy. Cache behavior thay đổi theo version [T16] |
| Design components | shadcn/ui với primitive accessible tương thích phiên bản đã chọn; Tailwind CSS và CSS variables | Component code nằm trong repo; chỉ một bộ wrapper/token/theme, không trộn nhiều UI kit [T17] |
| Tables | TanStack Table + TanStack Virtual | Table không tự có virtualization; tích hợp rõ hai lớp [T18]. Server pagination/filter/sort |
| Server state | TanStack Query (thống nhất với ERP-ARCHITECTURE) | Query key có tenant/company/user permission version; clear cache khi đổi context/revoke |
| Forms | React Hook Form + Zod, đối chiếu contract từ OpenAPI/metadata | Client validation giúp UX; server là authority. Không xử lý tiền bằng JS floating-point |
| Icons/charts | Lucide; một chart library được pin sau review license/bundle | Icon kèm label/tooltip khi cần; chart dùng aggregate, không tải raw triệu dòng |
| Complex enterprise grid | MAY dùng AG Grid hoặc tương đương qua ADR nếu pivot/grouping/Excel editing cần thiết | Đánh giá license, keyboard/a11y, bundle và TCO; không tự mua hoặc thêm dependency trước scope |

Đây là baseline thiết kế, không yêu cầu cài tất cả package ngay. Agent MUST pin compatibility/support/license, dùng API đúng version, không viết lại infrastructure có sẵn tương đương. Đổi công nghệ cần ADR; lựa chọn thông thường đã được chỉ định trong tài liệu không phải hỏi lại.

## 2. Design system mặc định

Phong cách: nền sáng, nội dung rõ, màu nhấn xanh dương, bảng dữ liệu gọn, ít hiệu ứng. Light theme là baseline; dark theme chỉ thêm sau khi mọi component/state/chart tương phản đủ. Logo/brand có thể cấu hình nhưng không làm mất nhận biết sản phẩm hoặc công ty.

**Chỉ đạo trực tiếp 07/12/2026:** giao diện hiện đại, dễ dùng, đẹp, đơn giản, không quá màu mè và tránh cảm giác template AI. Cụ thể: nền trung tính, một màu nhấn cho hành động/focus, typography rõ và spacing nhất quán; ưu tiên bảng/chứng từ và việc cần làm. Không dùng gradient trang trí, glassmorphism, glow, shadow nặng, bo góc quá lớn, emoji/sparkle trang trí, hero/slogan trong màn hình nghiệp vụ hoặc KPI/biểu đồ giả để lấp chỗ trống. Icon nét mảnh nhất quán, có nhãn khi cần; motion chỉ phục vụ phản hồi thao tác. Mobile dùng menu drawer và giữ company selector dễ thấy, không ép sidebar desktop cạnh nội dung hẹp. Tính đẹp/dễ dùng vẫn cần visual review và usability evidence theo gate; chỉ đạo này không thay SEQ hoặc mở khóa UX-01..05.

| Token | Mặc định | Ràng buộc |
|---|---|---|
| Page/surface | `#F8FAFC` / `#FFFFFF` | Tách nền và vùng nội dung bằng spacing/divider, không dùng shadow nặng |
| Text / secondary | `#0F172A` / `#475569` | Body ≥14px desktop, line-height 1.4–1.6; chữ nhỏ chỉ dùng metadata |
| Primary / focus | `#1D4ED8` / `#2563EB` | Text/icon trên primary có contrast đủ; focus ring rõ và không bị clip |
| Success/warning/danger | `#15803D` / `#92400E` / `#B91C1C` | Dùng với nền phù hợp; luôn có text/icon, không dựa màu một mình |
| Border | `#CBD5E1` cho divider; `#64748B` khi là ranh giới control cần contrast | Không dùng divider nhạt làm dấu hiệu duy nhất của input/focus |
| Spacing | 4/8/12/16/24/32px | Tất cả page/component dùng scale; tránh giá trị rời rạc tùy màn hình |
| Radius | control 6px, card/dialog 8px | ERP table/editor không bo góc lớn làm giảm mật độ |
| Density | comfortable row ≥44px; compact row ≥36px desktop | User được chọn; touch targets vẫn đáp ứng accessibility |
| Typography | System font hỗ trợ tiếng Việt, tabular numerals cho số | Currency/quantity căn phải; không cắt phần dấu/số thập phân |
| Motion | 120–180ms cho trạng thái nhỏ | Tôn trọng reduced-motion; không animation khi scroll grid/nhập line |

Design tokens MUST có semantic naming và theme schema. Không hardcode hex/radius/font rải trong page. Token review phải kiểm tra thực tế mọi combination/disabled/hover/focus, không suy màu gốc bảo đảm toàn bộ WCAG.

## 3. Application shell và điều hướng

**UX-R01.** Desktop: sidebar có module được phép; top bar có tenant/company, global search/command palette, notifications và profile. Company selector luôn nhìn thấy ở thao tác tài chính; hiển thị company code + name, không chỉ logo/màu. Chuyển company phải cảnh báo draft chưa lưu, dọn selection/cache và cập nhật toàn bộ context.

**UX-R02.** Page header: breadcrumb → tiêu đề/mã chứng từ → status → primary action; tối đa một primary action mỗi vùng. Secondary actions nhóm rõ; destructive action tách, có reason và xác nhận theo tác động. Không bắt xác nhận lại mỗi lần lưu draft thông thường.

**UX-R03.** Role workspace ưu tiên “việc cần làm”, approvals, exceptions, gần đây/favorites và KPI có drill-down. Finance nhìn close/tasks/exceptions; buyer nhìn PR/PO; warehouse nhìn nhận/pick; manager nhìn duyệt. Không expose menu ngoài quyền rồi dựa UI disabled làm authorization.

**UX-R04.** Command palette tìm menu, chứng từ và action hợp lệ; shortcuts có hướng dẫn, không chiếm phím trình duyệt/accessibility. Recent/favorite/saved view scope theo user/company; không lưu nội dung nhạy cảm vào analytics hoặc localStorage tùy tiện.

**UX-R05.** Navigation giữ filters/pagination qua back/forward bằng URL đã sanitize. Không để token/PII/salary trong URL. Deep link kiểm tra quyền hiện tại; màn hình denied không lộ tiêu đề/tổng tiền của tài liệu bị cấm.

**UX-R06 — Nhập liệu bàn phím.** Luồng chuẩn: Enter/Tab chuyển ô theo thứ tự nghiệp vụ, Enter ở ô cuối dòng tạo dòng mới, Shift+Tab lùi; lookup theo mã (gõ mã → Enter chọn, hiển thị tên); nhân bản dòng; bộ phím tắt chuẩn thống nhất toàn ERP (lưu nháp, thêm/xóa dòng, nhân bản dòng, mở lookup, tìm, command palette), có trang liệt kê, không đụng phím trình duyệt/screen reader và cho phép tùy biến. Chỉ tiêu đo: lập một chứng từ 10 dòng hoàn chỉnh không dùng chuột; focus không mất sau thêm/xóa dòng hoặc lỗi validation.

**UX-R07 — IME tiếng Việt.** Grid, lookup và shortcut MUST xử lý composition (Telex/VNI): không commit/validate/chuyển ô khi `isComposing`/đang compose; Enter xác nhận composition không bị hiểu là chuyển ô; shortcut một phím chữ không kích hoạt khi đang trong IME; test với Telex và VNI trên Windows/macOS.

**UX-R08 — Tìm kiếm không dấu.** Grid search, command palette và search toàn cục MUST khớp không dấu và không phân biệt hoa/thường (“nguyen” khớp “Nguyễn”); sắp xếp dùng collation tiếng Việt (ICU vi) ở server; đồng bộ với index tìm kiếm và không làm lệch kết quả giữa các surface.

## 4. Pattern list/grid bắt buộc

1. Trên grid: search, filter chips, saved views, column chooser, density và actions. Advanced filters có preview điều kiện rõ; reset một lần; server allowlist field/operator.
2. Sticky header; identifier/status cố định khi phù hợp; resize/reorder/pin columns theo user. Số và ngày căn nhất quán; UOM/currency hiển thị rõ; missing khác zero.
3. Server pagination, mặc định 50 dòng, tối đa 100 theo query budget hiện có; virtualize khi trang/editor cần nhiều dòng. Không tải toàn bộ dataset vào browser để sort/filter/export.
4. Keyboard navigation, focus không mất khi virtualize, sort state có announcement; screen reader có fallback pagination khi cần. Không tuyên bố accessible chỉ vì thư viện có hỗ trợ.
5. Selection phải nói rõ “50 dòng trang này” hay “mọi dòng khớp filter”. Bulk action server-side kiểm tra quyền/state từng đối tượng, có dry-run nếu rủi ro và kết quả từng dòng; không mặc định chọn hết dữ liệu ngầm.
6. Tổng trang khác tổng toàn bộ kết quả, và đều có currency/cutoff. Mixed-currency totals chỉ cộng sau conversion policy; không cộng trực tiếp VND + USD.
7. Inline editing chỉ với field/state cho phép; version conflict hiển thị thay đổi của hai bên. Posted amount không inline edit. Paste spreadsheet có preview, validation từng cell và chống formula injection trong export.
8. Export chạy async theo quota/ACL, có cancel/status/expiry. File download kiểm tra lại quyền; không làm trình duyệt freeze hoặc mở presigned URL vô hạn.

## 5. Form, chứng từ và thao tác tài chính

| Vùng | Pattern MUST |
|---|---|
| Header | Company, document type/number, partner, date, currency, state và version rõ |
| Main form | Nhóm field theo tác vụ; defaults hợp lệ; required marker; label luôn tồn tại; progressive disclosure cho advanced options |
| Line items | SKU/account, description, UOM, quantity, price, tax, dimensions; keyboard add/edit; server xác nhận tính tiền |
| Totals | Sticky summary với subtotal/discount/tax/rounding/grand total, currency và giải thích rounding |
| Validation | Inline field errors + summary có focus link; giữ input hợp lệ; nói cách sửa, không chỉ “invalid” |
| Save | Có unsaved/saving/saved/conflict/error; autosave chỉ draft khi domain cho phép, không autosave = approve/post |
| Approval/posting | Tách “Lưu nháp”, “Gửi duyệt”, “Duyệt”, “Ghi sổ”; summary tác động trước thao tác quan trọng |
| History | Timeline actor/status/reason, attachments, linked documents và journal/stock drill-down theo quyền |
| Failure | Network timeout hiển thị pending/unknown và truy vấn operation status trước retry, không hiển thị thành công giả |

MUST không dùng optimistic success cho posting, payment, stock issue, payroll finalize hoặc e-invoice issue. Button có pending state chống click lặp nhưng server idempotency vẫn bắt buộc. Undo chỉ cho thao tác reversible theo domain; posted dùng reversal/correction.

Draft recovery phải mã hóa/lưu theo policy và company; không persist payroll/sensitive form vào browser storage mặc định. Khi company/rule/rate thay đổi, form tái validate và báo khác biệt trước submit, không âm thầm tính lại chứng từ đã posted.

## 6. Dashboard, mobile, onboarding và trạng thái

- Dashboard tối đa vài KPI/task hữu ích mỗi role, có comparison period/unit/freshness. Chart có bảng dữ liệu thay thế; không 3D/pie quá nhiều lát. Khi drill-down phải giữ cutoff và quyền.
- Mobile ưu tiên approve, receipt/scan, service, timesheet và xem trạng thái. Desktop phục vụ bảng rộng/nhập liệu sâu; mobile dùng card hoặc cột ưu tiên, không thu nhỏ nguyên grid tới chữ không đọc được.
- Onboarding theo checklist tenant/company/calendar/account/tax/import/bank-role trong scope. Có sample workspace synthetic tách production, contextual help và lỗi có correlation ID khi cần support.
- Các state MUST có thiết kế: first use, loading, empty, no filter result, permission denied, partial data/stale, offline, timeout, conflict, validation error, system error và success. Skeleton không thay kết quả cũ gây layout shift không cần thiết.
- Luồng warehouse offline cần explicit conflict/stock-risk policy (§6.5); không hứa realtime inventory khi offline. Polling bounded/backoff hoặc SSE khi cần; không mỗi row tự poll riêng.
- Offline: xem §6.5; ngoại lệ có kiểm soát của quy tắc không lưu dữ liệu nhạy cảm vào browser storage ở §5.
- WCAG 2.2 AA là mục tiêu: keyboard đầy đủ, focus order/return, dialog focus trap đúng, label/error announcement, contrast, zoom 200%, reduced-motion. Touch target tối thiểu theo WCAG với exceptions đúng chuẩn; mục tiêu thiết kế 44×44px cho thao tác mobile chính.

### 6.1 Định dạng vi-VN

Locale mặc định vi-VN: dấu thập phân “,”, phân cách nghìn “.”, ngày dd/MM/yyyy, VND 0 chữ số lẻ (ngoại tệ theo số lẻ của currency). Hiển thị dùng `Intl`/ICU theo locale user; lưu/gửi API luôn dùng định dạng máy (số decimal dạng chuỗi, ngày ISO 8601), không để format hiển thị lọt vào API. Parse input theo locale người dùng; chuỗi nhập nhằng (ví dụ “1.500” có thể là 1500 hoặc 1,5; ngày dd/MM vs MM/dd) phải cảnh báo hoặc yêu cầu xác nhận, không đoán im lặng. Số tiền bằng chữ tiếng Việt có hàm dùng chung (server là authority) cho chứng từ/in ấn, có test boundary (0, số lẻ, tỷ, âm, ngoại tệ). Check: X-15.

### 6.2 i18n cho app private

Externalize toàn bộ string (không hardcode trong component/server message); ICU MessageFormat cho plural/select; workflow dịch (extract → dịch/duyệt → kiểm tra thiếu key trong CI); fallback theo chuỗi locale rồi en/vi mặc định, key thiếu được log, không hiển thị key thô cho người dùng; chuỗi pháp lý/biểu mẫu do owner duyệt.

**Bổ sung theo yêu cầu người dùng 15/12/2026 — REQ-BIZ-09, S1 và các release kế tiếp:**

| Ngôn ngữ | Mã resource/config `ui.locale` | Locale định dạng | Nhãn lựa chọn |
|---|---|---|---|
| Tiếng Việt (mặc định) | `vi` | `vi-VN` | Tiếng Việt |
| Tiếng Nhật | `ja` | `ja-JP` | 日本語 |
| Tiếng Trung phồn thể — Đài Loan | `zh-TW` | `zh-TW` | 繁體中文（台灣） |
| Tiếng Hàn | `ko` | `ko-KR` | 한국어 |
| Tiếng Anh | `en` | `en-US` | English |

- **Phạm vi dịch:** toàn bộ chuỗi giao diện của capability trong release: app shell, menu/module, route title, breadcrumb, workspace, form/grid, nút, tooltip/help, dialog, validation/error theo mã lỗi ổn định, trạng thái nghiệp vụ, loading/empty/conflict/recovery và nhãn accessibility. Không chỉ dịch menu; không hiển thị enum kỹ thuật thay nhãn đã dịch. Nội dung nghiệp vụ do người dùng nhập giữ nguyên, không tự động dịch tên đối tác/chứng từ. Nhãn export và template có hỗ trợ bản dịch phải chỉ rõ locale/version; biểu mẫu pháp lý tuân §6.3 và owner duyệt, không tự dịch thay bản pháp lý VN.
- **Resource và fallback:** dùng i18next/react-i18next hiện có, một registry locale dùng chung cho UI/config validation; không thêm dependency để thay stack. Đủ cùng key và placeholder/plural/select cho cả 5 ngôn ngữ; thêm/sửa key phải cập nhật cả 5. Locale không phải `vi` fallback `en → vi`; `vi` fallback `en`. `zh-TW` dùng bản phồn thể Đài Loan riêng, không fallback sang `zh-CN`/bản giản thể. Fallback chỉ bảo vệ lỗi thiếu resource lúc chạy, không được dùng để báo hoàn tất bản dịch còn thiếu. Không log dữ liệu nhập/PII trong báo cáo thiếu key.
- **Lựa chọn và cấu hình:** `ui.locale` tiếp tục có default `vi`, allowlist đúng 5 mã ở bảng; API/server validation, schema client và danh sách lựa chọn phải đồng bộ. Alias hiển thị/đầu vào trình duyệt `vi-VN`, `ja-JP`, `ko-KR`, `en-US` được chuẩn hóa về mã config tương ứng trước validation; mã ngoài allowlist không được lưu. Cấu hình bền vững giữ tenant/company scope, inheritance, quyền `cfg.value.edit` và quy trình `cfg.change.*` hiện có; không thêm quyền hoặc preference scope ngầm. Chuyển company lấy locale cấu hình của company đích, không dùng nhầm cache của company trước. `html.lang`, tiêu đề trang và nhãn accessibility phản ánh locale đang dùng.
- **Định dạng và nhập liệu:** dùng locale định dạng trong bảng cho lớp `Intl` dùng chung; các component số/ngày/tiền và DecimalInput phải nhận cùng locale, không còn nhánh chỉ phân biệt vi/en. Đổi ngôn ngữ giữ nguyên decimal string, ngày ISO, currency, timezone/IANA và dữ liệu draft; không đổi currency thành JPY/TWD/KRW theo ngôn ngữ. Khi đang sửa số, chuyển locale phải giữ giá trị hợp lệ hoặc yêu cầu hoàn tất nhập trước; không parse lại text cũ bằng dấu phân cách mới. Font Unicode có fallback Việt/Nhật/phồn thể/Hàn; shortcut/grid không chặn IME composition (Telex/VNI, Japanese, Traditional Chinese, Korean).
- **Thứ tự và bằng chứng:** hoàn thiện bộ 5 locale trong remediation S1 trước khai báo code complete; S2/M/E/T kế thừa cho đúng capability của release. Static CI kiểm tra key/placeholder coverage và locale allowlist trong coding; runtime/browser/IME/a11y/formatting chỉ chạy ở WP-10 sau code complete toàn release theo SEQ-01. Mapping: REQ-BIZ-09 → UXD-01/02/03/05/09/10, CFG-01/02/03/07/08 → X-06/X-15. Không thêm country pack Nhật/Đài Loan/Hàn hoặc đổi posting matrix bằng yêu cầu ngôn ngữ này.

Trạng thái quan sát 15/12/2026: code hiện có resource `vi`/`en`, route title và config validation còn giới hạn hai ngôn ngữ; `ja`/`zh-TW`/`ko` **planned, chưa implement/verify**. Cập nhật plan không là bằng chứng S1 code complete hoặc gate pass; việc duyệt chất lượng bản dịch vẫn cần evidence ở verification.

### 6.3 In ấn chứng từ Việt Nam

Phiếu thu/chi, phiếu nhập/xuất kho, bản thể hiện hóa đơn điện tử, sổ sách (tham chiếu DOC-02, FIN-17): khổ A4/A5, font Unicode nhúng trong PDF, ô chữ ký đúng mẫu theo loại chứng từ, số tiền bằng chữ, render PDF phía server từ template có version (lưu template version trên chứng từ đã phát hành; đổi template không đổi bản đã phát hành). Bản thể hiện HĐĐT không thay file XML hợp lệ của cơ quan thuế (TAX-12). Mẫu biểu do chuyên gia kế toán/thuế duyệt theo legal register. Check: X-15.

### 6.4 Nguyên tắc dữ liệu hiển thị

Số/ngày/tiền hiển thị qua một lớp format dùng chung; không tự ghép chuỗi tiền trong component. Export CSV/Excel dùng định dạng máy hoặc theo tùy chọn rõ ràng, tránh sai khi mở bằng locale khác.

### 6.5 Offline có kiểm soát

Chỉ cho WMS-02, SVC-05, RET-05 khi trong scope. PWA + service worker + IndexedDB mã hóa, dữ liệu tối thiểu, không payroll/tài chính nhạy cảm. ADR/threat model phải chốt quản lý khóa và offline unlock; không đọc cookie HttpOnly làm khóa, không coi mã hóa trong browser là bảo vệ trước XSS. Logout/đổi company khi app đang chạy phải xóa cache/khóa/dữ liệu theo scope; revoke nhận được qua kết nối hoặc lần online kế tiếp thì xóa và server từ chối sync ngay. **Không thể bảo đảm xóa từ xa tức thời trên thiết bị đang mất mạng**: dùng offline authorization lease có hạn, khóa cục bộ khi hết hạn, công bố rủi ro còn lại của thiết bị và clock tampering. Queue có idempotency key; server luôn kiểm lại quyền/tồn/state khi đồng bộ, hiển thị conflict/stock-risk. Đây là ngoại lệ có kiểm soát của §5, không mở rộng module khi chưa có ADR. Check: X-16.

## 7. Budget tốc độ và độ dễ dùng

Đây là acceptance targets cần đo ở verification của release, không phải kết quả đã đạt:

| Metric | Baseline đề xuất |
|---|---|
| Core Web Vitals | Public site và hard navigation: p75 LCP ≤2,5s, INP ≤200ms, CLS ≤0,1; tách mobile/desktop [T19]. Private SPA: đo route-ready/soft-navigation qua RUM (LCP/CLS không áp cho soft navigation); INP vẫn áp dụng |
| Page list đang warm | Nội dung sử dụng được p95 ≤1,5s theo network/device profile công bố; đo bao gồm API |
| Local typing/selection feedback | p95 ≤100ms cho thao tác local; không chờ network để phản hồi focus/pressed state |
| Core route JS | Mục tiêu ≤250KB compressed first-party JS cho entry route; lazy-load editor/chart/advanced grid; mọi exception có budget/ADR |
| Grid/editor | Tối thiểu scenario 100-row list và document 100 lines; large editor profile riêng; DOM render bounded, không giữ triệu rows |
| Usability | ≥90% user đại diện hoàn thành 5 task chuẩn không cần người hướng dẫn sau onboarding ngắn; 0 lỗi critical gây sai tiền/company |
| Improvement | So baseline từ hệ thống legacy/khảo sát P0 (không dựa pilot); pilot trace hiệu chỉnh cho release sau; giảm bước/lỗi/thời gian task, không đặt thời gian tuyệt đối nếu chưa thống nhất complexity |

G0 MUST chốt tối thiểu 5 task: tạo sales order, nhận hàng, xử lý exception invoice, duyệt chứng từ, truy báo cáo tới journal. **Formative** usability test trên wireframe/prototype được thực hiện ở G0 (ngoại lệ được phép trước code, VERIFICATION §0). **Summative** ở verification của release: 5–8 người đại diện mỗi nhóm role ưu tiên, ghi completion, median time, lỗi, nhầm company/state và phản hồi. Đây là usability evidence, không phải mẫu thống kê đại diện 1 triệu user.

Virtualization/code splitting/caching phải giữ accessibility, permission và số liệu đúng. Prefetch giới hạn theo intent/quota; không prefetch mọi company. Performance profile MUST nêu device/CPU/network/browser, cold/warm cache và data size; Lighthouse đơn lẻ không thay field/RUM.

## 8. Dynamic configuration architecture

### 8.1 Phân loại trước khi cấu hình

| Loại | Được cấu hình | Không được override bằng UI thông thường |
|---|---|---|
| UX preferences | Theme, density, columns, favorites, locale/timezone display | Company quyền hạn, dữ liệu private, business/posting date lịch sử |
| Business settings | Approval limits, numbering, price/rounding policy, workflow, templates | Kỳ khóa, số liệu posted, ledger integrity và mandatory legal controls |
| Localization | Country pack/tax/report rules có effective dates | Người dùng tự sửa luật như preference; thay đổi phải có owner/approval |
| Feature flags | Release rings/rollout/kill switch theo capability | Authorization/entitlement/SoD; flag bật không cấp quyền |
| Deployment/security | Provider/region, secret references, quotas, minimum auth controls | Secret plain text, public tenant script, user preference làm yếu policy |

### 8.2 Model và precedence

MUST có typed registry: `key`, `schema_version`, `value_type/schema`, `default`, `allowed_scopes`, `override_policy`, `sensitivity`, `owner`, `validation`, `effective_policy` và `migration_policy`. JSON Schema 2020-12 MAY dùng cho structural validation [T23]; domain checks/reference/SoD vẫn do server thực hiện.

Business defaults resolve theo **platform → country defaults của legal entity → tenant → group → company → branch**, chỉ với key cho phép. Country/global mandatory controls là guardrail không bị lớp sau làm yếu. UI view có role preset rồi user preference cho subset được phép; role/user không override quy tắc kế toán. Nhiều role xung đột phải có precedence explicit, không merge theo thứ tự nhận ngẫu nhiên.

Mỗi key định nghĩa replace/merge/deny-wins/min-limit rõ; không deep-merge mọi JSON hoặc array tùy tiện. Khóa chưa đăng ký bị từ chối. Registry/guards toàn nền tảng không đồng nghĩa control plane được đọc dữ liệu mọi tenant.

Revision envelope tối thiểu: `config_id/key`, `scope_type/scope_id`, `tenant_id` nếu áp dụng, `schema_version`, `revision`, `value`, `effective_from/to`, `status`, `base_revision`, `checksum`, `reason`, `created_by`, `approved_by`, timestamps và audit. Sensitive value là secret reference; không đưa secret vào config export/client bundle.

### 8.3 Lifecycle và vận hành

`draft → validated → pending_approval → approved → scheduled/active → superseded`; rejected/cancelled có reason. Không cần approval nặng cho user density/columns, nhưng tài chính/thuế/quyền/ngân hàng cần maker/checker. Publish dùng compare-and-swap revision trong transaction; race không ghi đè im lặng.

Approval gắn bất biến với checksum payload, scope, schema version và thời điểm hiệu lực. Sửa bất kỳ phần đã duyệt phải tạo revision và duyệt lại; quyền schedule/publish không cho đổi giá trị hoặc scope sau duyệt. Đến thời điểm kích hoạt phải kiểm guardrail và trạng thái approval hiện hành. Thiếu người duyệt độc lập thì giữ pending theo SOD-12, không dùng delay làm thay thế. Từ S1, CFG-07 và IAM-03 phải có outbox/invalidation/version cần thiết để bảo đảm publish/revoke giữa nhiều node; CFG-10 tier M bổ sung quản trị propagation nâng cao, không cho phép S1 dùng cache quyền vô hạn.

Trước publish MUST có diff, preview/simulation, impact count theo quyền, breaking-change warning và rollback plan. Publish phát `config.changed` qua outbox, cache key gồm scope/version; metrics hiển thị propagation lag. Pin revision cho business computation/scheduled job theo domain; authorization luôn kiểm tra quyền hiện tại, không pin quyền cũ để bỏ revoke.

Document lưu policy/rate/template version khi nghiệp vụ yêu cầu. Đổi config không hồi tố posted data. Draft/in-flight workflow cần giữ version hoặc migrate có rule/evidence rõ. Rollback tạo revision mới khôi phục payload cũ với hiệu lực mới; không xóa revision lịch sử hoặc đảo giao dịch đã phát hành.

Missing/invalid config: dùng last-known-valid cho UI/noncritical setting theo TTL đã chốt; fail-closed cho thay đổi quyền/security/tax khi không xác định được policy hợp lệ. Không fallback sang permissive default. Clock/effective date theo business timezone, lưu thời điểm UTC và version; xử lý DST/calendar rõ.

OpenFeature MAY chuẩn hóa evaluation của feature flag [T24]; không thay business configuration registry. Rollout dùng deterministic stable hash theo tenant/flag/salt, sticky assignment, audit và kill switch; không random mỗi request. Financial semantic change không A/B tự do mà cần policy/version/migration.

### 8.3a Promote, nâng cấp và hiệu năng resolve

Promote config giữa môi trường/tenant bằng export/import gói có `checksum`, `schema_version`, danh sách key; import đi qua validate + diff + approval như publish thường, không mang secret (chỉ secret reference), không ghi đè revision lịch sử. Khi upgrade, migration nâng `schema_version` của registry/giá trị MUST có test (cũ → mới, giá trị không hợp lệ, rollback). Budget hiệu năng resolve 6 tầng (platform → country → tenant → group → company → branch): kết quả resolve được cache theo scope+revision, p95 resolve đã warm trong budget của route (mục tiêu đề xuất ≤5ms/key trong process, cần đo), không N+1 truy vấn config trong request/line loop.

### 8.4 Dynamic forms và report

Custom field có stable ID/type/length/validation/classification/index budget; mô hình lưu khuyến nghị JSONB trên bảng nghiệp vụ + index có chọn lọc theo quota (không EAV); layout/rule metadata versioned. Renderer dùng allowlisted components và bounded, side-effect-free expression AST; không `eval`, arbitrary JS/SQL hoặc remote code của tenant. Client/server cùng hiểu rule, server enforce toàn bộ.

Tách required core fields khỏi custom fields; ẩn field không bỏ server requirement/quyền. Đổi type hoặc bỏ field có dữ liệu cần migration/deprecation; không tái dùng field ID. Report builder chỉ dùng semantic model được cấp và query budget; không cấp raw SQL vì muốn “linh hoạt”.

## 9. Public website và SEO

### 9.1 Route và nội dung

Baseline public IA: homepage; sản phẩm/phân khúc ERP; module; giải pháp ngành được hỗ trợ; pricing/contact nếu được duyệt; docs/guides; release notes; security/trust với claims có bằng chứng. Ngôn ngữ đầu tiên vi-VN, thêm en khi có bản dịch được duyệt. Tenant storefront/catalog chỉ có khi module được chọn, dùng explicit publishing projection đã sanitize.

Content workflow `draft → review → published → archived`; giữ revision, owner, preview có auth và rollback. Không auto-publish mọi item/customer/chứng từ từ ERP. Custom domain cần DNS ownership/TLS/host allowlist; content, cache và sitemap không lẫn tenant.

### 9.2 SEO requirements

| ID | MUST khi public website trong scope |
|---|---|
| SEO-R01 | HTML public có nội dung chính và link crawlable từ server/SSG; semantic heading, title/description riêng, URL ổn định và có sitemap |
| SEO-R02 | Canonical nhất quán, redirect URL cũ, 404/410 đúng; không mọi lỗi trả 200/soft-404 hoặc canonical về homepage |
| SEO-R03 | `hreflang` self/reciprocal và x-default khi phù hợp, language metadata đúng; không canonical mọi bản dịch về một ngôn ngữ |
| SEO-R04 | Sitemaps chỉ chứa URL public canonical indexable; sitemap index và partition theo giới hạn protocol/provider; lastmod phản ánh sửa nội dung thật |
| SEO-R05 | Structured data hợp lệ cho Organization/SoftwareApplication/Breadcrumb hoặc profile đủ điều kiện; không fake rating/customer/certification hoặc hứa rich result |
| SEO-R06 | Internal links, breadcrumbs, accessible alt text, image sizing/optimization, social metadata và readable Vietnamese Unicode |
| SEO-R07 | Search/filter/sort/session parameters có allowlist/canonical/noindex policy; tránh URL explosion, không index internal search hoặc preview |
| SEO-R08 | Public CWV budget §7; font/image priority hợp lý, CDN/cache versioned; không đẩy toàn bộ ERP bundle vào marketing page |
| SEO-R09 | Analytics/search monitoring theo consent/privacy policy; không ghi token/email/salary/private document text vào URL/event hoặc gửi vendor chưa được phép |
| SEO-R10 | Indexability audit theo route matrix và crawl kiểm tra HTML/status/canonical/noindex; không cam kết top ranking hoặc thời điểm được index [T20–T22] |

### 9.3 Private boundary bắt buộc

ERP app/auth/preview/private downloads MUST có auth/ACL và cache policy phù hợp, mặc định `private, no-store` cho nội dung nhạy cảm; không nằm public sitemap/feed/static build. `X-Robots-Tag: noindex` và meta robots là defense bổ sung khi response phù hợp, không thay auth. File attachment phải có authorization khi lấy URL/file và expiry.

`robots.txt Disallow` **không bảo đảm URL không được index**, và crawler bị Disallow không đọc được `noindex` [T21]. Không mở dữ liệu private cho bot chỉ để bot đọc noindex. Login/unauthorized route có status/redirect đúng, không trả nội dung ERP trong HTML hydration, OpenGraph, JSON-LD, source map hoặc cache công khai.

Public/private cache key MUST xét host/tenant/locale và chỉ cache projection công khai; không biến response cá nhân hóa thành ISR/static public. Test authenticated fetch → logout → anonymous request và tenant A/B với CDN cache hit. Content purge/invalidation phải cover redirect/sitemap/metadata khi unpublish.

## 10. Tài liệu thiết kế giao diện agent phải tạo khi implement

Route/task/wireframe baseline 5 luồng đã chốt ở [ERP-DECISIONS §7](ERP-DECISIONS.md); dùng làm đầu vào và bổ sung field/permission/state chi tiết theo catalog trước coding từng màn hình, không hỏi người dùng tự thiết kế lại. Device/network đo đã chọn ở đó và workload từng release ở [workload manifest](workload-manifest.json). Chưa chạy formative/summative thì ghi not_run; không coi table wireframe là kết quả usability.

Trước coding các màn hình, MUST có route inventory, role/task mapping, wireframe, component/state inventory và token definitions trong repo; domain owner chốt rule, design owner chốt baseline visual. Đây là design review; usability formative trên wireframe/prototype chạy ở G0, không chạy test sản phẩm trong giai đoạn code.

Mỗi màn hình tham chiếu ID catalog, fields/actions/states/quyền, desktop/mobile layout, empty/loading/error/conflict và query/bundle budget. Cuối code complete của release mới chạy automated visual/a11y/summative usability/performance tests theo SEQ-01. Review screenshots ở 1440px, 1024px và 390px, keyboard/screen reader, tiếng Việt dài, tiền lớn/âm/zero và 100-line document.

Không cần mọi company một giao diện custom hoàn toàn; dùng shared patterns + metadata có giới hạn. Không gắn danh hiệu “chuẩn ERP đẹp/dễ dùng/tốc độ cao” khi mới có component demo hoặc chưa có bằng chứng task/performance.
