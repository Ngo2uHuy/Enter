# WP-02 — quy trình phê duyệt, nền tảng tài liệu, sổ cái/kỳ kế toán và mã thuế (WFL-01/02/04, DOC-01..04/06, FIN-01/02, TAX-01)

Ngày 08/12/2026, Asia/Saigon. Scope: hoàn thiện toàn bộ phần còn lại của **WP-02**: Workflow (`WFL-01`, lát S1 `WFL-02` ngưỡng N0/N1/N2, lát S1 `WFL-04` delegation có hạn & SoD), Document foundation (`DOC-01..04`, `DOC-06`), Finance foundation (`FIN-01` sổ cái & dimension, `FIN-02` lịch tài chính/khóa kỳ theo subledger & mở kỳ độc lập) và Tax codes (`TAX-01` + `ALG-29`). Không tự tạo bút toán kế toán; chưa chạy runtime verification theo `SEQ-01`; không xây màn hình `/approvals/inbox` (`UX-04`, chờ human formative `G0-ux`).

## Quyết định trước implementation

- **Workflow (`workflow.approval_policy`, `approval_delegation`, `approval_instance`, `approval_step`)**: company-scoped có `FORCE RLS`. `N0` khóa bằng `0` (`D1`), `N1`/`N2` mặc định `50M`/`500M` VND qua `WorkflowMath.EvaluateThresholds` (`D2`), đổi chính sách cần duyệt độc lập (`SOD-12`). Ủy quyền `WFL-04` tối đa 30 ngày (`D10`), thu hồi tức thì, cấm tự ủy quyền, áp `SOD-03` xuyên cả actor và delegator (`workflow.guard_sod_self_approval` + kiểm tra Core). Duyệt vượt `N1` yêu cầu `step-up MFA`, chặn trùng người duyệt giữa các cấp và báo conflict khi version/checksum chứng từ thay đổi.
- **Document foundation (`document.file_asset`, `template`, `rendered_snapshot`, `comment`, `task`, `signing_certificate`, `signature_request`)**: company-scoped có `FORCE RLS`. `DOC-01` kiểm allowlist MIME/extension và giới hạn 25 MB, tự động `quarantined` tệp rủi ro (chặn tải), trigger `document.guard_posted_file_asset()` chặn xóa cứng và chặn xóa mềm tệp gắn chứng từ đã ghi sổ. `DOC-02` giữ bản chụp phát hành bất biến, in lại tăng `copy_count` và gắn cờ `IsCopyWatermark` + audit. `DOC-03` kiểm thành viên mention/assign thuộc công ty hiện hành. `DOC-04` lọc ACL ẩn hoàn toàn tệp/bình luận `restricted` khi thiếu `doc.search.restricted_view`. `DOC-06` chỉ nhận `vault://`/`hsm://`/`kms://`, duyệt độc lập chứng thư, ký yêu cầu `step-up MFA` và khớp `SignerUserId`, callback chống trùng theo `callback_dedup_key`.
- **Finance foundation & Tax codes (`finance.fiscal_period_subledger`, `finance.fiscal_period_reopen_request`, `tax.tax_code`)**: company-scoped có `FORCE RLS`. `FIN-01` quản trị sổ cái (`TT99`/`TT133`/`TT58`) và dimension. `FIN-02` chặn chồng lấn kỳ, yêu cầu khóa đủ `AR/AP/INV/CAS/AST` trước khi khóa cứng GL, mở kỳ tách đề nghị và phê duyệt độc lập + step-up (`D3`, `SOD-10`). `TAX-01` quản trị mã thuế theo ngày hiệu lực/căn cứ pháp lý, duyệt độc lập, fail-closed `LEGAL_BINDING_NOT_APPROVED` khi thiếu mã thuế hợp lệ (`Q17`), kèm `TaxMath` theo `ALG-29` (`RoundingPolicy`, không `float`/`double`).

## Code, UI và Deferred Policy Checks

- Migrations: `V0017__workflow_core.sql` (4 bảng), `V0018__document_foundation.sql` (7 bảng), `V0019__fiscal_period_and_tax_codes.sql` (3 bảng), `V0008__permission_registry.sql` (134 explicit keys, +36 key).
- Backend: Workflow (`WorkflowPermissions`, `WorkflowContracts`, `ApprovalPolicyAdministration`, `ApprovalDelegationAdministration`, `ApprovalWorkflowService`, `WorkflowStore`, `WorkflowEndpoints`), Document (`DocumentPermissions`, `DocumentContracts`, `DocumentFileAdministration`, `DocumentTemplateAdministration`, `DocumentCollaborationService`, `DocumentSigningAdministration`, `DocumentStore` partials, `DocumentEndpoints`, `DocumentSigningEndpoints`), Finance & Tax (`FinancePermissions`, `LedgerAdministration`, `FiscalPeriodAdministration`, `FinanceFoundationStore` partials, `FinanceFoundationEndpoints`, `TaxPermissions`, `TaxContracts`/`TaxMath`, `TaxCodeAdministration`, `TaxCodeStore`, `TaxEndpoints`).
- Deferred suite: `tests/Erp.Configuration.Checks/` (`PolicyCheckStubs`, `WorkflowPolicyChecks`, `DocumentPolicyChecks`, `FiscalAndTaxPolicyChecks`, `TaxCodePolicyChecks`) nối vào `Program.cs` (chỉ compile trong coding).
- Web: 10 màn hình lazy-loaded (`ApprovalPoliciesPage`, `DelegationsPage`, `DocumentFilesPage`, `DocumentTemplatesPage`, `DocumentDiscussionsPage`, `DocumentSearchPage`, `DocumentSignaturesPage`, `LedgersPage`, `PeriodsPage`, `TaxCodesPage`), đầy đủ i18n `vi`/`en`, permission gate và `Idempotency-Key`. Route `/approvals/inbox` (`UX-04`) giữ nguyên `blockedBy: 'G0-ux'`.

## Bằng chứng kiểm tra tĩnh ngày 08/12/2026

| Check | Kết quả |
|---|---|
| `dotnet build src/backend/Erp.slnx -c Release --no-restore` | Exit 0, 6 project, 0 warning/error (đạt H1-03/04/05) |
| Compile `tests/Erp.Configuration.Checks` Release | Exit 0, 0 warning/error; chỉ compile, không chạy assertions |
| `dotnet format --verify-no-changes` (solution & suite) | Cả hai exit 0 |
| Web `tsc --noEmit`, `eslint`, `vite build` | Đều exit 0; 10 màn hình mới gzip 0,94–2,00 KB, entry gzip 223,31 KB; Vite còn cảnh báo chunk >500 KB |
| `check-permission-seed.mjs` | Exit 0, 134 explicit registered keys; chỉ metadata, không tạo user/role/grant |
| `check-migrations.mjs` | Exit 0, 19 migration/85 bảng/0 lỗi; Squawk skipped, chưa PostgreSQL parse/apply |
| `check-workflows.mjs` | Exit 0, không có bước runtime test |
| `traceability.mjs --release S1` | Exit 0, 45/123 ID có code/schema reference (332 file quét), 78 thiếu; không phải capability accepted |

## Phần còn lại

- **WP-02** đã hoàn tất ở mức `implemented_tests_pending` (chờ runtime verification tại WP-10).
- Chuyển sang **WP-03**: `FIN` (`FIN-05/08/09/17/18/19/20/21`), `AR` (`AR-01..04`), `AP` (`AP-01..05/09/10`), `CAS` (`CAS-01..06/11`), `TAX` (`TAX-02..06/09..12`), `AST` (`AST-01..04/06/09`) và `INT-11`.
- Giữ nguyên S1 112 full + 11 slices, `UX-01..05` chờ human formative `G0-ux`, `code_complete=false`, `runtime_tests_allowed=false`, `production_authorized=false`.
