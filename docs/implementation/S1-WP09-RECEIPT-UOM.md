# S1 WP-09 — actual UOM và preview nhận hàng

Ngày 10/12/2026, Asia/Saigon. Trạng thái: `implemented_tests_pending`; S1 vẫn `wp09_remediation_in_progress`, `code_complete=false`, `runtime_tests_allowed=false`.

## Phạm vi và căn cứ

- ID: PUR-04 / UX-02, MDM-03; liên kết INV-02 và FIN-04, PM-021. REQ-BIZ-01/04/05/07/08, REQ-EXP-01, SEQ-01/03/04.
- Baseline: BP-02/03 (nguồn L02/B01/B06/C01 đã đối chiếu trong ERP-BUSINESS-PRACTICES), ERP-DECISIONS §7/9.4/9.5. Mức bằng chứng thay đổi này: source/static, chưa `verified_runtime`.
- Tenant/company bắt buộc do execution scope server xác minh. Query PO dùng cả `tenant_id` và `company_id`; item/UOM dùng tenant của PO; FK receipt–PO–warehouse giữ scope hiện tại.
- Quyền lookup/preview: `pur.receipt.post` + `pur.order.view`; post: `pur.receipt.post`, SOD-09. Nhận định ABAC đã có trong Inventory adapter ở record cũ chưa chính xác; [atomic receipt](S1-WP09-ATOMIC-RECEIPTS.md) bổ sung evaluator tại boundary. UI lấy kho với `fnd.warehouse.view`. Không thêm grant hay nới quyền.

## Hợp đồng và hành vi

| Endpoint | Hành vi |
|---|---|
| `GET /purchasing/orders/receivable?search=...&limit=...` | Chỉ PO approved/partially_received có approver, khác người lập; search literal mã PO tối đa 80 ký tự, kết quả tối đa 100, thứ tự thời gian/ID ổn định. |
| `GET /purchasing/orders/{id}/receipt-options` | PO/version, mã/tên hàng, currency scale và tối đa 100 UOM đang active có quy đổi trực tiếp về base UOM của item. |
| `POST /purchasing/receipts/preview` | Query trong read-only transaction: actual quantity/UOM/date/PO version → base quantity, remaining, maximum, after-receipt, partial/over-order/over-tolerance và giá trị dự kiến chưa VAT. Không ghi receipt/stock/journal/audit/outbox. |
| `POST /purchasing/receipts` | Thêm `uomId`, `expectedPoVersion`, `expectedUomPolicy`. Nếu gửi UOM phải gửi version/policy đã preview. Body cũ không có UOM tiếp tục được hiểu là base quantity. |

Actual quantity và factor dùng decimal string, storage `numeric(28,8)`. `ReceiptQuantityMath` dùng scaled `BigInteger` để chuyển đổi chính xác, kiểm scale của actual/base UOM và chặn overflow hoặc mất precision; không làm tròn lượng vật lý. Tolerance giữ policy half-up tại scale 8, nay tính intermediate chính xác. Preview gắn version item/UOM/base-UOM/conversion/currency scale; không thay statutory/accounting validation khi post.

Post kiểm state/SOD-09/date/tolerance, chuẩn bị accounting và khóa kỳ, khóa PO/version rồi khóa/đọc lại UOM policy trước side effect. PO hoặc policy đổi → `412`; dữ liệu lượng không hợp lệ → `422`; vượt tolerance → conflict. Giữ transaction, idempotency và lock order hiện có; không tạo receipt lần hai khi retry cùng key/payload.

UI tìm/chọn PO, chọn actual UOM/kho, preview trước post, hiện remaining/partial/tolerance/base quantity và GRNI ước tính. Đổi input xóa preview; pending/unknown khóa payload, retry dùng intent/key gốc. DirtyGuard bảo vệ điều hướng/đổi company và cảnh báo đóng tab, không lưu form vào browser storage. Chưa có durable reconciliation khi cưỡng bức đóng trình duyệt; không coi cảnh báo unload là khôi phục giao dịch sau crash.

## Snapshot, kế toán và migration

- `GoodsReceiptDto.Quantity`, `UnitCost`, PO `ReceivedQty`, matching và returns tiếp tục dùng base UOM. Inventory nhận base quantity; PM-021 vẫn Nợ inventory/Có GRNI theo accounting plan, trong cùng transaction. AP invoice không tự phát sinh.
- Snapshot mới: `uom_id`, `base_uom_id`, `received_quantity`, `conversion_factor`, `quantity_scale`, `base_quantity_scale`, `uom_policy_version`. Không tính lại snapshot từ master khi đọc.
- `V0033__receipt_uom_snapshot.sql` additive, FK tenant/UOM; CHECK đầy đủ bộ snapshot, scale và `quantity = received_quantity * conversion_factor`; receipt mới bắt buộc snapshot. Trigger giữ immutable mọi field posted ngoài các field quản lý return/state/version đã cho phép.
- Receipt legacy giữ toàn bộ snapshot null, không backfill posted history. Migration chưa apply. Nếu cần rollback sau khi ghi dữ liệu mới: giữ additive schema/snapshot và khôi phục bằng bản ứng dụng tương thích; không drop cột hoặc tắt guard để chạy writer cũ không hiểu snapshot. Mọi apply/rollback database cần verification và quyền riêng.
- Fixture draft nhận hàng cập nhật snapshot synthetic và quantity nguyên đúng precision `CAI`; không thêm journal/stock giả để lấp bảng. Fixture chưa nạp.

## Kiểm chứng

Regression cases đã chuẩn bị trong `PurchasingPolicyChecks.cs`, chưa chạy theo SEQ-01: BOX→EA; partial và over-tolerance; ngày trước PO; UOM không tồn tại; actual/base precision; overflow/tích sát giới hạn; half-up tolerance; thiếu quyền/scope; PO version cũ; UOM policy cũ hoặc đổi giữa prepare và lock; snapshot cùng stock/GRNI source.

Kết quả static cuối phiên được ghi cùng trạng thái WP-09 trong `release-state.json`. Build/format/typecheck/lint chỉ là kiểm tra tĩnh; không chứng minh runtime assertion, SQL grammar/FK/trigger/RLS hay nghiệm thu capability.

Rà formatter phát hiện whitespace có sẵn ở `SalesOrderService.cs`, `SalesStore.Lines.cs`, `SalesPolicyChecks.cs`; chỉ chuẩn hóa formatting tại các file này, không đổi logic Sales.

| Lệnh static | Kết quả 10/12/2026 |
|---|---|
| `dotnet build src/backend/Erp.slnx -c Release --no-restore -warnaserror` | Exit 0, 6 projects, 0 warning/error. |
| `dotnet build tests/Erp.Configuration.Checks/Erp.Configuration.Checks.csproj -c Release --no-restore -warnaserror` | Exit 0, 0 warning/error; chỉ compile. |
| `dotnet format <solution/check-project> --verify-no-changes --no-restore` | Cả hai exit 0 sau sửa whitespace; không chạy suite. |
| `npm.cmd run typecheck`, `npm.cmd run lint`, `npm.cmd run build` tại `src/web` | Đều exit 0. Entry gzip 83,28 kB, receipt page gzip 2,59 kB; không chunk warning. |
| `node tools/harness/check-migrations.mjs` | Exit 0, 33 migrations/161 tables/0 errors; Squawk skipped. |
| `node tools/harness/check-fixtures.mjs` | Exit 0, 3 files/54 INSERT/54 trong 161 tables/107 chưa targeted/0 errors. Không execute SQL. |
| `node tools/harness/traceability.mjs --release S1 --require-complete` | Exit 0, 123/123 IDs, 601 files; không phải capability acceptance. |

## Việc còn lại

Cập nhật tiếp ngày 10/12: [PO nhiều dòng và receipt/matching theo dòng nguồn](S1-WP09-PURCHASE-LINES.md) đã thay phần header một item bằng source lines cho PO mới. Nhận nhiều dòng trong một receipt nguyên tử vẫn chưa hoàn tất. Các kết quả static bên trên là snapshot của bước UOM trước đó, không thay bằng chứng của thay đổi tiếp theo.

PO hiện vẫn một item/header: chưa có nhiều dòng nguồn độc lập và chọn nhiều dòng còn nhận. Actual UOM/preview này chưa hoàn tất UX-02/PUR-03/04 theo SEQ-03. Tiếp tục PO/receipt line identity, các khoảng trống UX-01/03/04/05 và rà toàn bộ 123 ID S1 trước WP-10. Service acceptance, runtime isolation/concurrency/posting và browser/a11y cần đối chiếu/kiểm chứng tại gate phù hợp; không suy route count thành code complete.

Human usability, legal/country-pack/vendor và production evidence giữ pending theo các amendment đã chốt; không có commit/push/deploy hoặc quyền production mới.
