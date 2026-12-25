# Release T — Global / Tier T (29 Capabilities) & Toàn bộ Roadmap S1 → S2 → M → E → T

Ngày 22/12/2026, Asia/Saigon. Phạm vi: **29 ID mục tiêu Release T** (`FND-10`, `IAM-10`, `MDM-10`, `WFL-08`, `DOC-08`, `WMS-08`, `FIN-16`, `CAS-10`, `TAX-08`, `PLN-08`, `MFG-10`, `QMS-08`, `MNT-08`, `HRM-10`, `PAY-08`, `SVC-08`, `RET-08`, `SCM-08`, `ICO-08`, `CON-09..10`, `EPM-08`, `GRC-07..08`, `INT-10`, `BIA-08`, `OPS-09..10`, `EXT-08` theo `plans/release-manifest.json`), khép kín **378/378 capabilities** toàn lộ trình ERP.

## 1. Phạm vi, Tenant/Company & Quyền

- **Migration:** `V0044__t_global_residency_governance.sql` (`4` bảng trên schema `global_tier`: `data_residency_policy`, `group_restatement_pack`, `ai_governance_policy`, `cross_cell_event`; tổng hệ thống `44` migrations / `215` bảng; toàn bộ bật `ENABLE` + `FORCE RLS` và cấp quyền tối thiểu `SELECT, INSERT, UPDATE` cho `erp_app`).
- **Quyền (`5` explicit keys mới, tổng `600` explicit registered keys trong `V0008__permission_registry.sql`, không wildcard/role grant):** `global.residency.manage`, `global.restatement.manage`, `global.restatement.approve`, `global.ai_governance.manage`, `global.cross_cell.operate`.
- **Ràng buộc nghiệp vụ:**
  - `FND-10/MDM-10/HRM-10/BIA-08/EXT-08`: thực thi danh sách vùng cư trú dữ liệu `allowed_regions`; chặn AI provider và sự kiện cross-cell vượt vùng được phép.
  - `CON-10/EPM-08`: điều chỉnh hồi tố (`restatement_no > 0`) bắt buộc lý do kiểm toán, giữ hash bản công bố gốc (`as_published_hash >= 16` ký tự) và duyệt khóa độc lập (SoD).
  - `GRC-08`: tách bạch tường minh `self_assessment` và `independent_certification`.
- **Frontend & Đa ngôn ngữ (`REQ-BIZ-09`):** bổ sung 3 route mới (`global/residency`, `global/restatements`, `global/ai-governance`) trong lazy-loaded `TPages.tsx` (`1.19 kB` gzip), đủ 5 ngôn ngữ (`vi`, `ja`, `zh-TW`, `ko`, `en`) — tổng `150` routes, `902` keys.

## 2. Kết quả kiểm chứng toàn lộ trình (S1 → S2 → M → E → T)

- **Static (`SEQ-01`):**
  - `dotnet build src/backend/Erp.slnx -c Release --no-restore -warnaserror`: **PASS (0 warnings, 0 errors)**.
  - `dotnet build tests/Erp.Configuration.Checks/Erp.Configuration.Checks.csproj -c Release --no-restore -warnaserror`: **PASS (0 warnings, 0 errors)**.
  - `dotnet format src/backend/Erp.slnx --no-restore --verify-no-changes`: **PASS (exit 0)**.
  - Web (`src/web`): `npm.cmd run typecheck`, `npm.cmd run lint`, `npm.cmd run build`: **PASS (exit 0)**; entry gzip `149.62 kB` (`< 250 kB`), `0` chunk warning.
  - `check-migrations.mjs`: **PASS (`44` migrations, `215` bảng, `0` lỗi)**.
  - `check-permission-seed.mjs`: **PASS (`600` explicit keys, không wildcard/role grant)**.
  - `check-i18n.mjs`: **PASS (`5` locales, `902` keys, `150` routes, `0` problems)**.
  - `traceability.mjs --require-complete`: **PASS 100%** trên cả 5 release (`S1: 123/123`, `S2: 17/17`, `M: 124/124`, `E: 96/96`, `T: 29/29`; `0` thiếu).
- **Runtime & Live PostgreSQL 18 / 17 Matrix:**
  - `dotnet run --project tests/Erp.Configuration.Checks/Erp.Configuration.Checks.csproj -c Release --no-build`: **PASS (exit 0)** — chạy trọn bộ S1 + S2 + M + E + T + Golden.
  - `node tests/integration/run-pg-verification.mjs`: **PASS (exit 0)** trên cả `postgres:18-alpine` và `postgres:17-alpine`: áp dụng `44/44` migrations, `verify-sql-invariants.sql` OK, `verify-live-rls-and-posting.sql` OK, `verify-synthetic-fixtures.sql` OK.

## 3. Các gate ngoại vi vẫn giữ `pending_before_production`
- Không tuyên bố đạt production, SLA tải 1 triệu người dùng / 1 tỷ bản ghi, hoặc chứng nhận pháp lý khi chưa có bằng chứng ngoài phạm vi agent: human usability formative/summative, rà soát bản dịch bản ngữ, E2E trình duyệt/a11y/IME, benchmark tải k6, chứng nhận pháp lý TT99/TT133/TT58/NĐ255/BHXH, sandbox/chứng thư/hợp đồng nhà cung cấp, diễn tập HA/DR/KMS đa vùng và pentest độc lập.
