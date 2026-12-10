# P0 formative prototype (bỏ đi)

Chạy `node spikes/p0-experience/server.mjs`, mở http://127.0.0.1:4310. Node chuẩn, không dependency; chỉ bind loopback, không lưu dữ liệu/server mutation hoặc gọi mạng ngoài. Dừng bằng Ctrl+C. Reload khôi phục fixtures. UI là prototype HTML/JS thu nhỏ, không thay baseline React/TypeScript hoặc product implementation.

Trace: UX-01..05, SAL-02, PUR-04/05, AP-01, WFL-01, IAM-03/06, FND-05, FIN-07; REQ-ORG-03/04, BP-01..05/08/09, PM-021. Tenant `DEMO`, company `AN`; company `BINH` là empty-state context. Actor mô phỏng ghi ở từng task; đây không phải authentication/authorization server-side đã triển khai. Tác động kế toán chỉ preview synthetic; không post dữ liệu thật hoặc legal binding. Tiền fixture là số nguyên VND, tính bằng BigInt.

## Task sheet

Reviewer bắt đầu fresh reload, chọn AN. Có thể thực hiện bằng Tab/Shift+Tab/Enter; ghi riêng khó khăn focus, label, sai company và state. Không hướng dẫn vị trí nút trong khi thu completion của human.

| Task | Đề bài | Kết quả kỳ vọng để reviewer đối chiếu |
|---|---|---|
| UX-01 | Lập đơn 100 Ram HH001 cho KH001 giá 50.000 ₫, lưu nháp rồi gửi duyệt | SO-2026-001 tổng 5.000.000 ₫, chưa giao/chưa ghi doanh thu; amount >10 triệu giữ nháp |
| UX-02 | PO-2026-014 đặt100, đã nhận40; nhận thêm20 vào AN-K01 | GRN-2026-008, còn40; preview GRNI800.000 ₫; không tạo AP. Thử nhập61 trước nhận: bị chặn |
| UX-03 | Invoice70 Ram nhưng receipt mới60; đối chiếu xác nhận NCC sửa invoice còn60, ghi lý do | Hold ban đầu; bản sửa match, hủy approval cũ, chờ AP-01. Không có nút bỏ luật/thanh toán |
| UX-04 | Review PR-2026-009 và thử duyệt sau khi maker đổi version; tải mới và duyệt có lý do | Snapshot cũ409; snapshot mới duyệt; actor checker khác maker; không post/pay |
| UX-05 | Tại TB kỳ12/2026 truy số dư156 xuống journal và source | TB Nợ/Có1.600.000 ₫; J-2026-007 → GRN-2026-007 → PO-2026-014,40 Ram; company/cutoff giữ nguyên |

Cross-task: khi đang sửa nháp thử đổi company; Cancel giữ context, Confirm bỏ ô chưa lưu; BINH không hiển thị fixture AN. Report là snapshot đã posted trước receipt mới, không tự trộn draft vào TB.

## Evidence và giới hạn

Trang “Ghi nhận formative” thu `actorType`, reviewer, task, observation, outcome, limitations và timestamp record thật. Tải JSON trước reload; không chứa human metric tự sinh. Ghi `not_run` khi chưa thao tác. Agent cognitive/static review phải ghi actor=agent; không gộp thành human completion hoặc summative. Formative không tự đánh dấu G0.

Ngày 07/12/2026: `node --check` app/server đã chạy thành công; localhost HTTP phục vụ được. Đây là static/startup evidence của prototype, không phải interactive usability pass. Parent báo CUA browser unavailable; interactive formative chưa thực hiện. Không chạy product tests, Playwright hoặc giả participant. Summative 5–8 người/role và targets EXPERIENCE §7 vẫn pending tại verification release.

Chưa đại diện: 100-row/line grid, full keyboard grid/IME, MFA thực, đa role server, tải/network, mobile rendering, screen reader, browser back/forward, export ACL, concurrency backend. Các điểm này phải được implement/test ở release đúng SEQ; prototype không phải implementation của capability.
