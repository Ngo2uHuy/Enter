# Runbook S1 — Khôi phục logic 1 tenant từ PITR (OPS-03, V-DR-02)

Áp dụng khi cần khôi phục dữ liệu của **một tenant duy nhất** mà không làm ảnh hưởng các tenant khác trên cùng shared cell và **không bao giờ ghi đè trực tiếp dữ liệu đã `posted`** trên production.

## 1. Kiểm soát hai người & chứng từ bắt buộc

1. Tạo yêu cầu `POST /api/v1/tenants/{tenantId}/operations/backups` (`ops.restore.request`) ghi rõ `backupRef`, `pitrTargetAt` (UTC) và `checksumSha256`.
2. Người phê duyệt độc lập (`ops.restore.approve`, `approved_by ≠ requested_by`) và GD tenant xác nhận phạm vi khôi phục.
3. Người thực thi (`ops.restore.execute`, `executed_by ≠ requested_by`) chỉ thao tác trên môi trường cô lập.

## 2. Quy trình 5 bước

1. **Dựng cụm PITR cô lập**: dùng CloudNativePG `bootstrap.recovery` từ Barman Cloud WAL archive về đúng `pitrTargetAt` trên namespace cô lập (`erp-restore-sandbox`), không nối mạng vào production hoặc provider bên ngoài (tắt worker/outbox relay).
2. **Trích xuất dữ liệu đúng `tenant_id`**: mở transaction với `SET LOCAL app.tenant_id = '<target_tenant_id>'`, kiểm tra bằng `FORCE RLS` không đọc lọt dữ liệu tenant khác.
3. **Đối chiếu với production**: so sánh số dư `finance.ledger_balance_delta`, danh sách `finance.journal`, `inventory.stock_balance`, `receivables.customer_invoice`, `payables.supplier_invoice` và `platform.numbering_counter`; tính SHA-256 manifest chênh lệch.
4. **Hồi phục bằng nghiệp vụ đảo/điều chỉnh**: tuyệt đối không `DELETE`/`UPDATE` journal hoặc stock movement đã `posted` trên production. Lập chứng từ đảo (`FIN-06`) hoặc bút toán điều chỉnh hợp lệ qua API có phê duyệt, idempotency và audit trail trỏ về mã ticket restore.
5. **Hủy cụm sandbox & lưu bằng chứng**: xóa cụm `erp-restore-sandbox` sau khi ký biên bản đối soát, lưu thời gian thực hiện và SHA-256 đối chiếu vào `platform.ops_backup_restore` (`status = 'verified'`).
