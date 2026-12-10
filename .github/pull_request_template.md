## ID yêu cầu/chức năng
<!-- Ví dụ: FIN-03, INV-05 (ID trong plans/release-manifest.json) -->

## Phạm vi tenant/company
<!-- tenant-shared | company-scoped | control-plane; cách giữ isolation (RLS, filter, test dự kiến) -->

## Quyền
<!-- Permission/scope/SoD liên quan (ERP-PERMISSION-MATRIX); "không đổi" nếu không chạm -->

## Tác động kế toán
<!-- Posting liên quan (ERP-POSTING-MATRIX) hoặc "không posting" -->

## Bằng chứng kiểm chứng
<!-- Static check đã chạy (build/lint/typecheck/traceability/check-migrations), liên kết tài liệu; KHÔNG ghi test runtime nếu release chưa code complete -->

## Trạng thái test
- [ ] pending (release chưa code complete, test chạy ở verification của release)
- [ ] run (đã chạy sau code complete, đính kèm kết quả)
