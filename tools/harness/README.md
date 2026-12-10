# Agent harness H1 (WP-00)

Chỉ kiểm tra tĩnh hoặc chặn lệnh; không chạy code sản phẩm (SEQ-01). Cần Node >= 20. Hook đăng ký trong `.claude/settings.json`.

| Control | File | Cách chạy |
|---|---|---|
| H1-01 chặn test/benchmark khi `code_complete !== true` (ngoại lệ spike trong `spikes/`, không tham chiếu `src/`/`tests/`) | `guard-command.mjs` | tự chạy qua hook PreToolUse; thử: `node tools/harness/selftest-guard.mjs` |
| H1-02 chặn push/force/reset --hard/clean/deploy/DB không phải localhost/POST ra ngoài | `guard-command.mjs` + `blocked-commands.json` (+ `permissions.deny`) | như trên |
| H1-03/04/05 Roslyn + ESLint | `src/backend/Erp.Analyzers`, `src/web/eslint-rules` | build/lint; `node tools/harness/check-analyzers.mjs` compile mẫu hợp lệ/vi phạm sau build Release |
| H1-06 migration: tenant_id, company_id NOT NULL, RLS/FORCE/POLICY, PARTITION, cấm DDL phá dữ liệu/float, header capability | `check-migrations.mjs`, `.squawk.toml` | `node tools/harness/check-migrations.mjs [--squawk]` |
| H1-07 PR đủ mục | `.github/pull_request_template.md`, `check-pr-body.mjs` | `node tools/harness/check-pr-body.mjs --file body.md` |
| H1-08 traceability | `traceability.mjs` -> `out/traceability.json` | `node tools/harness/traceability.mjs --release S1 [--require-complete]` |
| H1-09 CI static: build, lint, typecheck, gitleaks, SCA, SBOM, license | `.github/workflows/static.yml`, `check-workflows.mjs` | CI; local: `node tools/harness/check-workflows.mjs` |

Convention traceability: C# `[Capability("FIN-03")]`; TS `capability: 'FIN-03'` (hoặc mảng); SQL dòng `-- capability: FIN-03, FIN-07`.
Migration: control-plane không có tenant_id cần `-- scope: control-plane` ngay trước CREATE TABLE; DDL phá dữ liệu cần `-- adr: ADR-xxx`.

OpenAPI generation của `ApiDescription.Server` chạy entry point API nên mặc định tắt trong coding. Target `GuardOpenApiGeneration` gọi `guard-openapi.mjs` trước `GenerateOpenApiDocuments`, yêu cầu cả `code_complete` và `runtime_tests_allowed`; không bật chỉ để build/generate client trước WP-10. Compile mẫu analyzer chỉ gọi compiler, không thực thi code sản phẩm; logs và kết quả nằm ở `tools/harness/out/analyzers/`.

`node tools/harness/check-permission-seed.mjs` đối chiếu permission definitions literal trong Core với V0008 (static, không load assembly/DB). `--write` chỉ dùng tạo/cập nhật artifact **chưa phát hành** của S1 rồi review diff; migration đã áp dụng không regenerate. Thêm/nâng permission sau release cần migration version mới và cập nhật checker theo release, không sửa checksum lịch sử. Checker nhận pattern `public/internal static readonly PermissionKey = new("...")` và permission definitions literal; pattern mới phải cập nhật parser để kiểm đầy đủ.

## Giới hạn
Guard là phân tích chuỗi lệnh (heuristic), không phải sandbox: có thể bị lách bằng script sinh lệnh động, biến môi trường, alias, tool khác ngoài Bash/PowerShell. `permissions.deny` và hook là lớp phòng thủ chính; review PR vẫn bắt buộc.

## Nới luật
Không sửa tắt `blocked-commands.json`, `release-state.json` hay `.claude/settings.json` để né. Mọi nới lỏng cần ADR nêu lý do, ảnh hưởng, thời hạn và được người dùng duyệt (BLUEPRINT SEQ-04). Mở khóa test chỉ bằng `code_complete: true` do người dùng xác nhận ở release-state.json.
