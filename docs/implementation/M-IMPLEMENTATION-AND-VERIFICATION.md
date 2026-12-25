# Release M — Mid-Market (124 Capabilities)

Ngày 22/12/2026, Asia/Saigon. Phạm vi: **124 ID mục tiêu Release M** (`FND-07`, `IAM-04..05`, `MDM-07..08`, `WFL-02..05`, `DOC-05`, `CRM-05..07`, `SAL-08`, `PUR-02/07..09`, `INV-07..10`, `WMS-01..06`, `SCM-01..04`, `PLN-01..05`, `MFG-01..07`, `QMS-01..04`, `MNT-01..05`, `FIN-10..12`, `AR-05..07`, `AP-06..07`, `CAS-06..07`, `AST-05`, `BUD-01..06`, `CST-01..06`, `HRM-01..07`, `PAY-01..06`, `PRJ-01..05`, `SVC-01..06`, `RET-01..05`, `INT-02..05`, `BIA-03..04`, `OPS-05`, `EXT-01/02/05`, `UXD-06..07`, `CFG-04/05/06/09/10/12`, `WEB-07` theo `plans/release-manifest.json`).

## 1. Phạm vi, Tenant/Company & Quyền

- **Migrations (`4` additive migrations, `29` bảng mới, tổng `41` migrations / `204` bảng):**
  - `V0038__m_platform_commercial_extensions.sql` (`extensions`, `crm`, `sales`, `purchasing`, `inventory`, `finance`)
  - `V0039__m_wms_scm_pln_mfg_qms_mnt.sql` (`wms`, `scm`, `planning`, `mfg`, `qms`, `mnt`)
  - `V0040__m_bud_cst_hrm_pay.sql` (`budget`, `costing`, `hrm`, `payroll`)
  - `V0041__m_prj_svc_ret.sql` (`project`, `service`, `retail`)
  - Toàn bộ bảng bật tường minh `ENABLE` + `FORCE ROW LEVEL SECURITY` với predicate `tenant_id = platform.current_tenant_id() AND company_id = ANY(platform.current_company_ids())` (hoặc tenant-scoped cho `feature_flag`), dùng `NUMERIC(28,8)`, cấp quyền tối thiểu `SELECT, INSERT, UPDATE` cho `erp_app` (không `DELETE`).
- **Quyền (`35` explicit keys mới, tổng `582` explicit keys trong `V0008__permission_registry.sql`, không wildcard/role grant):**
  - `MidMarketPermissionModule` (`12` keys), `SupplyMfgPermissionModule` (`10` keys), `BudgetCostingHrmPermissionModule` (`8` keys), `ProjectServiceRetailPermissionModule` (`5` keys).
- **Ràng buộc nghiệp vụ & Kế toán:**
  - `CFG-05`: chặn eval JS/SQL trong rule expressions; `EXT-01/CFG-04`: giới hạn index budget (`<= 8` indexed fields/entity); `DOC-05/EXT-05`: OCR draft luôn `draft_unverified`, không tự post trước khi người dùng xác nhận; `SAL-08/PUR-08`: chặn release vượt cam kết hợp đồng khung; `INV-09/10`: quarantine chặn xuất kho, hàng ký gửi loại khỏi tài sản kho; `FIN-10`: tổng phân bổ khớp nguồn.
  - `WMS-01/06`: chặn vượt tải trọng bin và xung đột hazard class, SoD kiểm kê; `SCM-03`: chặn callback lùi `status_seq`; `QMS-02/03`: ngoài spec tự đưa vào `quarantine`, duyệt disposition độc lập.
  - `BUD-02/03`: duyệt ngân sách độc lập, `hard_stop` chặn cam kết vượt envelope; `CST-05/06`: simulation không ghi sổ, driver `> 0`; `HRM-04`: chặn vượt phép tồn; `PAY-02/05/06`: `net = gross - pit - ins_emp`, khóa kỳ lương độc lập.
  - `SVC-01/06`: bảo hành không xuất hóa đơn trực tiếp; `RET-01..05`: 1 ca mở/quầy, `tender == amount_due`, hoàn tiền `<=` còn lại, offline sync key chống nhân đôi, đối chiếu két độc lập.
- **Frontend & Đa ngôn ngữ (`REQ-BIZ-09`):** bổ sung 10 route mới + 13 mã module trong `SideNav.tsx`, lazy-loaded `MPages.tsx` (`1.81 kB` gzip), cập nhật đủ 5 locale (`vi`, `ja`, `zh-TW`, `ko`, `en`) — tổng `142` routes, `899` keys.

## 2. Kết quả kiểm chứng Release M

### 2.1 Kiểm chứng tĩnh (trước khi mở runtime theo `SEQ-01`)
- `dotnet build src/backend/Erp.slnx -c Release --no-restore -warnaserror`: **PASS (0 warnings, 0 errors)**.
- `dotnet build tests/Erp.Configuration.Checks/Erp.Configuration.Checks.csproj -c Release --no-restore -warnaserror`: **PASS (0 warnings, 0 errors)**.
- `dotnet format src/backend/Erp.slnx --no-restore --verify-no-changes`: **PASS (exit 0)**.
- Web (`src/web`): `npm.cmd run typecheck`, `npm.cmd run lint`, `npm.cmd run build` đều **PASS (exit 0)**; entry gzip `148.33 kB` (`< 250 kB`), `0` chunk warning.
- `node tools/harness/check-migrations.mjs`: **PASS (exit 0)** — `41` migrations, `204` bảng, `0` lỗi.
- `node tools/harness/check-permission-seed.mjs`: **PASS (exit 0)** — `582` explicit registered keys.
- `node tools/harness/check-i18n.mjs`: **PASS (exit 0)** — `5` locales, `899` keys, `142` routes, `0` problems.
- `node tools/harness/traceability.mjs --release M --require-complete`: **PASS (exit 0)** — `124/124` ID mục tiêu, `0` thiếu.

### 2.2 Kiểm chứng runtime & Live PostgreSQL 18 / 17 Matrix (sau `code_complete=true`)
- `dotnet run --project tests/Erp.Configuration.Checks/Erp.Configuration.Checks.csproj -c Release --no-build`: **PASS (exit 0)** — chạy đủ S1 + S2 + `MPolicyChecks` + Golden.
- `node tests/integration/run-pg-verification.mjs`: **PASS (exit 0)** trên cả `postgres:18-alpine` và `postgres:17-alpine`: `41/41` migrations (`V0001..V0041`), `verify-sql-invariants.sql` OK, `verify-live-rls-and-posting.sql` OK, `verify-synthetic-fixtures.sql` OK.

### 2.3 Giới hạn ngoại vi (`pending_before_production`)
- Kiểm chứng E2E trình duyệt/a11y/IME, bản dịch bản ngữ, benchmark tải k6, chứng nhận pháp lý TT99/TT133/TT58/lương-BHXH, sandbox nhà cung cấp, HA/DR/KMS và pentest độc lập vẫn chờ xác minh bên ngoài.
