# Release E — Enterprise (96 Capabilities)

Ngày 22/12/2026, Asia/Saigon. Phạm vi: **96 ID mục tiêu Release E** (`ICO-01..07`, `CON-01..08`, `EPM-01..07`, `GRC-01..06`, `FND-08..09`, `IAM-06..09`, `MDM-09`, `WFL-06..07`, `DOC-07`, `CRM-08`, `SAL-09..10`, `PUR-10`, `INV-11..12`, `WMS-07`, `FIN-13..15`, `AR-08`, `AP-08`, `CAS-08..09`, `TAX-07/13`, `AST-07..08`, `BUD-07..08`, `CST-07..08`, `PLN-06..07`, `MFG-08..09`, `QMS-05..07`, `MNT-06..07`, `HRM-08..09`, `PAY-07`, `PRJ-06..08`, `SVC-07`, `RET-06..07`, `SCM-05..07`, `INT-06..09`, `BIA-05..07`, `OPS-06..07`, `EXT-03/04/06/07`, `CFG-14`, `WEB-11` theo `plans/release-manifest.json`).

## 1. Phạm vi, Tenant/Company & Quyền

- **Migrations (`2` additive migrations, `7` bảng mới, tổng `43` migrations / `211` bảng):**
  - `V0042__e_ico_con_epm_grc.sql` (`intercompany`, `consolidation`, `epm`, `grc_ent`)
  - `V0043__e_enterprise_platform_ops.sql` (`enterprise`: `tenant_cell_placement`, `break_glass_grant`, `enterprise_ledger_item`)
  - Toàn bộ bảng bật tường minh `ENABLE` + `FORCE ROW LEVEL SECURITY`, dùng `NUMERIC(28,8)`, cấp quyền tối thiểu `SELECT, INSERT, UPDATE` cho `erp_app`.
- **Quyền (`13` explicit keys mới, tổng `595` explicit keys trong `V0008__permission_registry.sql`, không wildcard/role grant):**
  - `EnterpriseGroupPermissionModule` (`8` keys) và `EnterpriseExtPermissionModule` (`5` keys).
- **Ràng buộc nghiệp vụ & Kế toán:**
  - `ICO-01/07`: chặn giao dịch nội bộ cùng pháp nhân (`counterparty_company_id <> company_id`), duyệt netting độc lập.
  - `CON-05/07`: bút toán loại trừ hợp nhất bắt buộc cân bằng (`ic_elimination_debit = ic_elimination_credit`), phê duyệt gói hợp nhất độc lập.
  - `EPM-05`: khóa kịch bản kế hoạch độc lập.
  - `FND-08/09`, `DOC-07`: thời hạn lưu trữ kế toán VN tối thiểu `>= 120` tháng (10 năm theo Luật Kế toán/NĐ174/2016), chặn ghi từ routing version cũ, chặn offboard/xóa khi đang `legal_hold_active`.
  - `IAM-09`: break-glass giới hạn `<= 240` phút, chặn người yêu cầu và người nhận tự duyệt.
  - `TAX-13`: hồ sơ giao dịch liên kết NĐ255/2026 giữ trạng thái fail-closed `pending_legal_binding` chờ xác minh chuyên gia.
- **Frontend & Đa ngôn ngữ (`REQ-BIZ-09`):** bổ sung 5 route Enterprise mới + 3 mã module (`ICO`, `CON`, `EPM`), lazy-loaded `EPages.tsx`, cập nhật đủ 5 locale (`vi`, `ja`, `zh-TW`, `ko`, `en`) — tổng `147` routes, `902` keys.

## 2. Kết quả kiểm chứng Release E

- **Static (`SEQ-01`):** `dotnet build Erp.slnx` & `Erp.Configuration.Checks` `-warnaserror` (0 warning, 0 error), `dotnet format --verify-no-changes` exit 0, web `typecheck/lint/build` exit 0 (entry gzip `149.24 kB < 250 kB`), `check-migrations` (`43` migrations, `211` bảng, `0` lỗi), `check-permission-seed` (`595` explicit keys), `check-i18n` (`5` locales, `902` keys, `147` routes, `0` problems), `traceability --release E` (`96/96` IDs, `0` thiếu).
- **Runtime & Live PostgreSQL 18 / 17 Matrix:** `Erp.Configuration.Checks` (S1 + S2 + M + E + Golden) **PASS (exit 0)**; `run-pg-verification.mjs` trên cả `postgres:18-alpine` và `postgres:17-alpine` **PASS (exit 0)** (`43/43` migrations, `verify-sql-invariants.sql`, `verify-live-rls-and-posting.sql`, `verify-synthetic-fixtures.sql`).
- **Giới hạn ngoại vi (`pending_before_production`):** giữ nguyên ngoài phạm vi agent (E2E trình duyệt/a11y/IME, bản dịch bản ngữ, k6 benchmark, chứng nhận pháp lý TT99/TT133/TT58/NĐ255, vendor sandbox, multi-AZ/DR/KMS và pentest độc lập).
