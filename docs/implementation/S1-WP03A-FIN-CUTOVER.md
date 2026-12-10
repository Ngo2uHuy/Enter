# WP-03A — hoàn thiện lõi sổ cái và số dư đầu kỳ/cutover (FIN-04/05/08/09/17/18/19/20/21, INT-11)

Ngày 08/12/2026, Asia/Saigon. Scope: đợt đầu của **WP-03**, hoàn thiện toàn bộ capability `FIN` còn lại của S1 (`FIN-04` ánh xạ ghi sổ tự động, `FIN-05` bút toán định kỳ/trích trước, `FIN-08` lưu chuyển tiền tệ, `FIN-09` đánh giá lại tỷ giá cuối kỳ, `FIN-17` BCTC mẫu VN TT99/TT133/TT58 fail-closed, `FIN-18` kết chuyển 911→421, `FIN-19` sổ chi nhánh phụ thuộc & đối chiếu 136/336, `FIN-20` quy đổi BCTC sang VND, `FIN-21` dự phòng) cùng `INT-11` (số dư đầu kỳ & chuyển đổi SME). Không xây màn hình `/finance/trial-balance` (`UX-05`, đang chờ human formative `G0-ux`); chưa chạy runtime verification theo `SEQ-01`.

## Quyết định trước implementation

- **FIN-04/05/08/09 (`finance.posting_mapping_rule`, `recurring_template`, `cashflow_policy`, `fx_revaluation_run`)**: company-scoped có `FORCE RLS`. `FIN-04` quản trị mapping event → account role theo chế độ `TT99`/`TT133`/`TT58` với duyệt độc lập và chặn kích hoạt `TT58` bằng `LEGAL_BINDING_NOT_APPROVED`. `FIN-05` thực thi mẫu định kỳ idempotent qua `IPostingService` (`posting_source_registry`). `FIN-08` quản trị phương pháp LCTT trực tiếp/gián tiếp. `FIN-09` áp `FinanceExtendedMath.ComputeFxRevaluation` (buy cho tài sản, sell cho nợ phải trả, Q3/Q4, PM-112..114) và kiểm soát giới hạn làm tròn Q8 (`PM-124`).
- **FIN-17/18/19/20/21 (`finance.statutory_report_run`, `closing_entry_run`, `interbranch_transaction`, `report_translation_run`, `provision_entry`)**: company-scoped có `FORCE RLS`. `FIN-17` chặn fail-closed `TT58` bằng `LEGAL_BINDING_NOT_APPROVED` (`VN-F06`), lưu snapshot SHA-256 và duyệt độc lập cho `TT99`/`TT133`. `FIN-18` tính kết chuyển 911→421 (`Ending911Balance == 0`, F8/PM-115..119), yêu cầu `step-up MFA` cho kết chuyển cuối năm và ghi sổ idempotent qua `IPostingService`. `FIN-19` quản trị giao dịch nội bộ giữa hai chi nhánh khác nhau và xác nhận đối chiếu 136/336. `FIN-20` thực hiện phép quy đổi báo cáo sang VND theo 3 loại tỷ giá (closing/average/historical, PM-122) — **không tạo journal**, chênh lệch trình bày trong vốn chủ sở hữu. `FIN-21` quản trị trích lập dự phòng với duyệt độc lập và ghi sổ qua `IPostingService`.
- **INT-11 (`integration.cutover_batch`, `integration.cutover_detail_item`)**: company-scoped có `FORCE RLS`, trigger `integration.guard_locked_cutover_detail()` chặn sửa chi tiết khi lô đã khóa. Áp đúng `Q9` / `PM-120` / `PM-121` / `VN-F03`: GL opening nhập đủ một lần cân bằng tuyệt đối (`Dr == Cr > 0`, không `OB-CLR`), chi tiết phân hệ `AR/AP/INV/AST/ADV/TAX` **không post GL lần hai** mà đối soát bắt buộc bằng tổng control accounts trước khi duyệt độc lập (`approved_by ≠ prepared_by`) và khóa; mở khóa cần `step-up MFA` + người độc lập (`SOD-10`).

## Code, UI và Deferred Policy Checks

- Migrations: `V0020__finance_extended.sql` (9 bảng `finance.*`, `FORCE RLS`), `V0021__cutover_opening.sql` (2 bảng `integration.cutover_*`, `FORCE RLS`, trigger `guard_locked_cutover_detail`), `V0008__permission_registry.sql` (**178 explicit registered keys**, +44 key cho `fin.*` và `int.cutover.*`).
- Backend: `FinancePermissions`, `FinanceModule`, `FinanceExtendedContracts`, `FinanceExtendedMath`, `IFinanceExtendedStore`, `FinanceOperationsService`, `FinanceReportingAndCloseService`, `FinanceProvisionService`, `FinanceExtendedStore` (+ partials `FxAndCash`, `Reports`, `Branch`, `Provisions`), `FinanceExtendedEndpoints`, `FinanceReportingEndpoints`, `FinanceTranslationAndProvisionEndpoints`; `CutoverPermissions`, `CutoverContracts` (`CutoverRules`), `CutoverAdministration`, `CutoverStore`, `CutoverEndpoints`.
- Deferred suite: `tests/Erp.Configuration.Checks/FinanceExtendedPolicyChecks.cs`, `FinExtStoreStub.cs`, `CutoverPolicyChecks.cs` (gồm kiểm tra Q8 rounding bound, F2 FX revaluation `-280.000`, F8 closing 911=0, FIN-20 VND translation, VN-F06 TT58 fail-closed, VN-F03 GL cân + đối soát control accounts + duyệt độc lập), nối vào `Program.cs` (chỉ compile).
- Web: 13 route `FIN` (trừ `/finance/trial-balance` UX-05 giữ `blockedBy: 'G0-ux'`) và `integration/cutover` lazy-loaded (`JournalsPage`, `PostingsPage`, `RecurringPage`, `CashFlowAndFxPages`, `StatutoryReportsPage`, `ClosingAndBranchPages`, `TranslationAndProvisionsPages`, `CutoverPage`) kèm i18n `vi`/`en` và `Idempotency-Key`.

## Bằng chứng kiểm tra tĩnh ngày 08/12/2026

| Check | Kết quả |
|---|---|
| `dotnet build src/backend/Erp.slnx -c Release --no-restore` | Exit 0, 6 project, 0 warning/error |
| Compile `tests/Erp.Configuration.Checks` Release | Exit 0, 0 warning/error; chỉ compile, không chạy assertions |
| `dotnet format --verify-no-changes` (solution & suite) | Cả hai exit 0 |
| Web `tsc --noEmit`, `eslint`, `vite build` | Đều exit 0; chunks mới gzip 0,74–1,60 KB, entry gzip 225,72 KB; Vite còn cảnh báo chunk >500 KB |
| `check-permission-seed.mjs` | Exit 0, 178 explicit registered keys |
| `check-migrations.mjs` | Exit 0, 21 migration/96 bảng/0 lỗi; Squawk skipped |
| `check-workflows.mjs` | Exit 0, không có bước runtime test |
| `traceability.mjs --release S1` | Exit 0, 54/123 ID có code/schema reference (365 file quét), 69 thiếu; không phải capability accepted |

## Phần còn lại của WP-03

- Tiếp tục **WP-03B**: Công nợ phải thu `AR` (`AR-01..04`), Công nợ phải trả `AP` (`AP-01..05/09/10`), Tiền mặt & ngân hàng `CAS` (`CAS-01..06/11`).
- Sau đó **WP-03C**: Thuế & HĐĐT `TAX` (`TAX-02..06/09..12`) và Tài sản cố định / CCDC `AST` (`AST-01..04/06/09`).
- Giữ nguyên S1 112 full + 11 slices, `UX-01..05` chờ `G0-ux`, `code_complete=false`, `runtime_tests_allowed=false`, `production_authorized=false`.
