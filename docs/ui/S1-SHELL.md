# S1 app shell — thiết kế triển khai

ID: UXD-01/02/07, FND-05, IAM-03. Scope: private app, một tenant/company đã được server xác minh; menu theo permission, không có tác động kế toán. Đọc ERP-EXPERIENCE §2–3 và DECISIONS §9.3.

Baseline theo chỉ đạo 07/12/2026: giao diện hiện đại, rõ, đơn giản và tiết chế; system font tiếng Việt, nền sáng trung tính, xanh dương làm màu nhấn, divider nhẹ, radius 6/8px. Không gradient/glow/glass/hero trang trí hoặc số liệu giả. Dark toggle chờ review tương phản từng component theo EXPERIENCE §2.

| Vùng/state | Desktop | Mobile |
|---|---|---|
| Header | Tên app, company code/name, density, tên người dùng | Menu 44px, company selector co theo phần rộng còn lại |
| Navigation | Sidebar theo module/quyền; có thu gọn | Drawer modal, focus trap/Escape/return focus qua Radix; chọn route thì đóng |
| Content | Breadcrumb và outlet; padding 24px | Nội dung toàn chiều rộng, padding 16px; không ép cạnh sidebar |
| Chuyển company | Dirty confirmation; cancel giữ nguyên context; confirm bỏ selection/cache cũ | Cùng policy |
| Empty/loading/error/denied/conflict | Shared state components, nhãn tiếng Việt; denied không lộ dữ liệu | Cùng policy; touch target/keyboard không phụ thuộc hover |

Route/role inventory ở `src/web/erp/src/routes/registry.ts`; tokens và component inventory ở `src/web/packages/design-system/src`. UX-01..05 vẫn chỉ có đăng ký route bị khóa; tài liệu này không mở khóa luồng đó. Các placeholder không tính là implementation hoàn tất capability.

Đã chuẩn bị phần shell; chưa có visual/usability/a11y runtime evidence. Review 1440/1024/390px, zoom 200%, Vietnamese dài, keyboard/screen reader, company-switch dirty flow, modal focus/resize và contrast tại verification S1. G0-ux vẫn cần formative người thật trên prototype riêng.
