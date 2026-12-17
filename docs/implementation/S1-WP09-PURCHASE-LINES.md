# S1 WP-09 — PO nhiều dòng và receipt/matching theo dòng nguồn

Ngày 10/12/2026, Asia/Saigon. Trạng thái: `implemented_tests_pending`; S1 vẫn `wp09_remediation_in_progress`, `code_complete=false`, `runtime_tests_allowed=false`.

## Phạm vi và quyết định triển khai

- PUR-03/04/05, UX-02/03, MDM-03; liên kết INV-02/FIN-04/PM-021 và đọc nguồn AP-01. REQ-BIZ-01/04/05/07/08, BP-02/03/04/05, ALG-02, BLUEPRINT SEQ-01/03/04, DECISIONS §7/9.4/9.5. Nguồn nghiệp vụ L02/B01/B06/C01 theo ERP-BUSINESS-PRACTICES: baseline đã đối chiếu, chưa phải evidence runtime của target.
- Tenant/company do execution scope server xác minh. PO/line/receipt/match dùng cả `tenant_id` và `company_id`; FK dòng nguồn giữ cả PO ID. Item/UOM/party dùng tenant hiện tại; không truy vấn invoice/receipt chỉ theo UUID toàn cục.
- Quyết định thường lệ theo ủy quyền: mỗi PO có 1..100 dòng, quantity và unit price **theo base UOM được ghi rõ tại dòng**; ngày giao riêng. Receipt tiếp tục hỗ trợ actual UOM có quy đổi. Không đưa RFQ, landed cost hoặc tier M vào S1.
- Scalar `ItemId/Quantity/ReceivedQty/UnitPrice` trên header giữ tương thích bằng cách mirror dòng đầu tiên. **Không cộng lượng khác item/UOM**; `TotalAmount` là tổng amount đã làm tròn từng dòng trong cùng currency. UI mới dùng `Lines` để xem/nhận/đối chiếu.

## Hợp đồng API/UI và trạng thái

| Luồng | Hành vi |
|---|---|
| `POST /purchasing/orders` | Thêm `lines[]` với item/quantity/base unit price/delivery date, ID do server sinh. Body một item cũ vẫn tạo một dòng có snapshot hợp lệ. Kiểm active supplier/item/UOM/currency, precision và tổng tiền. Giữ hành vi tạo → `submitted`. |
| `GET /purchasing/orders/{id}` và list | Trả `Lines` gồm ID/line number/item snapshot/base UOM/precision/currency minor unit/quantity/received/price/total/date/reference flag. List đọc dòng theo batch, không query từng PO. |
| `POST /purchasing/orders/{id}/lines` | `If-Match` và idempotency, quyền `pur.order.amend`; giữ ID khi sửa. Tăng revision/version, về `submitted`, xóa approval; phải duyệt lại. Chặn ID lạ/trùng, xóa hoặc đổi identity/UOM/giá của dòng đã được receipt/match dùng. Không giảm quantity dưới phần đã nhận. |
| Endpoint amend scalar cũ | Chỉ dùng PO legacy hoặc một dòng; từ chối PO nhiều dòng để tránh hiểu header là toàn bộ chứng từ. |
| Receipt options/preview/post | Thêm `poLineId`; PO nhiều dòng bắt buộc chỉ rõ dòng, một dòng được infer duy nhất. Preview/tolerance/cost/received qty tính theo dòng đã chọn. Post cập nhật đúng dòng; PO chỉ `received` khi mọi dòng đủ lượng. Receipt giữ source line ID và stock/GRNI vẫn nguyên tử trong transaction hiện có. |
| Matching | Chọn hoặc lấy source line từ receipt. Chặn receipt chưa posted, receipt của PO/dòng khác, hoặc two-way có receipt. So giá/lượng theo dòng nguồn và currency minor unit; không dùng giá dòng đầu cho mọi item trùng nhau. |

Route mới: `/purchasing/orders/new` và `/purchasing/orders/:orderId/edit`, cùng list có line details/link. Editor giữ decimal strings, thêm/xóa dòng, hiện base UOM và tổng đã lưu, lỗi/pending/unknown; retry giữ intent/key, DirtyGuard bảo vệ điều hướng. UI receipt chọn dòng trước UOM/preview. UI matching chọn dòng, lọc receipt đúng nguồn và khóa dữ liệu khi kết quả mutation chưa rõ.

Quyền server: create/view/amend/approve dùng permission PUR-03 hiện có; approval chặn maker và state khác `submitted`. Receipt lookup/preview cần `pur.order.view` + `pur.receipt.post`; post dùng `pur.receipt.post`, SOD-09. Nhận định warehouse ABAC “đã có” ở record ban đầu chưa đúng với inventory adapter; [bước atomic receipt](S1-WP09-ATOMIC-RECEIPTS.md) đã bổ sung evaluator tại biên ghi/replay/list/get. Matching cần `pur.invoice.match` + **`ap.invoice.view`** để đọc nguồn hóa đơn; không tự cấp thêm grant. Mất quyền/scope fail-closed theo error contract hiện tại.

## Sửa nguồn hóa đơn và precision

Rà source phát hiện matching tin `invoiceAmount` từ client; UI so tổng có VAT với đơn giá PO chưa VAT. Nay server đọc/khóa hóa đơn AP trong tenant/company hiện tại, kiểm supplier, currency, subtotal và state chưa posted; ID ngoài scope → 404, thiếu quyền → 403, sai nguồn/amount → validation. UI gửi subtotal, hiển thị VAT/gross riêng. Không ghi AP từ Purchasing, không tạo journal khi matching.

`PurchasingMath.ComputeAmount` nhân bằng scaled `BigInteger`, half-up theo currency minor unit rồi kiểm numeric(28,8); dùng chung cho PO, receipt preview, transaction amount của ReceiptAccounting và expected match amount. Không mất cents của USD hoặc precision trung gian. FX functional valuation vẫn theo accounting policy hiện có. Amount và quantity qua API luôn là decimal strings.

Lock: idempotency của runner; receipt chuẩn bị/khóa kỳ trước PO/source, đọc lại UOM policy, stock rồi numbering/posting. Match khóa PO trước khi ghi source reference và đọc hóa đơn AP `FOR SHARE`, để amend đọc lại reference flag sau commit. CAS PO version bảo vệ cập nhật lượng từng dòng. Audit và idempotency completion giữ transaction hiện có; outbox receipt thêm source line ID, không publish trước commit.

## Migration, fixture và khôi phục

- `V0034__purchase_order_lines.sql`: bảng company-scoped `purchase_order_line`, ENABLE/FORCE RLS, PK/FK/index scope-bound, line number unique deferred, quantity precision, exact rounded line total. Trigger khóa parent và bảo vệ source identity/received quantity; receipt/match có `po_line_id` FK và source guard.
- Thêm FK match → AP invoice theo tenant/company. Dữ liệu legacy orphan nếu có phải được đối soát trước apply/verification; không backfill hoặc tự làm FK pass bằng cách bịa invoice.
- PO legacy giữ `Lines=[]`; receipt/match legacy giữ source line null. Không suy lịch sử từ master hiện tại. Chặn đổi legacy PO thành line model nếu đã có lượng nhận **hoặc bất kỳ receipt/match reference**.
- Fixture synthetic mới có hai dòng cùng item nhưng khác ID/giá/ngày giao cho mỗi PO; draft receipts nối dòng cụ thể. Không thêm stock/journal hoặc posted data giả. Các approved/draft fixture states vẫn được ghi rõ là synthetic, chưa load/chưa nghiệm thu.
- Migration chưa apply. Giữ additive schema/source snapshots khi rollback ứng dụng; writer cũ không hiểu source line không được dùng để post PO mới bằng cách tắt guard/drop cột. Cần phiên bản ứng dụng tương thích hoặc khóa luồng mới trong quy trình khôi phục được duyệt; không có deploy/production action trong task này.

## Bằng chứng tĩnh và việc còn lại

`PurchasingPolicyChecks` đã chuẩn bị: dòng trùng item khác giá/ngày/ID; duplicate/foreign ID và >100 lines; precision; preview không chọn/sai dòng; nhận từng dòng và kết thúc toàn PO; source mismatch receipt/PO/line; invoice không tồn tại/sai supplier/currency/net amount/thiếu quyền; referenced-line removal/price/change-below-received; cents và amount midpoint/large intermediate. **Chỉ compile, chưa chạy assertion.**

Kết quả lệnh cuối task ghi tại `release-state.json` → WP-09 → `purchase_lines_remediation`; build/typecheck/lint/format và các parser tĩnh không chứng minh SQL grammar/FK/trigger/RLS, concurrency, browser/a11y hoặc gate pass.

| Kiểm tra static cuối task | Kết quả |
|---|---|
| `dotnet build src/backend/Erp.slnx -c Release --no-restore -warnaserror` | Exit 0, 6 projects, 0 warning/error. |
| `dotnet build tests/Erp.Configuration.Checks/Erp.Configuration.Checks.csproj -c Release --no-restore -warnaserror` | Exit 0, 0 warning/error; không chạy assertions. |
| `dotnet format <solution/check-project> --verify-no-changes --no-restore` | Cả hai exit 0. |
| `npm.cmd run typecheck`, `npm.cmd run lint`, `npm.cmd run build` tại `src/web` | Tất cả exit 0; entry gzip 84,23 kB, PO editor 2,76 kB, receipt 2,85 kB, matching 2,62 kB; không chunk warning. |
| `node tools/harness/check-migrations.mjs` | Exit 0; 34 migrations/162 tables/0 errors; Squawk skipped. |
| `node tools/harness/check-fixtures.mjs` | Exit 0; 3 files/55 INSERT statements/55 trong 162 tables targeted/107 chưa targeted/0 errors. |
| `node tools/harness/check-permission-seed.mjs` | Exit 0; 485 registered keys, không wildcard/role grants. |
| `node tools/harness/traceability.mjs --release S1 --require-complete` | Exit 0; 123/123 IDs, 604 source files; không phải capability acceptance. |

**Còn thiếu:** receipt hiện ghi một dòng nguồn mỗi chứng từ, chưa chọn/post nhiều dòng trong một receipt nguyên tử. Matching theo dòng chưa hoàn tất phân bổ hóa đơn AP nhiều dòng và liên kết match/hold → AP posting/payment; cần tiếp tục implement/đối chiếu, không chỉ chờ runtime test. Tiếp tục service acceptance và các khoảng trống UX-01/03/04/05, rà toàn bộ 123 ID S1 theo SEQ-03 rồi mới WP-10. Human usability, legal/country-pack/vendor/production gates vẫn pending; không thu nhỏ scope hoặc báo S1 code complete.

Cập nhật tiếp 10/12: [atomic receipt nhiều dòng](S1-WP09-ATOMIC-RECEIPTS.md) đã implement phần còn thiếu về nhiều dòng; các snapshot static trong bảng trên thuộc bước PO-lines trước đó. AP/matching, service acceptance và evidence release vẫn pending.
