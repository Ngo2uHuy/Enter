# WP-04 — kho & giá vốn, mua hàng P2P và bán hàng O2C (INV-01..06/13, PUR-01/03..06, SAL-01..07)

Ngày 08/12/2026, Asia/Saigon. Scope: toàn bộ **WP-04** của release S1 gồm `INV` (`INV-01..06`, `INV-13`), `PUR` (`PUR-01`, `PUR-03..06`) và `SAL` (`SAL-01..07`). Giữ nguyên `/sales/orders/new` (`UX-01`), `/purchasing/receipts/new` (`UX-02`) và `/payables/invoices/:invoiceId/matching` (`UX-03`) ở trạng thái `blockedBy: 'G0-ux'`; chưa chạy runtime verification theo `SEQ-01`.

## Quyết định trước implementation

- **INV (`inventory.stock_balance`, `stock_movement`, `movement_source_registry`, `stock_reservation`, `cost_layer`, `cost_book_policy`, `cost_run`, `stock_transfer`, `stock_adjustment`, `physical_count`, `transfer_document`)**: company-scoped có `FORCE RLS`. `inventory.stock_movement` phân vùng tháng theo `posting_date` (`platform.ensure_monthly_date_partitions`, ADR-007/BLUEPRINT §6), bất biến (chỉ cấp `SELECT, INSERT` cho `erp_app`) và chống ghi trùng nguồn xuyên partition qua `movement_source_registry`. `INV-01` che `TotalValue` và `MovingAvgCost` mặc định khi thiếu `inv.stock.view_value`. `INV-02/06` (`InventoryCostingMath`, `ALG-03`, `ALG-04`, `F4`, `PM-047`, `Q2`) chặn tồn âm, hỗ trợ bình quân di động, FIFO theo lớp `(posting_date, seq)`, bình quân cuối kỳ (phần dư giữ lại trên tồn cuối) và recost-forward idempotent. `INV-03` áp `Q7` (ship đưa vào `in_transit`, chỉ tăng tồn kho đích khi người nhận độc lập `received_by ≠ shipped_by` xác nhận). `INV-04/05` tách `SOD-07` và `SOD-04` (`maker ≠ approver ≠ poster`). `INV-13` phát hành PXK kiêm VCNB điện tử số liên tục qua `INumberingService` và idempotent theo `request_ref`.
- **PUR (`purchasing.purchase_requisition`, `purchase_order`, `goods_receipt`, `invoice_match`, `purchase_return`)**: company-scoped có `FORCE RLS`. `PUR-01/03` tách người lập và người duyệt; sửa đổi PO (`AmendAsync`) tăng `revision_no` và buộc tái duyệt. `PUR-04` kiểm tolerance PO (`PurchasingMath.EnsureWithinReceiptTolerance`) và tách `SOD-09` (người nhận hàng ≠ người lập PO). `PUR-05` chỉ đối chiếu 2/3 chiều + `held` khi lệch và duyệt ngoại lệ độc lập — **không sinh bút toán GL** (giữ nguyên `AP-01` là chủ duy nhất ghi sổ hóa đơn NCC). `PUR-06` chặn trả vượt số lượng còn lại trên phiếu nhận hàng gốc với duyệt độc lập.
- **SAL (`sales.price_list`, `sales_quote`, `sales_order`, `credit_check`, `sales_delivery`, `invoice_request`, `sales_return`)**: company-scoped có `FORCE RLS`. `SAL-01/03` kiểm hạn hiệu lực báo giá (`sal.quote.expired`) và trần chiết khấu bảng giá (`SalesMath.ComputeLineTotals`, fixture `F1`). `SAL-02` tái duyệt bắt buộc khi sửa đơn đã duyệt. `SAL-04` tạm giữ khi vượt hạn mức hoặc có nợ quá hạn, duyệt ngoại lệ có hạn và tách người lập đơn/kiểm tra. `SAL-05` theo dõi giao từng phần/backorder (`remaining_qty = ordered - delivered`, chặn giao vượt) và tách hàng gửi bán 157 (`control_transferred = false`, `PM-013`). `SAL-06` tạo yêu cầu xuất hóa đơn idempotent theo `request_ref` (số pháp lý thuộc `TAX-12`, công nợ thuộc `AR-01`). `SAL-07` chặn trả vượt số đã giao với phê duyệt độc lập.

## Code, UI và Deferred Policy Checks

- Migrations: `V0027__inventory_core.sql` (schema `inventory`, 11 bảng, `stock_movement` phân vùng tháng, `FORCE RLS`), `V0028__purchasing_core.sql` (schema `purchasing`, 5 bảng, `FORCE RLS`), `V0029__sales_core.sql` (schema `sales`, 7 bảng, `FORCE RLS`), `V0008__permission_registry.sql` (**441 explicit registered keys**, +95 key).
- Backend: Inventory (`InventoryPermissions`, `InventoryPermissionModule`, `InventoryContracts`, `InventoryCostingMath`, `IInventoryStore`, 6 application services, `InventoryStore*`, `InventoryEndpoints`, `InventoryOpsEndpoints`, `InventoryAdjCountEndpoints`), Purchasing (`PurchasingPermissions`, `PurchasingPermissionModule`, `PurchasingContracts`/`PurchasingMath`, `IPurchasingStore`, 5 application services, `PurchasingStore*`, `PurchasingEndpoints`, `PurchasingOpsEndpoints`), Sales (`SalesPermissions`, `SalesPermissionModule`, `SalesContracts`/`SalesMath`, `ISalesStore`, 7 application services, `SalesStore*`, `SalesEndpoints`, `SalesFulfillmentEndpoints`).
- Deferred suite: `tests/Erp.Configuration.Checks/` bổ sung `InventoryPolicyChecks*`, `PurchasingPolicyChecks`, `SalesPolicyChecks` (+ store stubs), nối vào `Program.cs` (chỉ compile).
- Web: 19 route lazy-loaded cho trọn bộ `inventory/*`, `purchasing/*` và `sales/*` (giữ `UX-01`, `UX-02`, `UX-03` blocked bởi `G0-ux`), đầy đủ i18n `vi`/`en` và `Idempotency-Key`.

## Bằng chứng kiểm tra tĩnh ngày 08/12/2026

| Check | Kết quả |
|---|---|
| `dotnet build src/backend/Erp.slnx -c Release --no-restore` | Exit 0, 6 project, 0 warning/error |
| Compile `tests/Erp.Configuration.Checks` Release | Exit 0, 0 warning/error; chỉ compile, không chạy assertions |
| `dotnet format --verify-no-changes` (solution & suite) | Cả hai exit 0 |
| Web `tsc --noEmit`, `eslint`, `vite build` | Đều exit 0; chunks mới gzip 0,83–1,66 KB, entry gzip 239,62 KB; Vite còn cảnh báo chunk >500 KB |
| `check-permission-seed.mjs` | Exit 0, 441 explicit registered keys |
| `check-migrations.mjs` | Exit 0, 29 migration/146 bảng/0 lỗi; Squawk skipped |
| `check-workflows.mjs` | Exit 0, không có bước runtime test |
| `traceability.mjs --release S1` | Exit 0, 106/123 ID có code/schema reference (546 file quét), 17 thiếu; không phải capability accepted |

## Bước tiếp theo

- **WP-04** hoàn tất ở mức `implemented_tests_pending` (chờ runtime verification tại WP-10).
- Chuyển sang hoàn tất **17 ID cuối cùng của S1**: `GRC-09`, `INT-01`, `OPS-02/03/04/06/08` và `UXD-01..05/08..12` để đạt **123/123 ID S1**, sau đó kiểm toán hoàn thiện WP-09.
- Giữ nguyên S1 112 full + 11 slices, `UX-01..05` chờ `G0-ux`, `code_complete=false`, `runtime_tests_allowed=false`, `production_authorized=false`.
