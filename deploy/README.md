# Cấu hình triển khai S1 — WP-00

ID: OPS-01/08; Worker phục vụ lát INT-04/OPS-05. Template không cấp quyền deploy hoặc chứng minh HA/DR/runtime đạt. Theo SEQ-01, chưa chạy container sản phẩm, migration hoặc runtime verification khi toàn S1 chưa code complete. Không đưa thông tin thật vào mẫu.

- `containers/Dockerfile`: hai target `api` và `worker`, build/publish từ lockfiles; không tự apply migration. Runtime dùng user không phải root. Chưa build/scan container hoặc xác minh image digest; trước release phải pin digest, kiểm SBOM/license/security và provenance theo G7.
- `.env.example`: giao diện cấu hình; connection string và BFF client secret lấy từ secret manager. API/worker dùng login riêng kế thừa role `erp_app`/`erp_worker`, không dùng `erp_owner`, superuser hoặc BYPASSRLS. Migrations qua owner/maintenance riêng tại WP-10, không tại startup.
- `iac/variables.tf`: input contract cho environment, cell, immutable images và secret reference, chưa là stack hạ tầng hoàn chỉnh. WP-08 bổ sung provider resources, CloudNativePG synchronous multi-AZ, Barman/PITR, DR khác vùng tại VN, KMS và runbooks. Không coi template là evidence topology/provider đã có.

API cần same-origin TLS reverse proxy, host allowlist thật, cấu hình trusted proxies và DataProtection key ring bền vững dùng chung trước chạy nhiều replica. Cookie BFF/CSRF luôn Secure; không hạ bảo mật cookie để chạy HTTP từ browser. Các phần proxy/key ring/telemetry đầy đủ theo WP-01/08 vẫn chưa được nghiệm thu. Không công bố cổng DB hoặc secret ra public.

Worker lấy placement active theo cell, phân trang và mở DI scope riêng theo tenant cho outbox/job. Quyền actor được handler/policy kiểm lại; retry/lease/inbox là at-least-once, không phải exactly-once với provider. Khi dừng, worker truyền cancellation và để lease chưa hoàn tất được reclaim. Kiểm race, stale lease, fairness, quyền revoke và shutdown tại WP-10.
