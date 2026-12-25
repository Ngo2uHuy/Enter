# S1 WP-09 — Đa ngôn ngữ 5 locale (vi, ja, zh-TW, ko, en)

Ngày 21/12/2026, Asia/Saigon. Release S1, `WP-09`; trạng thái lát này `implemented_tests_pending` (S1 vẫn `code_complete=false`, `runtime_tests_allowed=false` theo SEQ-01/03).

## Phạm vi, căn cứ và quyền

- **ID / Yêu cầu:** `REQ-BIZ-09` → `UXD-01/02/03/05/09/10`, `CFG-01/02/03/07/08` (theo `plans/ERP-DECISIONS.md` §9.6 và `plans/ERP-EXPERIENCE.md` §6.2).
- **Tenant / Company & quyền:** `ui.locale` giữ phạm vi tenant/company, kế thừa mặc định hệ thống → tổ chức → công ty và đúng quyền CFG hiện hành (`cfg.resolved.view`, `cfg.value.view/edit`, `cfg.change.*`). Không thêm quyền hay scope preference ngầm. Đổi company đọc lại `display-settings` của company đích, không dùng nhầm cache company cũ.
- **Tác động kế toán:** không sinh bút toán, không thay đổi functional currency, timezone, country pack VN (TT99/TT133/TT58), luật thuế hay chứng từ đã ghi sổ. Không thêm country pack Nhật/Đài Loan/Hàn.

## Thay đổi đã triển khai

1. **Registry dùng chung (Backend + Frontend):**
   - `src/web/packages/configuration-contracts/src/locales.json` + `locales.ts`: định nghĩa đúng 5 mã `vi` (`vi-VN`), `ja` (`ja-JP`), `zh-TW` (`zh-TW`), `ko` (`ko-KR`), `en` (`en-US`) và alias chuẩn hóa (`vi-VN`, `ja-JP`, `ko-KR`, `en-US`). Không chứa `zh-CN`.
   - `src/backend/Erp.Core/Platform/Configuration/UiLocales.cs` nhúng trực tiếp cùng `locales.json` (`Erp.UiLocales.json`) để `ConfigCatalog.Locale` (`ui.locale`) và UI luôn cùng allowlist.
2. **Resource đầy đủ 5 ngôn ngữ & tiêu đề 122 route:**
   - Khắc phục lỗi mã hóa UTF-8 (`?`) trong nhóm `ux.so*` của `src/web/erp/src/i18n/locales/vi.ts`; bổ sung đầy đủ nhãn 5 ngôn ngữ cho `configuration.values`.
   - Tạo đủ `ja.ts`, `zh-TW.ts` (phồn thể Đài Loan riêng), `ko.ts` khớp 100% kiểu `DeepString<typeof vi>` (847 leaf keys) và giữ nguyên placeholder `{{name}}`.
   - Tạo `src/web/erp/src/routes/routeTitles.ts` và nâng cấp `src/web/erp/src/routes/registry.ts` thành `Record<Language, string>` cho toàn bộ 122 route S1.
   - `src/web/erp/src/i18n/index.ts`: cấu hình `supportedLngs`, `load: 'currentOnly'` (chặn `zh-TW` rơi về `zh`/`zh-CN`), fallback `vi → en` và non-`vi → en → vi`, đồng bộ `document.documentElement.lang` bằng `formatLocale`; `Breadcrumbs.tsx` đồng bộ `document.title` theo route và ngôn ngữ hiện tại.
3. **Định dạng và nhập liệu (`Intl` / `DecimalInput`):**
   - `src/web/packages/design-system/src/lib/format.ts`: mọi hàm `formatDecimal`, `formatMoney`, `formatDate`, `parseDecimalInput`, `toDecimalInputText`, `decimalInputChars` đều đi qua `formatLocale(locale)` thay vì nhánh chỉ phân biệt `vi`/`en`.
   - `src/web/packages/design-system/src/components/DecimalInput.tsx`: khóa `editLocale` trong phiên đang sửa (không parse lại text cũ bằng dấu phân cách mới nếu locale đổi giữa chừng) và không chặn IME composition (`onCompositionStart`/`onCompositionEnd`/`isComposing`).
   - `ConfigurationPage.tsx`: thay lời gọi `Intl.DateTimeFormat` trực tiếp bằng `formatDate` dùng chung.
4. **Kiểm tra tĩnh & deferred suite:**
   - `tools/harness/check-i18n.mjs`: kiểm allowlist 5 mã, cấm `zh-CN`, kiểm nhúng backend `Erp.UiLocales.json`, kiểm parity 847 key + placeholder trên cả 5 file locale, chống mojibake `vi`, và kiểm đủ tiêu đề 122 route.
   - `tests/Erp.Configuration.Checks/Program.cs`: bổ sung ca kiểm `ConfigCatalog.Locale` (mặc định `vi`, chuẩn hóa alias, từ chối `zh-CN`/`zh`/`fr`/rỗng) vào bộ deferred suite cho WP-10.

## Bằng chứng kiểm tra tĩnh

| Kiểm tra | Kết quả |
|---|---|
| `node tools/harness/check-i18n.mjs` | Exit 0 — `locales=5, keys=847, routes=122, problems=0` |
| Web `npm run typecheck`, `npm run lint`, `npm run build` | Đều Exit 0 — entry `index` gzip `140,54 kB` (< 250 kB budget), 0 chunk warning |
| `dotnet build src/backend/Erp.slnx -c Release --no-restore -warnaserror` | Exit 0 — 6 project, 0 warning/error |
| `dotnet build tests/Erp.Configuration.Checks/Erp.Configuration.Checks.csproj -c Release --no-restore -warnaserror` | Exit 0 — 0 warning/error (chưa chạy assertions theo SEQ-01) |
| `dotnet format --verify-no-changes` (solution & checks) | Exit 0 |
| `check-migrations`, `check-permission-seed`, `check-workflows`, `traceability --release S1`, `audit-s1-completeness` | Đều Exit 0 (`36` migrations / `164` tables, `485` keys, `123/123` IDs, `122` routes wired, `0` problems) |

**Giới hạn:** chưa chạy runtime/browser/IME/a11y (`X-06`/`X-15`) và chưa có xác nhận review chất lượng bản dịch bản địa; các kiểm chứng này thực hiện tại WP-10 sau khi toàn bộ S1 đạt `code_complete=true`.
