# WP-02 — dữ liệu chủ: đối tác, hàng hóa/UOM, tỷ giá, điều khoản và hệ thống tài khoản (MDM-01..06, MDM-08)

Ngày 08/12/2026, Asia/Saigon. Scope: toàn bộ 6 capability S1 (`MDM-01`, `MDM-02`, `MDM-03`, `MDM-04`, `MDM-05`, `MDM-06`) và lát S1 `MDM-08` (gộp đối tác trùng `mdm.party.merge`), `REQ-ORG-05`, `REQ-BIZ-01/03/04/05/07`, `ADR-004`, `ADR-013`, `ERP-COUNTRY-PACK-VN.md`, `Q1/Q3/Q14`, `SOD-01`. Không tự tạo bút toán kế toán; chưa chạy runtime verification theo SEQ-01.

## Quyết định trước implementation

- **MDM-01 & MDM-08 (`master.party`, `party_company_override`, `party_bank_account`, `party_merge_log`)**: một bản ghi `party` dùng chung cho cả vai trò khách hàng và nhà cung cấp (`is_customer`/`is_supplier`, tenant-shared có `FORCE RLS`); override theo công ty (`company-scoped`, `FORCE RLS`). Thông tin ngân hàng đối tác (`party_bank_account`) bắt buộc qua `pending_approval` và duyệt độc lập (`approved_by ≠ proposed_by`, `SOD-01`), che mặc định (`last4`) khi thiếu `mdm.party.bank.view`; CCCD che qua `IFieldMaskingService` (`IAM-05`). Merge đối tác (`mdm.party.merge`) chuyển nguồn sang `merged` với `merged_into_party_id` và ghi `party_merge_log`, giữ nguyên mọi chứng từ lịch sử.
- **MDM-02 & MDM-03 (`master.uom`, `master.item`, `master.item_uom_conversion`)**: tenant-shared có `FORCE RLS`. `item` giữ `valuation_method` (`moving_average` mặc định theo Q2), account roles mặc định (`inventory_goods`, `revenue`, `cogs`) và trạng thái `discontinued` chặn đơn mới nhưng giữ lịch sử. Quy đổi UOM dùng `numeric(28,8)` và `RoundingPolicy.Default.Round(RoundingPolicy.Multiply(...))` (H1-03).
- **MDM-04 (`master.exchange_rate`)**: company-scoped có `FORCE RLS`, `rate numeric(28,12)`, lưu `rate_type`, `quote_basis` (`direct`/`indirect`), `effective_date`, `source_name`. Tỷ giá đã `approved` (duyệt độc lập `approved_by ≠ created_by`) bất biến không sửa hồi tố.
- **MDM-05 (`master.payment_term`, `master.admin_unit`)**: `payment_term` (tenant-shared, `FORCE RLS`) hỗ trợ `net_days`, `cutoff_day`, `holiday_policy` (`next_business_day`/`previous_business_day`/`exact`) với `MasterDataMath.ComputeDueDate`. `master.admin_unit` (control-plane) hỗ trợ đơn vị hành chính có hiệu lực theo ngày (NQ202/2025/QH15, QĐ19/2025/QĐ-TTg).
- **MDM-06 (`finance.account` + `master.coa_account_role_binding`)**: company-scoped có `FORCE RLS`. Trigger `master.guard_account_in_use()` và kiểm tra Core chặn ngừng hoặc đổi bản chất tài khoản đã có phát sinh trong `finance.journal_line`. Mapping vai trò tài khoản theo `regime_id` (`TT99`/`TT133`/`TT58`) + `fiscal_year`; chặn kích hoạt production đối với `TT58` bằng `LEGAL_BINDING_NOT_APPROVED` cho đến khi có xác minh nguồn gốc pháp lý (`ERP-COUNTRY-PACK-VN`).

## Code, UI và Deferred Policy Checks

- Migration: `V0016__master_data_core.sql` (schema `master`, 11 bảng, `FORCE RLS`, trigger `guard_account_in_use`), `V0008__permission_registry.sql` (98 explicit keys, bổ sung 25 key `mdm.*`).
- Backend: `MasterDataPermissions`, `MasterDataContracts` (`MasterDataMath`), `MasterDataPorts`, `PartyAdministration`, `ItemUomAdministration`, `FxRateAdministration`, `PaymentTermAdministration`, `CoaAdministration` (Core); `PartyStore`, `ItemUomStore`, `RatesTermsCoaStore`, `MasterDataInfrastructureModule` (Infrastructure); `MasterDataEndpoints`, `MasterDataCompanyEndpoints` (API).
- Deferred suite: `tests/Erp.Configuration.Checks/MasterDataPolicyChecks.cs` (decimal UOM conversion, weekend due-date calculation, dual customer/supplier party, bank masking & independent approval, self-merge rejection, FX independent approval, in-use account lock, TT58 `LEGAL_BINDING_NOT_APPROVED`).
- Web: 7 màn hình lazy-loaded cho trọn bộ 7 route `master-data/*` (`PartiesPage`, `PartyMergePage`, `ItemsPage`, `UomsPage`, `FxRatesPage`, `PaymentTermsPage`, `CoaPage`), đầy đủ i18n vi/en, permission gate và `Idempotency-Key`. UX-01..05 vẫn chờ human formative G0-ux.

## Bằng chứng kiểm tra tĩnh ngày 08/12/2026

| Check | Kết quả |
|---|---|
| `dotnet build src/backend/Erp.slnx -c Release --no-restore` | Exit 0, 6 project, 0 warning/error |
| Compile `tests/Erp.Configuration.Checks` Release | Exit 0, 0 warning/error; chỉ compile, không chạy Main/assertions |
| `dotnet format --verify-no-changes` (solution & suite) | Cả hai exit 0 |
| Web `tsc --noEmit`, `eslint`, `vite build` | Đều exit 0; 7 màn hình MDM gzip 1,09–1,58 KB, entry gzip 220,69 KB; Vite còn cảnh báo chunk >500 KB |
| `check-permission-seed.mjs` | Exit 0, 98 explicit registered keys; chỉ metadata, không tạo user/role/grant |
| `check-migrations.mjs` | Exit 0, 16 migration/71 bảng/0 lỗi; Squawk skipped, chưa PostgreSQL parse/apply |
| `check-workflows.mjs` | Exit 0, không có bước runtime test |
| `traceability.mjs --release S1` | Exit 0, 36/123 ID có code/schema reference (271 file quét), 87 thiếu; không phải capability accepted |

## Phần còn lại

- Hoàn thiện phần còn lại của **WP-02**: workflow (`WFL-01`, `WFL-02` lát S1 duyệt ngưỡng N0/N1/N2, `WFL-04` lát S1 delegation có hạn & SoD), document foundation (`DOC-01..04`, `DOC-06`), fiscal calendar/ledger/tax codes, sau đó chuyển sang **WP-03** (`FIN`/`AR`/`AP`/`CAS`/`TAX`/`AST`/`INT-11`).
- Runtime verification (SQL/RLS/triggers/UI/a11y) và positive statutory binding cho TT58 giữ nguyên tại WP-10 sau toàn S1 code complete. Giữ S1 112 full + 11 slices, `code_complete=false`, `runtime_tests_allowed=false`, `production_authorized=false`.
