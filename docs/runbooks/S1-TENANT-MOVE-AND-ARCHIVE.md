# Runbook S1 — Danh mục State Di chuyển Tenant & Lưu trữ Sổ đã đóng (V-ARC-02, WP-08)

## 1. Danh mục state bắt buộc khi di chuyển tenant giữa các cell (V-ARC-02)

Schema hai cell **bắt buộc cùng `schema_version`** trước khi di chuyển. Toàn bộ state dưới đây phải được đồng bộ, đóng băng ngắn có fencing (`routing_version` tăng) và đối soát 100% trước khi mở ghi tại cell đích:

| Nhóm state | Bảng / lưu trữ nguồn | Quy tắc đối soát trước–sau |
|---|---|---|
| Định danh & phân quyền | `platform.tenant*`, `company`, `org_unit`, `warehouse`, `identity.*` | Khớp count + hash membership/grants/sessions |
| Số chứng từ liên tục | `platform.numbering_counter` | Khớp tuyệt đối `next_number` và `row_version` theo từng `(company, doc_type, series, period)` |
| Sổ cái & chứng từ | `finance.*`, `receivables.*`, `payables.*`, `treasury.*`, `tax.*`, `assets.*`, `inventory.*`, `purchasing.*`, `sales.*` | Khớp tổng Dr = Cr mọi ledger, control accounts = subledger, tồn kho qty & value |
| Outbox / Inbox / Jobs | `integration.outbox`, `inbox`, `durable_job`, `platform.idempotency_record` | Không mất bản ghi `pending`/`in_progress`/`dlq`; chuyển nguyên `stream_seq` và `owner_token` |
| Cấu hình & Governance | `configuration.*`, `governance.*`, `workflow.*`, `document.*` | Khớp active revision checksum và `secret_reference` Vault/KMS |
| Tệp đính kèm & Snapshot | Object storage (`document.file_asset`, rendered PDF/XML snapshots) | Đối chiếu SHA-256 từng object theo `tenant_id` |

## 2. Lưu trữ sổ đã đóng & Retention (DECISIONS §3, GRC-09)

- **Chứng từ & sổ tài chính đã đóng năm**: lưu trữ tối thiểu **10 năm** (hoặc lâu hơn nếu đang có `legal_hold`).
- **Partition lifecycle**: tạo trước partition tháng mới cho `finance.journal_line`, `inventory.stock_movement`, `audit.audit_event`, `integration.outbox`; **không tự động `DROP` partition** khi chưa đáp ứng đủ 3 điều kiện:
  1. Đã xuất bản lưu trữ bất biến (WORM/Object Lock) kèm SHA-256 manifest đã xác minh.
  2. Hết thời hạn retention bắt buộc và không có `legal_hold`.
  3. Với `integration.outbox`: mọi event trong partition đã được xác nhận publish bền vững và không còn bản ghi `pending`/`in_flight`/`dlq`.
- **Telemetry / log kỹ thuật**: log 30 ngày, trace 7 ngày, tách hoàn toàn khỏi dữ liệu tài chính và không chứa PII/secret.
