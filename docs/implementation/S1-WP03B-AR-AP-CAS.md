# WP-03B — công nợ phải thu, công nợ phải trả và quỹ/ngân hàng (AR-01..04, AP-01..05/09/10, CAS-01..06/11)

Ngày 08/12/2026, Asia/Saigon. Scope: đợt hai của **WP-03**, hoàn thiện toàn bộ `AR` (`AR-01..04`), `AP` (`AP-01..05`, `AP-09`, `AP-10`) và `CAS` (`CAS-01..05`, lát S1 `CAS-06`, `CAS-11`). Không động tới `/payables/invoices/:invoiceId/matching` (`UX-03`, đang chờ `G0-ux`); chưa chạy runtime verification theo `SEQ-01`.

## Quyết định trước implementation

- **AR (`receivables.customer_invoice`, `customer_receipt`, `receipt_allocation`, `customer_note`)**: company-scoped có `FORCE RLS`. `AR-01` ghi sổ hóa đơn bán qua `IPostingService` và mở số dư `open_amount`. `AR-02` phân bổ một phần thu tiền và quản lý `unapplied_amount`, chặn phân bổ vượt tiền chưa phân bổ hoặc số mở hóa đơn. `AR-03` bắt buộc tham chiếu hóa đơn gốc và chặn `credit_note` vượt tổng hóa đơn gốc. `AR-04` (`ArAgingMath.ComputeAsOf`, `ALG-14`) tính tuổi nợ theo ngày cutoff, không bị thay đổi bởi thu tiền phát sinh sau ngày as-of.
- **AP (`payables.supplier_invoice`, `supplier_prepayment`, `supplier_note`, `employee_advance`, `expense_claim`, `inbound_invoice`)**: company-scoped có `FORCE RLS`. `AP-01` chống trùng `(party_id, supplier_invoice_no)` và là chủ duy nhất ghi sổ hóa đơn NCC; chặn ghi sổ hóa đơn đang `is_held`/`exception_hold`. `AP-02` tách người gỡ hold khỏi người lập hóa đơn (`iam.sod.same_actor`). `AP-03` chặn bù trừ trả trước vượt số còn lại hoặc số mở hóa đơn. `AP-09` chặn cấp tạm ứng 141 mới khi nhân viên còn tạm ứng quá hạn chưa thanh toán và chặn tự duyệt (`approved_by ≠ created_by && approved_by ≠ employee_user_id`). `AP-10` (`ApComplianceRules.EvaluateInboundDeductibility`, NĐ181/2025) kiểm trạng thái MST người bán và ngưỡng thanh toán không dùng tiền mặt từ 5 triệu VND cộng dồn cùng NCC trong ngày.
- **CAS (`treasury.cash_account`, `cash_payment`, `cash_transfer`, `bank_statement_line`, `payment_batch_export`, `bank_loan`)**: company-scoped có `FORCE RLS`. `CAS-01` che số tài khoản ngân hàng mặc định (`last4`) khi thiếu `cas.signer.configure`. `CAS-02` tách cứng 3 bước tạo → duyệt (`approved_by ≠ created_by`) → release (`released_by ≠ approved_by`, `SOD-04`) và chặn hóa đơn AP đang hold vào đề nghị chi. `CAS-04/05` chống trùng sao kê theo `line_hash` và áp `SOD-06` (người release tiền không được đối chiếu ngân hàng). `CAS-06` xuất manifest SHA-256 bất biến cho các lệnh chi đã duyệt với `step-up MFA`, giữ trạng thái `exported_unpaid` (không tự đánh dấu đã thanh toán). `CAS-11` (`TreasuryMath.ComputeInterestAccrual`) tính dồn tích lãi vay decimal theo cơ sở 360/365 ngày.

## Code, UI và Deferred Policy Checks

- Migrations: `V0022__receivables_core.sql` (schema `receivables`, 4 bảng, `FORCE RLS`), `V0023__payables_core.sql` (schema `payables`, 6 bảng, `FORCE RLS`), `V0024__treasury_cash_core.sql` (schema `treasury`, 6 bảng, `FORCE RLS`), `V0008__permission_registry.sql` (**274 explicit registered keys**, +96 key kèm SoD `SOD-01`, `SOD-02`, `SOD-06`).
- Backend: AR (`ArPermissions`, `ArContracts`/`ArAgingMath`, `IArStore`, `ArService`, `ArNotesAndAgingService`, `ArStore*`, `ReceivablesEndpoints`), AP (`ApPermissions`, `ApPermissionModule`, `ApContracts`/`ApComplianceRules`, `IApStore`, `ApInvoiceService`, `ApAdvanceService`, `ApInboundInvoiceService`, `ApStore*`, `PayablesEndpoints`, `PayablesAdvanceInboundEndpoints`), CAS (`TreasuryPermissions`, `TreasuryPermissionModule`, `TreasuryContracts`/`TreasuryMath`, `ITreasuryStore`, `TreasuryAccountService`, `TreasuryPaymentService`, `TreasuryReconService`, `TreasuryBatchAndLoanService`, `TreasuryStore*`, `TreasuryEndpoints`, `TreasuryReconBatchEndpoints`).
- Deferred suite: `tests/Erp.Configuration.Checks/` bổ sung `ArPolicyChecks.cs`, `ApPolicyChecks.cs`, `ApStoreStub.cs`, `TreasuryPolicyChecks.cs`, `CasStoreStub.cs`, nối vào `Program.cs` (chỉ compile).
- Web: 18 route lazy-loaded cho trọn bộ `receivables/*`, `payables/*` (trừ `UX-03` matching bị chặn `G0-ux`) và `cash/*` (`arApi`, `apApi`, `cashApi`, `ArInvoicesReceiptsPages`, `ArNotesAgingPages`, `ApCorePages`, `EmployeeAdvancesPage`, `InboundInvoicesPage`, `CashCorePages`, `CashReconLoanPages`), đầy đủ i18n `vi`/`en` và `Idempotency-Key`.

## Bằng chứng kiểm tra tĩnh ngày 08/12/2026

| Check | Kết quả |
|---|---|
| `dotnet build src/backend/Erp.slnx -c Release --no-restore` | Exit 0, 6 project, 0 warning/error |
| Compile `tests/Erp.Configuration.Checks` Release | Exit 0, 0 warning/error; chỉ compile, không chạy assertions |
| `dotnet format --verify-no-changes` (solution & suite) | Cả hai exit 0 |
| Web `tsc --noEmit`, `eslint`, `vite build` | Đều exit 0; chunks mới gzip 0,99–1,57 KB, entry gzip 227,99 KB; Vite còn cảnh báo chunk >500 KB |
| `check-permission-seed.mjs` | Exit 0, 274 explicit registered keys |
| `check-migrations.mjs` | Exit 0, 24 migration/112 bảng/0 lỗi; Squawk skipped |
| `check-workflows.mjs` | Exit 0, không có bước runtime test |
| `traceability.mjs --release S1` | Exit 0, 72/123 ID có code/schema reference (419 file quét), 51 thiếu; không phải capability accepted |

## Phần còn lại của WP-03

- Tiếp tục **WP-03C**: Thuế & HĐĐT `TAX` (`TAX-02..06`, `TAX-09..12`) và Tài sản cố định / CCDC `AST` (`AST-01..04`, `AST-06`, `AST-09`).
- Giữ nguyên S1 112 full + 11 slices, `UX-01..05` chờ `G0-ux`, `code_complete=false`, `runtime_tests_allowed=false`, `production_authorized=false`.
