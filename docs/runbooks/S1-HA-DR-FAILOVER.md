# Runbook S1 — Chuyển đổi dự phòng HA/DR & Fencing (OPS-06, V-DR-01, L8)

Mục tiêu thiết kế (chưa là kết quả đo thực):
- **HA nội vùng (VN Hà Nội, 3 failure domains)**: RPO = **0** cho acknowledged commits, RTO ≤ **5 phút**.
- **DR khác vùng (VN TP.HCM, async replica)**: RPO ≤ **5 phút**, RTO ≤ **60 phút**.

## 1. Nguyên tắc bất biến không được vi phạm

1. **Không hạ synchronous durability**: `minSyncReplicas = 1`, `dataDurability: required`. Nếu mất toàn bộ synchronous standby, cụm dừng nhận durable financial commit thay vì chuyển sang async để giả availability.
2. **Không split-brain (hai writer cùng tenant)**: mọi lệnh promote DR đều bắt buộc cấp `fencing_token` mới, tăng `routing_version` trên `platform.tenant_placement` và chặn toàn bộ ghi từ cell/primary cũ trước khi mở traffic ghi mới.
3. **Phê duyệt độc lập (OPS-06)**: người yêu cầu (`ops.failover.request`) ≠ người phê duyệt (`ops.failover.approve`), có audit đầy đủ.

## 2. Quy trình Failover nội vùng (HA multi-AZ)

1. CloudNativePG operator phát hiện mất primary và tự bầu synchronous standby có LSN cao nhất trong 2 AZ còn lại.
2. Kiểm tra `erp-cell-01-pooler-rw` (PgBouncer) tự trỏ về primary mới; xác minh `SELECT pg_is_in_recovery()` trả `false`.
3. Xác minh `erp-worker` tái chiếm lease outbox/job đã hết hạn mà không nhân side effect nghiệp vụ (`posting_source_registry` + `idempotency_record`).
4. Đối chiếu kiểm tra tổng phát sinh Nợ = Có trên mọi `finance.journal` trạng thái `posted`.

## 3. Quy trình Failover khác vùng (DR TP.HCM)

1. Lập yêu cầu `POST /api/v1/tenants/{tenantId}/operations/failover` (`mode = "dr_region"`) và xin duyệt độc lập.
2. Cô lập vùng Hà Nội (cắt ingress + thu hồi quyền ghi kết nối DB cũ / fence storage).
3. Promote `erp-cell-01-pg18-dr-hcm`, kiểm tra LSN cuối từ Barman WAL archive, khởi chạy `erp-api`, `erp-worker`, `keycloak` vùng DR cùng KMS key replica.
4. Đối chiếu: tổng số dư GL, trạng thái `einvoice_document` (`pending`/`unknown` phải reconcile provider trước khi phát hành mới theo Q18) và `payment_batch_export` (`exported_unpaid`).
5. Ghi nhận RPO/RTO thực đo và bằng chứng đối soát vào hồ sơ L8.
