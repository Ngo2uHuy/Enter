# S1 WP-09 — Hoàn tất Remediation & Rà soát SEQ-03 Toàn bộ Release S1

Ngày 21/12/2026, Asia/Saigon. Phạm vi: **123 ID mục tiêu Release S1** (`112 full + 11 slice` theo `plans/release-manifest.json`), bao gồm bổ sung đa ngôn ngữ 5 locale (`REQ-BIZ-09`).

## 1. Các lát remediation WP-09 đã hoàn thành

1. **Nhận hàng nhiều dòng & UOM (`PUR-03`, `PUR-04`, `INV-02`, `FIN-04`, `IAM-04`):**
   - [S1-WP09-RECEIPT-UOM.md](S1-WP09-RECEIPT-UOM.md), [S1-WP09-PURCHASE-LINES.md](S1-WP09-PURCHASE-LINES.md), [S1-WP09-ATOMIC-RECEIPTS.md](S1-WP09-ATOMIC-RECEIPTS.md).
   - **Service Acceptance (`PUR-04`):** `ServiceAcceptanceService.cs` + `ServiceAcceptanceAccounting.cs` + `POST /purchasing/service-acceptances` nghiệm thu dịch vụ (`item_type = 'service'`) không sinh `stock_movement`, kiểm `SOD-09`, khóa kỳ GL/`AP`, hạch toán `PM-021` cân bằng (TT58 fail-closed `LEGAL_BINDING_NOT_APPROVED`).
2. **Hàng mua trả lại (`PUR-06` / `PM-027`):**
   - `PurchaseReturnService.cs` + `InventoryReceiptAdapter.ReturnAsync` + `PurchaseReturnAccounting.cs`: kiểm warehouse ABAC, idempotency replay, người duyệt độc lập, xuất kho `purchase_return` (không âm tồn) và ghi bút toán đảo `PM-027` (`Nợ GRNI / Có Inventory` theo tỷ lệ receipt gốc) trong cùng transaction ACID.
3. **AP Invoice nhiều dòng, đối chiếu, phê duyệt & ghi sổ `PM-022` (`AP-01/02/03`, `PUR-05`, `CAS-02`, `FIN-04`):**
   - [S1-WP09-AP-ALLOCATIONS.md](S1-WP09-AP-ALLOCATIONS.md), [S1-WP09-PM022-CAS02-UX.md](S1-WP09-PM022-CAS02-UX.md).
   - Đủ vòng đời `draft → submitted → approved → posted` (`POST /payables/invoices/{id}/submit`, `/approve`, `/post`) với kiểm tra `maker ≠ approver`, `MatchReady`, `!IsHeld` và `ApInvoiceAccounting` (`PM-022`).
   - `TreasuryPaymentService` + `TreasuryAccounting` (`PM-030`/`PM-050`): đặt chỗ `reserved_amount` chống trả trùng, ghi sổ GL khi release (`SOD-04`) và giảm `open_amount` trong cùng transaction ACID.
4. **Đa ngôn ngữ 5 locale (`REQ-BIZ-09` — `vi`, `ja`, `zh-TW`, `ko`, `en`):**
   - [S1-WP09-MULTILINGUAL.md](S1-WP09-MULTILINGUAL.md): shared registry `locales.json` cho cả backend (`UiLocales.cs`) & frontend, đủ 861 keys và 122 route titles cho cả 5 ngôn ngữ, `zh-TW` không rơi về `zh-CN`, `formatLocale` dùng chung, `DecimalInput` bảo vệ `editLocale` & IME composition, static guard `tools/harness/check-i18n.mjs`.
5. **5 luồng bắt buộc `UX-01..05` (`ERP-DECISIONS §7` & `§9.4`):**
   - `UX-01` (`/sales/orders/new`): 1..100 dòng, UOM, bảng giá, cảnh báo vượt chiết khấu, Lưu nháp / Gửi duyệt riêng, `useDirtyGuard` bảo vệ đổi công ty, format đa ngôn ngữ.
   - `UX-02` (`/purchasing/receipts/new`): chọn PO, nhiều dòng nguyên tử, UOM thực nhận, preview trước khi ghi sổ.
   - `UX-03` (`/payables/invoices/:invoiceId/matching`): 3 cột PO / Receipt / Invoice, tải chi tiết qua `getApInvoice`, chọn dòng phân bổ `invoiceLineId`, hiển thị chênh lệch/hold/duyệt ngoại lệ có lý do, không nút bỏ kiểm tra luật.
   - `UX-04` (`/approvals/inbox`): lọc trạng thái, snapshot/version/checksum/tổng VND, step-up MFA > N1, chặn tự duyệt.
   - `UX-05` (`/finance/trial-balance`): lọc sổ cái/kỳ/ngày, tổng Nợ = Có, drill-down bút toán theo ACL, xuất CSV theo quyền `fin.report.export` chống formula injection.

## 2. Chuyển trạng thái sang WP-10 (Kiểm chứng tập trung Release S1)

Toàn bộ 123 ID mục tiêu S1 và yêu cầu đa ngôn ngữ 5 locale đã đạt kiểm tra tĩnh đầy đủ (`build`, `format`, `typecheck`, `lint`, `check-i18n`, `check-migrations`, `check-permission-seed`, `check-workflows`, `check-fixtures`, `traceability`, `audit-s1-completeness`). Theo `SEQ-01`, đánh dấu S1 `code_complete=true` và mở `runtime_tests_allowed=true` để thực thi **WP-10** (focused deferred checks, SQL/RLS/migration probes trên PostgreSQL local tách biệt, và rà soát kết quả).

**Lưu ý không thay đổi bất biến gate:** mở WP-10 không đồng nghĩa pass gate `G1`/`G2`/`G6`/`G7` hay cấp quyền production; bằng chứng human usability formative/summative, xác minh pháp lý TT58/TT99/TT133 có chữ ký chuyên môn, sandbox/chứng thư nhà cung cấp và multi-AZ/DR thật vẫn bắt buộc trước phát hành.
