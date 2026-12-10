# WP-03C — thuế, hóa đơn điện tử VN và tài sản cố định / CCDC (TAX-02..06/09..12, AST-01..04/06/09)

Ngày 08/12/2026, Asia/Saigon. Scope: đợt ba và cũng là đợt hoàn tất **WP-03**, triển khai đầy đủ `TAX` (`TAX-02..06`, `TAX-09..12`) và `AST` (`AST-01..04`, `AST-06`, `AST-09`). Giữ nguyên `UX-01..05` chờ `G0-ux`; chưa chạy runtime verification theo `SEQ-01`; không tự kích hoạt statutory binding/credentials production.

## Quyết định trước implementation

- **TAX (`tax.vat_fact`, `einvoice_series`, `einvoice_document`, `einvoice_correction`, `tax_return`, `withholding_fact`, `cit_working_paper`, `fct_record`, `pit_certificate`)**: company-scoped có `FORCE RLS`. `TAX-02` ghi nhận sự kiện VAT đầu vào/đầu ra và đối chiếu bảng kê. `TAX-03/12` áp `Q18` (provider sở hữu số hóa đơn pháp lý, ERP sở hữu `internal_request_ref` idempotent; không cấp lại số mới khi kết quả `pending`/`unknown`, yêu cầu `step-up MFA` cho phát hành ký số ngoài hóa đơn máy tính tiền POS; cấu hình mẫu số/ký hiệu QĐ1233 maker/checker). `TAX-04` khóa phương thức xử lý sai sót theo NĐ254/2026: cấm `void`, bắt buộc `replace` với hóa đơn POS/tài sản đăng ký quyền sở hữu, các lần sửa sau không đổi phương thức, tách `SOD-11` (người duyệt ≠ người đề xuất và ≠ người phát hành gốc). `TAX-05` tách cứng `exported` khỏi `filed` (chỉ `filed` khi có số xác nhận CQT và khóa bất biến). `TAX-06/09/10` tính khấu trừ, TNDN tạm tính/quyết toán (bắt buộc mã lý do chi phí không được trừ), thuế nhà thầu gross/net (`TaxExtendedMath.ComputeFct`, `Q15`). `TAX-11` cấp số liên tục cho chứng từ khấu trừ TNCN qua `INumberingService`, áp biểu lũy tiến (`ALG-31`) và che mặc định MST/CCCD (`last4`) khi thiếu `tax.pit_cert.sensitive.view`.
- **AST (`assets.depreciation_policy`, `fixed_asset`, `depreciation_run`, `asset_disposal`, `prepaid_tool_item`)**: company-scoped có `FORCE RLS`. `AST-01/02/03` quản lý sổ tài sản, người quản lý/vị trí, chính sách khấu hao (`straight_line`, `declining_balance`, `units_of_production` theo `ALG-30`) và ghi tăng/vốn hóa có phê duyệt độc lập (`maker ≠ approver`). `AST-04` chạy khấu hao idempotent theo `(asset_id, period_key)`, chặn vượt `original_cost - residual_value` và tự chuyển `fully_depreciated`. `AST-06` tính NBV và lãi/lỗ thanh lý, duyệt độc lập dừng khấu hao và đánh dấu `disposed` (chặn thanh lý hai lần). `AST-09` quản lý CCDC và chi phí chờ phân bổ TK 242 phân bổ đường thẳng kỳ cuối nhận phần còn lại (fixture `F6` 10.000.000 / 3 kỳ = 3.333.333 + 3.333.333 + 3.333.334).

## Code, UI và Deferred Policy Checks

- Migrations: `V0025__tax_einvoice_compliance.sql` (schema `tax`, 9 bảng, `FORCE RLS`), `V0026__assets_and_prepaid.sql` (schema `assets`, 5 bảng, `FORCE RLS`), `V0008__permission_registry.sql` (**346 explicit registered keys**, +72 key kèm SoD `SOD-11`).
- Backend: TAX (`TaxPermissions`, `TaxComplianceContracts`/`TaxExtendedMath`, `ITaxComplianceStore`, `TaxEinvoiceSeriesService`, `TaxEinvoiceIssueService`, `TaxEinvoiceCorrectionService`, `TaxReturnAndRegisterService`, `TaxFctAndPitService`, `TaxComplianceStore*`, `TaxComplianceEndpoints`, `TaxReturnsEndpoints`, `TaxFctPitEndpoints`), AST (`AssetPermissions`, `AssetContracts`/`AssetMath`, `IAssetStore`, `AssetLifecycleService`, `AssetDepreciationAndDisposalService`, `PrepaidToolService`, `AssetStore*`, `AssetsEndpoints`, `AssetsDepDisposalEndpoints`).
- Deferred suite: `tests/Erp.Configuration.Checks/` bổ sung `TaxCompliancePolicyChecks.cs`, `AssetsPolicyChecks.cs` (và store stubs), nối vào `Program.cs` (chỉ compile).
- Web: 15 route lazy-loaded cho trọn bộ `tax/*` (`TAX-02..06/09..12`) và `assets/*` (`AST-01..04/06/09`) (`TaxRegistersAndReturnsPages`, `TaxEinvoicePages`, `TaxEinvoiceAdjustmentsPage`, `TaxReturnsPage`, `TaxCitFctPitPages`, `AssetsCorePages`, `AssetsOpsPages`, `PrepaidToolsPage`), đầy đủ i18n `vi`/`en` và `Idempotency-Key`.

## Bằng chứng kiểm tra tĩnh ngày 08/12/2026

| Check | Kết quả |
|---|---|
| `dotnet build src/backend/Erp.slnx -c Release --no-restore` | Exit 0, 6 project, 0 warning/error |
| Compile `tests/Erp.Configuration.Checks` Release | Exit 0, 0 warning/error; chỉ compile, không chạy assertions |
| `dotnet format --verify-no-changes` (solution & suite) | Cả hai exit 0 |
| Web `tsc --noEmit`, `eslint`, `vite build` | Đều exit 0; chunks mới gzip 0,72–1,43 KB, entry gzip 235,78 KB; Vite còn cảnh báo chunk >500 KB |
| `check-permission-seed.mjs` | Exit 0, 346 explicit registered keys |
| `check-migrations.mjs` | Exit 0, 26 migration/126 bảng/0 lỗi; Squawk skipped |
| `check-workflows.mjs` | Exit 0, không có bước runtime test |
| `traceability.mjs --release S1` | Exit 0, 87/123 ID có code/schema reference (464 file quét), 36 thiếu; không phải capability accepted |

## Bước tiếp theo

- **WP-03** hoàn tất ở mức `implemented_tests_pending` (chờ runtime verification tại WP-10 và legal/provider conformance trước phát hành).
- Chuyển sang **WP-04**: `INV` (`INV-01..06`, `INV-13`), `PUR` (`PUR-01`, `PUR-03..06`; giữ `/purchasing/receipts/new` UX-02 và `/payables/invoices/:invoiceId/matching` UX-03 chặn `G0-ux`) và `SAL` (`SAL-01..07`; giữ `/sales/orders/new` UX-01 chặn `G0-ux`).
- Giữ nguyên S1 112 full + 11 slices, `code_complete=false`, `runtime_tests_allowed=false`, `production_authorized=false`.
