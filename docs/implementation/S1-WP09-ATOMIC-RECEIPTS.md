# S1 WP-09 — receipt nhiều dòng nguyên tử

Ngày 10/12/2026, Asia/Saigon. ID: PUR-04/UX-02, INV-02, FIN-04, IAM-04 S1-slice. Trạng thái `implemented_tests_pending`; S1 vẫn coding/remediation, `code_complete=false`, `runtime_tests_allowed=false`.

## Phạm vi, căn cứ và quyền

- REQ-BIZ-01/04/05/07/08, BP-02/03/05, PM-021, ALG-02/04, BLUEPRINT SEQ-01/03/04 và ARCH-TXN-01/05/06; theo DECISIONS §7/9.4/9.5. Không đổi stack, tier, country pack hay scope release.
- Một document thuộc một tenant/company, một PO, một warehouse và một ngày nhận; chọn 1..100 dòng nguồn khác nhau. Hai dòng cùng item vẫn có ID/giá/ngày giao riêng. Legacy PO không có line model chỉ nhận một nguồn duy nhất, không suy UOM lịch sử để backfill.
- Source/warehouse/ledger/account FK và query giữ tenant/company. `pur.receipt.post` bảo vệ ghi; lookup/preview thêm `pur.order.view`; list/get dùng `pur.receipt.view`. Gọi `IAbacScopeEvaluator` tại biên ghi/replay/get và lọc warehouse trước LIMIT cho cả list documents và list receipt cũ. Không thêm grant/permission key.
- Rà source phát hiện nhận định “Inventory adapter đã kiểm warehouse ABAC” trong record trước chưa đúng: adapter kiểm company/active resource nhưng chưa gọi evaluator. Đã bổ sung boundary check tại `GoodsReceiptService`; static record cũ không phải bằng chứng runtime của ABAC.

## Hợp đồng và UI

| Endpoint dưới company `/purchasing` | Hành vi |
|---|---|
| `GET /orders/{id}/receipt-document-options` | Trả PO/version và UOM options theo batch, không lặp toàn bộ PO trong mỗi source. Dòng không có policy nhận kho active không selectable; không bịa UOM/factor. Service acceptance vẫn là work còn thiếu. |
| `POST /receipt-documents/preview` | Read-only: warehouse/date/PO version và danh sách source/UOM/actual quantity → preview từng dòng và tổng amount cùng currency. Không cộng lượng khác UOM, không ghi stock/GL/outbox. |
| `POST /receipt-documents` | `Idempotency-Key`, expected PO version và UOM policy đã preview; trả 201, ETag và Location của document. Body không nhận account, amount, status hoặc company tùy ý. |
| `GET /receipt-documents[/{id}]` | Header và immutable receipt line snapshots theo quyền hiện tại. List batch-load child rows, không N+1 theo document. |
| `GET /receipts?standalone=true` | List compatibility records chưa có document header; filter trước paging. Mặc định `standalone=false` vẫn trả line sources để matching/return dùng API cũ. |

`/purchasing/receipts/new` giữ route cũ nhưng dùng document API: checkbox chọn dòng, chọn phần còn nhận trong PO hiện tại, actual UOM/quantity riêng, preview chung và một nút ghi sổ toàn phiếu. Đổi input xóa preview, nguồn cũ bị xóa phải chọn lại; pending/unknown khóa dữ liệu và retry chính xác intent/key cũ. DirtyGuard bảo vệ điều hướng/company switch; cảnh báo unload không thay durable reconciliation khi cưỡng bức đóng browser.

Danh sách nhận hàng hiện header nhiều dòng, SKU/name, actual/base UOM, amount/date và returned quantity của từng source; compatibility rows vẫn xem được. Snapshot display codes lưu lúc nhận, không join master hiện tại để làm giả lịch sử receipt cũ. Không có optimistic posting success.

## Transaction, posting và replay

1. Xác minh company/action/warehouse ABAC. Với replay: kiểm durable outcome/reference, đọc projection hiện tại và kiểm lại warehouse; không kiểm lại PO đã tiêu thụ hoặc gọi mutation lần hai. Nhánh receipt một dòng cũ cũng được sửa replay theo cùng nguyên tắc.
2. Kiểm warehouse active trong đúng company và 1..100 source khác nhau, PO/state/SOD-09/date/version/UOM scale/tolerance; một dòng sai chặn toàn bộ request. Replay không bị chạy lại active-master validation của giao dịch mới; vẫn kiểm quyền warehouse hiện tại.
3. `IReceiptAccounting.PrepareBatchAsync` resolve primary ledger/currency, khóa kỳ GL/AP/INV, lấy mapping theo tập item và một rate snapshot cho document. Cấm TT58 chưa legal binding; không fallback account/rate/policy thiếu. Kiểm precision amount/unit cost trước side effects.
4. Khóa PO/version, batch đọc/khóa lại UOM policy; policy/version đổi → conflict/precondition failure. Tạo header nội bộ `draft` và tất cả receipt source rows, cập nhật đúng received quantities và PO version một lần.
5. Ghi tất cả stock/moving-average/cost-layer effects theo thứ tự warehouse/item/source ổn định; mỗi dòng giữ receipt ID riêng và outbox source riêng. Sau đó mới tạo **một journal GRNI** gồm cặp inventory debit/GRNI credit cho từng dòng, không aggregate mất lineage.
6. Numbering của journal chạy một lần ở cuối các business locks; seal document → audit → idempotency completion → commit durable. Source rows/header/PO/stock/layers/journal/outbox và completion cùng transaction; lỗi ở bất kỳ dòng hoặc journal làm rollback toàn bộ. Không gọi handler một dòng trong vòng lặp nhiều transaction.

Một document dùng chung currency/ledger; transaction totals và functional totals là tổng các amount đã round đúng currency policy. Quantity, prices, conversion và amount API là decimal strings. `PurchasingMath.ComputeAmount`/`ReceiptQuantityMath` giữ intermediate chính xác bằng BigInteger; functional FX theo policy hiện có. Header journal policy checksum gắn chuỗi snapshot policy từng dòng; mỗi source còn lưu account/policy/functional amount để đối chiếu.

`purchasing.goods_receipt_document` là aggregate mới; `goods_receipt` giữ line/effect IDs hiện có, thêm document ID/line number và snapshots. Matching/return tiếp tục tham chiếu receipt line ID; không tự tạo AP invoice hay payment. Dòng đầu dùng đúng receipt number của header để business uniqueness hiện có còn chặn duplicate với standalone receipt cũ; các dòng sau có line suffix nội bộ.

## Database và rollback

`V0035__atomic_receipt_documents.sql` additive, chưa apply:

- Header company-scoped, ENABLE/FORCE RLS, unique scoped number, FK PO/warehouse/ledger/journal. Posted header immutable; committed document không được còn ở trạng thái assembly draft.
- Child FK header/account và unique document line/source, snapshot đồng bộ, header/line date/warehouse/PO/actor phải khớp. Chặn append sau khi header posted và chặn UPDATE chuyển/attach dòng draft vào header khác; guard posted receipt hiện có bảo vệ toàn bộ cột snapshot mới.
- Deferred verifier trên header kiểm đủ child count/totals, source registry và journal posted đúng ledger/date/currency/policy; mỗi dòng có stock movement/cost layer và đúng cặp GL line theo account/amount; journal chỉ có đúng 2×N lines. Không dùng row trigger tính SUM ledger cho mỗi journal line.
- Verifier receipt cũ giữ nguyên nhánh standalone; grouped rows được xác minh qua header chung. Không backfill posted history, không tắt guard để seed/rollback.

Không seed header posted hoặc stock/GL projections để lấp bảng. New header table sẽ được tạo dữ liệu bằng command thực trong WP-10 trên database local tách biệt. Schema/source snapshots phải được giữ khi rollback ứng dụng; writer cũ không hiểu document phải bị chặn hoặc thay bằng bản tương thích, không drop cột/disable triggers để cho ghi tiếp. Không có apply/deploy/production authorization trong task.

## Kiểm chứng đã chuẩn bị và giới hạn

- `PurchasingReceiptDocumentChecks.cs`: multi-line preview/price/UOM/partial; duplicate/over-tolerance/version/policy/mapping reject; lỗi stock dòng sau/journal rollback trong transaction double; một transaction/một journal; source quantities riêng; replay document/standalone không ghi lại; revoke action/warehouse và list ABAC. Transaction double mô hình hóa rollback để kiểm orchestration; không phải bằng chứng PostgreSQL.
- `tests/integration/verify-receipt-document.sql`: probes trên receipt nhiều dòng do API thực tạo tại WP-10, role `erp_app`, context transaction-local; thử sửa posted header/line, append muộn, thiếu assembly/thiếu dòng và kiểm rollback. Script dùng outer ROLLBACK, chưa chạy.
- Sửa assertion trong deferred fixture receipt cũ để đếm outbox theo từng command, không nhầm tổng events tích lũy khi cùng test nhận nhiều lần. Chưa chạy suite/assertions.
- Kết quả build/format/typecheck/lint/parser cuối task được ghi ở `release-state.json` → WP-09 → `atomic_receipt_remediation`. Static checks không xác minh SQL grammar/FK/RLS/trigger/concurrency, browser/a11y hoặc nghiệm thu capability.

| Lệnh static cuối task | Kết quả |
|---|---|
| `dotnet build src/backend/Erp.slnx -c Release --no-restore -warnaserror` | Exit 0; 6 projects, 0 warning/error. |
| `dotnet build tests/Erp.Configuration.Checks/Erp.Configuration.Checks.csproj -c Release --no-restore -warnaserror` | Exit 0; 0 warning/error, không chạy assertions. |
| `dotnet format <solution/check-project> --verify-no-changes --no-restore` | Cả hai exit 0. |
| Web `npm.cmd run typecheck`, `npm.cmd run lint`, `npm.cmd run build` | Đều exit 0; entry gzip 84,71 kB, receipt page 3,58 kB, purchasing list 1,81 kB; không chunk warning. |
| `node tools/harness/check-migrations.mjs` | Exit 0; 35 migrations/163 table definitions/0 errors, Squawk skipped. |
| `node tools/harness/check-fixtures.mjs` | Exit 0; 3 files/55 INSERT/55 trong 163 tables targeted/108 chưa targeted/0 errors; chưa execute SQL. |
| `node tools/harness/check-permission-seed.mjs` | Exit 0; 485 registered keys, không grant mới. |
| `node tools/harness/check-workflows.mjs` | Exit 0; không bước runtime test. |
| `node tools/harness/traceability.mjs --release S1 --require-complete` | Exit 0; 123/123 S1 IDs, 611 files; không phải capability acceptance. |

**Tiếp tục:** AP invoice nhiều dòng/allocation, source approval/version invalidation và match/hold → AP posting/payment; service acceptance, các gaps UX-01/03/04/05 và rà toàn bộ 123 ID S1 theo SEQ-03 trước WP-10. Human usability, legal/country-pack/vendor/HA/DR/production evidence vẫn pending. Không dùng static route/trace count để mở runtime tests hoặc báo S1 code complete.
