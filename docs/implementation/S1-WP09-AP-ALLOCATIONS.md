# WP-09 — AP invoice nhiều dòng và source match

Ngày 10/12/2026, Asia/Saigon. Release S1, `WP-09`; **chưa code complete toàn S1, chưa mở WP-10**.

## Phạm vi và căn cứ

- ID: `AP-01/02/03`, `PUR-05`, `CAS-02`; `FIN-04` là dependency của phần accounting còn thiếu. Đây là lát remediation, không phải nghiệm thu toàn bộ các ID.
- Tenant/company: mọi invoice, line, match và payment dùng scope đã xác minh; FK/RLS giữ cùng tenant/company. Lookup AP ngoài scope trả not-found.
- Quyền: `ap.invoice.view/create/cancel/post`, `ap.hold.apply/release`, `ap.prepayment.apply`; `pur.invoice.view/match/approve_exception`; `cas.payment.create/approve/release`. Không thêm role grant. Matcher và invoice maker không tự duyệt exception; invoice maker không tự release dispute hold.
- Baseline: `ERP-BUSINESS-PRACTICES` BP-02/03/04/05/07, nguồn L02 và B01/B06; catalog AP/PUR/CAS, permission matrix, `ERP-DECISIONS` §7/9.4, `BLUEPRINT` SEQ-01/03 và ARCH-TXN-01..06. Đây là thiết kế/code tĩnh, không phải xác minh nghiệp vụ hay pháp luật.

## Hợp đồng triển khai

1. Invoice có các allocation line riêng, quantity/net/tax dạng decimal string. Dòng nguồn giữ PO/PO line/receipt cụ thể; cùng SKU trên nhiều receipt dùng các line riêng, không gộp theo item. Tổng line phải đúng header; lịch sử không được suy hoặc backfill nguồn.
2. Match theo invoice line, giữ PO revision và receipt version; chỉ một kết quả current cho mỗi line. Partial billing được xét trên lượng còn lại, tổng allocation current chưa hủy giữ chỗ nguồn để tránh bill trùng. `tolerance_pct` là tỷ lệ (ví dụ `0.05`), không chia 100 lần nữa.
3. Readiness được tính từ đủ line, nguồn hiện còn approved/posted, revision/version hiện hành và match hoặc exception có người duyệt độc lập. Client `matchStatus` không cấp quyền vượt kiểm tra. PO sửa/reapprove hoặc receipt return làm evidence cũ mất hiệu lực; phải match lại.
4. Dispute hold và match exception là hai điều kiện riêng. Release dispute không tự biến một match sai/thiếu/stale thành exception được duyệt.
5. Treasury kiểm AP ở cả create, approve và release: tồn tại trong scope, đã posted với journal, không hold, đúng ledger/supplier/currency, amount không vượt outstanding và match vẫn current. Khóa nguồn PO/receipt trước invoice tới cuối transaction.
6. Retry dựng lại projection sau kiểm quyền; không thực hiện mutation lần hai. Unknown outcome ở UI giữ nguyên intent/key; không coi timeout là thành công.

## Tác động kế toán và khoảng trống bắt buộc

PUR-05 chỉ match/hold, không sinh GL. Các thay đổi allocation không ghi tồn hay tạo công nợ posted.

**PM-022 chưa được triển khai đầy đủ:** cần adapter server clear GRNI theo giá trị/rate gốc của receipt, phân bổ delta giá còn tồn/đã xuất, FX và VAT/AP theo mapping đã duyệt. `PostInvoiceAsync` chặn bằng `ap.invoice.posting_policy_unavailable`; không nhận journal tùy ý từ client và không cho posted với journal null. Đây là chức năng còn thiếu, không phải chỉ còn verification hoặc legal gate.

Cash release hiện vẫn thiếu posting/allocation làm giảm outstanding và reservation giữa các payment document khác nhau. Việc kiểm amount tại từng bước **không chứng minh chống trả trùng** hoặc cash/GL reconciliation.

Còn phải hoàn thiện AP submit/approval, due schedule, AP-10 tax acceptance nối với posting; service acceptance, purchase return stock/GL, UX-01/03/04/05 và rà toàn bộ 123 ID S1 theo SEQ-03. Human usability, TT58/statutory approval, provider và HA/DR evidence vẫn pending. Không mở production.

## Migration và khôi phục

`V0036__ap_invoice_allocations.sql` là migration additive; chưa apply. Giữ dữ liệu/match cũ, không giả lập approval snapshot cho lịch sử; evidence thiếu phải match lại. Khôi phục khi verification phát hiện lỗi bằng forward-fix có review; không tự xóa line/source đã được dùng hoặc sửa posted record. Khi chưa có đường chuyển đổi tương thích, không rollback binary cũ để bỏ qua source readiness.

## Kiểm chứng

Đang tích hợp implementation và review. Kết quả static cuối cùng và danh sách regression suite sẽ được cập nhật sau khi code của lát này ổn định. **Không chạy runtime/unit/integration/E2E, không apply migration hoặc load fixture** trước toàn S1 code complete.
