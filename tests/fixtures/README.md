# Dữ liệu giả lập S1

Phạm vi: FND/IAM/MDM/FIN/TAX/SAL/PUR/AR/AP/CAS/AST/INV/WFL/DOC/OPS; tenant/company isolation, maker/checker khác người, tiền `numeric`. Fixture phục vụ local verification và xem dữ liệu mẫu; không phải dữ liệu doanh nghiệp, xác nhận pháp lý hoặc benchmark 10 triệu dòng S1.

Nạp trong **một transaction, cùng connection**, theo thứ tự:

1. `s1-foundation.sql`: 3 tenant × 2 company; đủ TT99/TT133/TT58; đối tác, hàng hóa/UOM, kho/vị trí, điều khoản thanh toán, tỷ giá, kỳ kế toán, tài khoản và bút toán nháp cân Nợ/Có.
2. `s1-commercial.sql`: giá/báo giá/đơn bán, credit check, PR/PO/nhận hàng nháp, hóa đơn/công nợ, tạm ứng và đề nghị thanh toán chi phí.
3. `s1-operations.sql`: tài khoản/phiếu thu chi/chuyển tiền/vay nháp, tài sản/chính sách khấu hao/CCDC, giá vốn/điều chỉnh/kiểm kê nháp, workflow, mẫu in/bình luận/task và cảnh báo vận hành.

ID/business values ổn định theo `erp-s1-fixture-v1`; ngày nghiệp vụ cố định quanh 09/12/2026. `created_at` không ghi tường minh dùng thời gian transaction thực. Có đối tác khách/NCC/cá nhân, hàng ngừng kinh doanh, điều khoản 0/15/30/45 ngày, tỷ giá USD/EUR/JPY và trạng thái nháp/chờ duyệt/đã duyệt/hủy/từ chối/hết hạn tùy enum từng bảng. Các trạng thái này không chứng minh luồng chuyển trạng thái đã được nghiệm thu.

Chưa nạp database trong coding. Chỉ nạp sau khi **toàn bộ S1** có bằng chứng code complete hợp lệ theo SEQ-01/03; không tự đổi flag để chạy seed/test. Kiểm tra tĩnh không kết nối DB:

```powershell
node tools/harness/check-fixtures.mjs
```

Sau khi đủ điều kiện WP-10:

```powershell
node tests/integration/run-pg-verification.mjs --keep
```

Runner tạo database mới trên PostgreSQL 18 và 17, áp migration, nạp fixture, rồi kiểm tra SQL/RLS/posting và dữ liệu. Container không mở cổng/không kết nối network; truy cập bằng câu lệnh `docker exec ... psql` được in khi thành công. `--keep` giữ container đã pass để xem data; mặc định xóa container. Chạy lại tạo database mới, không ghi đè chứng từ hoặc làm trùng seed trong DB cũ.

Kết quả thực ở `tools/harness/out/wp10-postgres/results.json` và log từng image. Coverage runtime liệt kê mọi bảng gốc và số dòng; `tools/harness/out/fixtures-static.json` chỉ kiểm tra table/column contract, không chứng minh grammar/FK/triggers/RLS.

Không lấp session/token/secret/chứng thư, issued invoice/bank settlement, posted movements/projections hoặc legal approval bằng dữ liệu giả mạo. Những bảng đó cần luồng sản phẩm hoặc fixture đủ invariant tại verification. Không tắt RLS/triggers/constraints để nạp data. Coverage không đồng nghĩa mọi bảng đã có dữ liệu.
