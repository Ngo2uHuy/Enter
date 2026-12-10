# SAL-02 / UX-01 — dòng đơn bán và lineage giao/bill

Ngày: 09/12/2026. Trạng thái: **implemented slice — runtime verification pending**, không phải SAL-01..07 hoàn tất hay release code complete.

- ID: SAL-02 chính; SAL-03 policy lookup/rounding, SAL-05/06 source-line attribution; REQ-ORG-03/04, REQ-BIZ-01..04, BP-01/03, UX-01. Thuộc S1, không mở thêm tier.
- Scope: tenant/company xác thực bởi execution scope; composite FK và FORCE RLS trên `sales.sales_order_line`. Item/UOM/customer là tenant master; company override inactive chặn customer; bảng giá bắt buộc cùng company/currency và có hiệu lực ngày đơn.
- Quyền: `sal.order.create/edit/submit/approve/amend/view`; delivery/invoice giữ quyền SAL hiện có. Maker/checker xét cả creator và người sửa gần nhất. UI lookup còn cần các quyền view master/bảng giá hiện hành.
- Kế toán: tạo/sửa/duyệt SO không ghi sổ. Slice này **không bổ sung stock movement/COGS/157 hoặc AR/TAX posting**; PM-001/002/003/013 vẫn cần adapters/gate tương ứng. VAT rate chưa resolve qua tax code/legal binding; không mô tả là snapshot pháp lý đã duyệt.

## Hành vi và contract

`SalesOrderDto.Lines` giữ 1..100 dòng có ID riêng, kể cả cùng SKU, UOM, delivery date, conversion/base quantity, pricing/currency scale snapshots, delivered/billed quantities. Field header item/price và tổng quantities giữ tương thích caller cũ; không dùng chúng để lựa chọn nguồn fulfillment. GET detail trả lines; list chỉ summary (lines rỗng).

`POST /sales/orders` nhận `lines` và `submit` (mặc định true để tương thích). UI lưu draft với submit=false; `PUT /orders/{id}/lines` sửa draft; `POST /orders/{id}/submit`, `/approve`, `/amend` dùng If-Match và idempotency. Payload cũ một item được chuẩn hóa thành một line; `maxDiscountPct` phía client không có thẩm quyền. Giá phải khớp giá cơ sở đã duyệt × hệ số UOM; discount không vượt trần bảng giá. Submit/approve kiểm lại hiệu lực master/policy. Chưa có override reason workflow cho giá vượt policy.

Dòng đã fulfilled không được bỏ hay đổi item/UOM/factor/price/discount/tax/currency scale. Tăng quantity hoặc đổi lịch hợp lệ yêu cầu amendment, reset approval và tăng revision; lượng mới không nhỏ hơn delivered/billed. Service và trigger DB giữ snapshot.

Delivery/invoice command nhận `salesOrderLineId`; thiếu ID chỉ suy ra khi đúng một line. Cùng aggregate khóa `FOR UPDATE` trước khi cập nhật quantities; optimistic version bảo vệ order. Giao vượt line quantity bị chặn. Bill theo shipment đã posted/controlTransferred, đúng order/line, không vượt unbilled delivered minus returns. Request reference replay kiểm fingerprint nghiệp vụ; khác payload trả conflict. Bill từng phần lấy hiệu cumulative rounded totals để không lặp phần dư rounding. Return giữ cùng aggregate lock với billing khi cập nhật returned quantity.

UI chọn master thay UUID, tối đa 100 dòng, hạn discount chỉ đọc, báo vượt, tổng preview BigInt trước rounding; sau lưu hiển thị total server. Lưu nháp và gửi duyệt tách hành động, có mở lại từ danh sách. Khi mutation uncertain, giữ payload/key và chỉ retry cùng intent. Form mới không chứa số chứng từ/ngày/giao dịch giả.

## Migration và khôi phục

`V0031__sales_order_lines.sql` expand/backfill: đơn cũ thành một base-UOM line với id=order.id; delivery/invoice thêm composite source FK. Historical price-list ID/version để NULL vì không có evidence, không giả lập approval. **Old service hardcoded scale0 cho mọi currency**, nên migration giữ scale0 và amounts cũ; đơn mới lấy platform.currency.minor_unit. Không tự restate dữ liệu USD cũ theo scale2. Review dữ liệu lịch sử và approval lại cần thiết trước sử dụng draft cũ.

Migration chưa apply. Khôi phục khi triển khai phải từ snapshot trước migration nếu chưa có write mới; sau write phải forward-fix, không drop lines hoặc cascade mất lineage.

## Kiểm chứng và phần còn lại

`SalesLinesChecks` và cập nhật `SalesPolicyChecks`/`SalesStoreStub` được nối deferred suite: 100/101 lines, cùng SKU khác line, UOM conversion/precision, expired price/invalid customer, client max-discount spoof, USD rounding, trạng thái draft/submit, SoD amender, shipment attribution, invoice replay conflict/partial rounding, immutable fulfilled fields. Đây là test chuẩn bị, **chưa chạy assertions**; stub không chứng minh RLS/concurrency/SQL migration.

Build/typecheck/format/migration static do agent chính tích hợp, evidence ghi ở release work log. Không tự báo pass hoặc chạy runtime khi `code_complete=false`.

Còn cần: thực thi migration/isolation/concurrency ở WP-10 sau code complete toàn S1; SAL-04 credit authoritative/hold integration; SAL-05 reservation + inventory/COGS/157 atomic posting; TAX legal rule snapshot/AR issuance; quote/pricing promo/tier và override policy. UI lookup hiện dùng các list bounded sẵn có, chưa có search/paging đầy đủ, conversion tự động/virtual grid/keyboard formative evidence; unknown outcome chưa durable qua reload. Những gap này ngăn gọi SAL hoặc UX-01 hoàn tất toàn bộ.
