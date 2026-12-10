# Static cognitive walkthrough — 07/12/2026

Actor: coding agent; phương pháp đọc source/task sheet, kiểm cú pháp Node và HTTP startup. **Không thao tác browser; không participant human, không completion/time metric; interactive formative `not_run`.** Parent xác nhận CUA browser không khả dụng. Không thay evidence usability/G0.

| Task | Quan sát source | Finding đã sửa | Còn cần quan sát thật |
|---|---|---|---|
| UX-01 | Qty/BigInt total, credit limit, save/submit, submitted guard/fieldset | Qty nháp trước đây mutate snapshot ngay; nay chỉ copy khi save/submit. Freeze submitted | Focus/validation, bỏ nháp khi đổi context, money/state đọc hiểu |
| UX-02 | PO100/received40, nhận20, giới hạn còn nhận, GRNI preview | Không claim receipt là AP invoice | Người dùng hiểu lượng đợt và lượng tổng; keyboard/errors |
| UX-03 | PO/receipt/invoice 3 cột, hold tới khi quantity hợp lệ; version tăng | Version notice trước đây hardcode2; nay tăng sau sửa | Cách reviewer tìm reason/evidence và hiểu hold |
| UX-04 | Maker/checker labels, snapshot409, tải mới, decision/reason trong state | Reject trước đây chỉ đổi DOM badge, quay lại hiển thị approved; nay decision lưu bền trong RAM và render đúng, reason escaped | Stale snapshot, đọc thay đổi trước quyết định, focus/announcement |
| UX-05 | TB156/331 cân1,6triệu → J007 → GRN007/PO014/40Ram, cutoff rõ | Tách posted snapshot khỏi receipt đang mô phỏng | Drilldown dễ tìm, back navigation, mobile/zoom |

`node --check` app.js/server.mjs: exit0; `Invoke-WebRequest` root và app.js: HTTP200. Chỉ startup/static evidence; không tuyên bố WCAG, usability targets hoặc product tests pass. Formative tương tác cần thực hiện trên prototype và lưu structured records qua trang “Ghi nhận formative”.
