# S1 WP-09 — AP Invoice Posting (PM-022), Cash Release (CAS-02) & UX-01/03/04/05 Remediation

Ngày 21/12/2026, Asia/Saigon. Release S1, `WP-09`; trạng thái `implemented_tests_pending`.

## Phạm vi, căn cứ và quyền

- **ID:** `AP-01`, `AP-02`, `CAS-02`, `FIN-04`, `PUR-05`, `SAL-02`, `WFL-01`, `FIN-07`, `UXD-01/02/03/05/09/10`, `REQ-BIZ-09`.
- **Tenant / Company & quyền:** mọi truy vấn, khóa nguồn, posting và giảm công nợ giữ `tenant_id` / `company_id` và RLS hiện hành. Không thêm role grant hay quyền mới; giữ nguyên `ap.invoice.post`, `cas.payment.create/approve/release`, `fin.report.export`, `pur.invoice.match/approve_exception`, `wfl.request.approve/reject`.
- **Tác động kế toán:**
  - `PM-022` (`ApInvoiceAccounting.cs` + `ApInvoiceService.PostInvoiceAsync`): máy chủ tự resolve sổ cái primary, khóa kỳ GL + phân hệ `AP`, từ chối `TT58` fail-closed (`LEGAL_BINDING_NOT_APPROVED`), đọc mapping `PM-022` đã duyệt độc lập và `coa_account_role_binding` đang hiệu lực, tất toán `GRNI` theo `functional_amount`/`base_quantity` gốc của receipt đã ghi sổ, hạch toán chênh lệch giá/tỷ giá, thuế GTGT đầu vào và công nợ phải trả `ap_control` cân bằng tuyệt đối (`Σ Nợ = Σ Có`). Bỏ qua mọi `PostingLine` tự gửi từ client.
  - `PM-030` / `PM-050` (`TreasuryAccounting.cs` + `TreasuryPaymentService.ReleasePaymentAsync`): khi thủ quỹ độc lập release thanh toán (`SOD-04`), máy chủ khóa kỳ GL + `CAS` (+ `AP` nếu gắn hóa đơn), tạo bút toán cân bằng (`Nợ ap_control / Có cash_account.gl_account_id` cho `PM-030`, hoặc cặp tài khoản theo `PM-050`), lưu `journal_id` trên `treasury.cash_payment` và trừ `payables.supplier_invoice.open_amount` trong cùng transaction ACID.
  - **Chống đặt chỗ/trả trùng giữa nhiều phiếu chi (`CAS-02`):** `TreasuryStore.GetApInvoiceForPaymentAsync` tính tổng `reserved_amount` của các phiếu chi `draft`/`approved` khác đang gắn cùng `ap_invoice_id` sau khi khóa `FOR UPDATE`, kiểm `amount <= AvailableAmount` ở cả tạo, duyệt và release.

## Hoàn thiện hợp đồng UX-01 / UX-03 / UX-04 / UX-05

- **UX-01 (`NewSalesOrderPage.tsx`):** bổ sung `useDirtyGuard` bảo vệ bản nháp chưa lưu khi điều hướng/đổi công ty; định dạng số tiền theo `formatDecimal` đa ngôn ngữ.
- **UX-03 (`ThreeWayMatchingPage.tsx` & `apApi.ts`):** tải chi tiết hóa đơn qua `getApInvoice` (không phụ thuộc trang đầu của danh sách), hỗ trợ chọn từng dòng phân bổ (`invoice.lines` / `supplierInvoiceLineId`) với tự điền PO/PO line/receipt và net amount tương ứng; Việt hóa/đa ngôn ngữ nhãn cột.
- **UX-04 (`ApprovalInboxPage.tsx`):** bổ sung bộ lọc trạng thái (`pending`/`approved`/`rejected`), định dạng số tiền và thời điểm gửi duyệt qua `formatMoney`/`formatDate` đa ngôn ngữ, giữ link step-up MFA khi vượt ngưỡng N1.
- **UX-05 (`TrialBalancePage.tsx`):** đa ngôn ngữ hóa toàn bộ tiêu đề cột/tổng cộng và định dạng số liệu theo locale; bổ sung nút xuất CSV theo quyền `fin.report.export` với chống formula injection (`^[=+\-@\t\r]` thêm tiền tố `'`).

## Kiểm chứng chuẩn bị

- `ApPolicyChecks.cs`: cấu hình `IApInvoiceAccounting` stub, kiểm chặn hóa đơn đang hold và tự gỡ hold (`SOD`).
- `TreasuryApPaymentChecks.cs` & `CasStoreStub.cs`: bổ sung ca kiểm chống tạo phiếu chi thứ hai vượt phần khả dụng (reservation anti-double-pay), kiểm sinh `JournalId` khi release và giảm `OpenAmount` về `0`.
- Static verification (xem `release-state.json`): không chạy runtime test, không apply migration hoặc load fixture trước khi toàn S1 đủ điều kiện `WP-10` theo `SEQ-01`.
