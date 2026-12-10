# ERP Permission Matrix theo action — capability tier S

Phiên bản 1.4 — 07/12/2026. Trạng thái: **baseline thiết kế đã chọn theo ủy quyền người dùng**, D1..D13/ADR-015 tại [ERP-DECISIONS](ERP-DECISIONS.md). Security/SoD/signing/runtime vẫn phải được kiểm chứng trước release; không tự cấp quyền hoặc xác nhận danh tính production. Nguồn: CATALOG, ARCH §3 và IAM-03/06/GRC-02; matrix không thay posting/legal matrix.

## 1. Quy ước

| Mục | Quy ước |
|---|---|
| Permission key | `<module>.<resource>.<action>` chữ thường (vd `ar.invoice.post`); module = tiền tố catalog. Dạng `a.b.view/create/edit` là viết gọn nhiều key cùng resource. Key là hợp đồng ổn định |
| Scope | `T` tenant, `C` company, `B` branch/warehouse/cost center, `O` own (do chính user tạo/được giao). Scope hẹp không tự mở rộng |
| Deny-by-default | Không có grant tường minh = từ chối. Mọi role tenant, kể cả ADM, dùng danh sách key tường minh có version; không runtime wildcard tự cấp quyền của module/action mới. ADM không mặc định post/approve/pay hoặc đọc dữ liệu nhạy cảm |
| Kiểm ở server | Mọi command/query/export/print/job/import/webhook kiểm quyền ở server theo tenant/company hiện hành; job chạy bằng quyền actor khởi tạo hoặc service identity có scope cố định. Ẩn menu UI không phải kiểm soát |
| Approve / post / pay | Duyệt, ghi sổ, thực hiện thanh toán là ba quyền riêng; duyệt không đồng nghĩa chi tiền |
| SoD | Kiểm **lúc cấp quyền** (chặn/cảnh báo khi gán role gây conflict, kể cả qua kế thừa/delegation) và **lúc giao dịch** (cùng actor không thực hiện hai bước xung đột trên cùng chứng từ). Xem §5 |
| Dữ liệu nhạy cảm | Lương, ngân hàng/signer, PII, secret, giá trị tồn/giá vốn cần quyền `*.sensitive.view` (hoặc tương đương) riêng + field masking ở API/search/report/export |
| Ngưỡng duyệt | N0/N1/N2 là tham số config tenant (CFG/WFL), không phải số cố định |
| Audit | Mọi action ghi, approve, post, export dữ liệu nhạy cảm, đổi quyền ghi audit (actor, scope, before/after, lý do) |

## 2. Danh mục action chuẩn

| Action | Ý nghĩa | Ghi chú |
|---|---|---|
| `view` | Xem bản ghi/báo cáo trong scope | Field nhạy cảm cần quyền riêng |
| `create` / `edit` | Tạo / sửa ở draft (sau submit chỉ qua amendment có version) | Không tác động sổ |
| `submit` | Gửi duyệt | Khóa nội dung theo version |
| `approve` | Duyệt/từ chối theo workflow + ngưỡng | Không tự ghi sổ/chi tiền |
| `post` | Ghi sổ/phát hành/hiệu lực | Sinh journal/movement/số pháp lý; bất biến |
| `reverse` / `adjust` | Đảo/điều chỉnh chứng từ đã post bằng nghiệp vụ đối ứng | Lý do + tham chiếu gốc; tách khỏi `post` |
| `cancel` / `void` | Hủy chứng từ chưa post / vô hiệu theo luật | Chứng từ pháp lý theo TAX-04 |
| `close_period` / `reopen_period` | Khóa / mở lại kỳ | `reopen_period` là quyền riêng, step-up + lý do + thông báo |
| `import` | Nạp hàng loạt | Cùng validation/quyền với UI; dry-run trước commit |
| `export` / `print` | Xuất file / in | Quyền riêng; đã export không thu hồi nên có audit |
| `configure` | Đổi cấu hình/master/policy | Config nhạy cảm cần maker/checker (CFG-07) |
| `admin` | Quản trị user/quyền/tenant | Không tự cấp quyền nhạy cảm cho chính mình |
| `support` | Hỗ trợ vendor/impersonate | Break-glass: thời hạn, lý do, ticket, đồng ý tenant, audit |

## 3. Vai trò mặc định (template; tenant tùy biến được, vẫn chịu SoD §5)

| Mã | Vai trò | Trách nhiệm chính |
|---|---|---|
| ADM | Admin tenant | Cấu hình tenant, user, role; **không** mặc định post/approve/pay |
| KTT | Kế toán trưởng | Duyệt/ghi sổ (không post bút toán tay mình duyệt), khóa kỳ, đề nghị mở kỳ, đảo/điều chỉnh, BCTC |
| KTTH | Kế toán tổng hợp | Sổ cái, lập + post bút toán tay (KTT duyệt), kết chuyển, thuế, TSCĐ, báo cáo; đối chiếu tiền |
| KTCN | Kế toán công nợ | AR/AP: hóa đơn, đối chiếu, allocate |
| KTK | Kế toán kho | Giá vốn, duyệt điều chỉnh/kiểm kê (kế toán), đối chiếu kho-GL |
| TQ | Thủ quỹ | Chi/thu quỹ theo duyệt; không đối chiếu |
| TK | Thủ kho | Nhập/xuất/chuyển/kiểm kê vật lý |
| NVB | NV bán hàng | Lead, báo giá, đơn bán (O/B) |
| QLB | Quản lý bán hàng | Duyệt giá/chiết khấu/credit override, trả hàng |
| NVM | NV mua hàng | Requisition, PO |
| QLM | Quản lý mua hàng | Duyệt PO, giá/NCC |
| HR | HR/payroll | Hồ sơ nhân sự, lương, BHXH, TNCN |
| GD | Giám đốc/người phê duyệt | Duyệt theo ngưỡng cao; duyệt mở lại kỳ/unlock cutover, gán role nhạy cảm (SOD-15) |
| KIT | Kiểm toán/chỉ đọc | View/export có kiểm soát, không ghi |
| SUP | Support vendor (break-glass) | Chỉ khi có đồng ý tenant + ticket; không đọc dữ liệu nhạy cảm mặc định |

Vai trò không liệt kê = không có quyền. KIT luôn chỉ view/export (không ghi); ở các dòng dưới chỉ nêu khi có ngoại lệ. "Platform" = role vận hành nền tảng, nằm ngoài role tenant.

## 4. Bảng chính theo capability tier S

Mọi dòng kế thừa §1. Scope là scope tối đa của role mặc định.

### 4.1 FND — Tổ chức, tenant, subscription

| Catalog ID | Permission key | Action | Vai trò mặc định | Scope | Điều kiện/ghi chú |
|---|---|---|---|---|---|
| FND-01 | `fnd.tenant.create`, `fnd.tenant.view`, `fnd.tenant.suspend` | create, view, admin | Platform: create/suspend; ADM: view | T | Provisioning idempotent; role platform tách khỏi mọi role tenant; owner đầu tiên có audit |
| FND-02 | `fnd.legal_entity.view`, `fnd.legal_entity.create`, `fnd.legal_entity.edit`, `fnd.legal_entity.configure` | view, create, edit, configure | ADM: view/create/configure; KTT: view/configure | T | Đổi currency/mã thuế sau posting bị chặn; sửa MST/pháp nhân cần maker/checker |
| FND-03 | `fnd.org_unit.view`, `fnd.org_unit.create`, `fnd.org_unit.edit` | view, create, edit | ADM, KTT: create/edit; GD: view | C | Hiệu lực theo ngày; không xóa nếu đã dùng |
| FND-04 | `fnd.warehouse.view`, `fnd.warehouse.create`, `fnd.warehouse.edit` | view, create, edit | ADM: create/edit; TK: view (kho mình); KTK: view | B | User kho A không thấy kho B; gán thủ kho là ABAC theo kho |
| FND-05 | `fnd.membership.view`, `fnd.context.switch` | view, switch | Mọi user có membership | C | Chỉ chuyển sang company đã cấp; đổi context xóa cache/token cũ |
| FND-06 | `fnd.entitlement.view`, `fnd.entitlement.configure` | view, configure | ADM: view; Platform: configure | T | ADM không tự nâng entitlement; thay đổi có audit |

### 4.2 IAM — Identity, quyền

| Catalog ID | Permission key | Action | Vai trò mặc định | Scope | Điều kiện/ghi chú |
|---|---|---|---|---|---|
| IAM-01 | `iam.session.view`, `iam.session.revoke`, `iam.auth_policy.configure` | view, admin, configure | ADM; user tự thu hồi session mình (O) | T | MFA bắt buộc cho role tài chính/admin |
| IAM-02 | `iam.user.invite`, `iam.user.view`, `iam.user.suspend`, `iam.membership.end` | create, view, admin | ADM | T | Link mời một lần, expiry, đúng người nhận; không mời vào role vi phạm SoD; mời/gán vào role nhạy cảm cần duyệt người thứ hai (SOD-15) |
| IAM-03 | `iam.role.view`, `iam.role.create`, `iam.role.edit`, `iam.grant.assign`, `iam.grant.revoke`, `iam.grant.view`, `iam.grant.approve_sensitive` | view, create, edit, admin, approve | ADM: assign/revoke; GD hoặc KTT (theo cấu hình): approve_sensitive; KIT: view | T/C | Không tự cấp quyền nhạy cảm cho mình; gán role chạy SoD grant-time. Cấp/mở rộng role nhạy cảm chỉ hiệu lực sau người thứ hai ≠ người đề xuất duyệt; sửa nội dung role đang dùng cũng chịu rule này, không leo thang qua role.edit. Revoke/suspend khẩn cấp nhằm giảm quyền có hiệu lực ngay, invalidate cache/session rồi audit/thông báo và review sau; khôi phục là cấp quyền mới. ADM không gán role nhạy cảm cho tài khoản do chính mình tạo khi chưa có duyệt (SOD-15) |

### 4.3 MDM — Master data

| Catalog ID | Permission key | Action | Vai trò mặc định | Scope | Điều kiện/ghi chú |
|---|---|---|---|---|---|
| MDM-01 | `mdm.party.view`, `mdm.party.create`, `mdm.party.edit`, `mdm.party.bank.view`, `mdm.party.bank.edit`, `mdm.party.merge` | view, create, edit | Khách: NVB/QLB/KTCN; NCC: NVM/QLM/KTCN; merge: KTT/ADM | T (party), C (override) | **Tài khoản ngân hàng NCC nhạy cảm**: `bank.edit` riêng, chỉ KTT/KTCN, duyệt bởi người khác + xác minh lại; SoD SOD-01 |
| MDM-02 | `mdm.item.view`, `mdm.item.create`, `mdm.item.edit`, `mdm.item.deactivate` | view, create, edit, cancel | TK/NVM/KTK: view/create; QLB/QLM: deactivate; KTT: đổi tài khoản mặc định | C | Đổi tài khoản mặc định/costing chỉ KTT; ngừng bán không xóa lịch sử |
| MDM-03 | `mdm.uom.view`, `mdm.uom.configure` | view, configure | ADM, KTK: configure; mọi role: view | T | Đổi conversion sau khi có movement cần KTK duyệt |
| MDM-04 | `mdm.fx_rate.view`, `mdm.fx_rate.edit`, `mdm.fx_rate.import`, `mdm.fx_rate.approve` | view, edit, import, approve | KTTH: edit/import; KTT: approve | C | Rate đã dùng posted không sửa hồi tố; override tay cần duyệt |
| MDM-05 | `mdm.terms.configure`, `mdm.address.edit`, `mdm.tax_reg.edit`, `mdm.terms.view` | view, configure, edit | ADM, KTT: configure/edit | C | Đổi terms mặc định chỉ ảnh hưởng chứng từ mới |
| MDM-06 | `mdm.coa.view`, `mdm.coa.create`, `mdm.coa.edit`, `mdm.coa.deactivate`, `mdm.dimension.configure` | view, create, edit, configure | KTT: create/edit/configure; KTTH: view + đề xuất | C | Chặn xóa account đã dùng; maker/checker; không bật/tắt dimension bắt buộc khi kỳ đã khóa |

### 4.4 WFL / DOC

| Catalog ID | Permission key | Action | Vai trò mặc định | Scope | Điều kiện/ghi chú |
|---|---|---|---|---|---|
| WFL-01 | `wfl.request.submit`, `wfl.request.approve`, `wfl.request.reject`, `wfl.request.view`, `wfl.policy.configure` | submit, approve, configure | Submit: người tạo (O); approve: QLB/QLM/KTT/GD theo policy; configure: ADM + KTT | C | Người tạo không tự duyệt; delegate cần delegation có hạn; reject bắt buộc lý do |
| DOC-01 | `doc.file.view`, `doc.file.upload`, `doc.file.delete`, `doc.file.download`, `doc.file.restrict` | view, create, cancel, export | Mọi role theo chứng từ mình có quyền; ADM: policy | Theo chứng từ cha | File kế thừa quyền chứng từ; restricted cần ACL; xóa = soft delete, không xóa file của chứng từ posted |
| DOC-02 | `doc.template.view`, `doc.template.configure`, `doc.document.print` | view, configure, print | ADM, KTT: configure; người có quyền chứng từ: print | C | Bản phát hành là snapshot; in lại ghi "bản sao" + audit |
| DOC-03 | `doc.comment.view`, `doc.comment.create`, `doc.task.create`, `doc.task.assign` | view, create | Mọi role có quyền xem chứng từ | Theo chứng từ | Mention/notification chỉ tới người đủ quyền |
| DOC-04 | `doc.search.query`, `doc.search.restricted_view` | view | Mọi role (lọc theo quyền); KIT | Theo từng kết quả | Snippet không lộ file restricted; lọc ACL tại thời điểm truy vấn |
| DOC-06 | `doc.sign.request`, `doc.sign.execute`, `doc.sign.certificate.configure`, `doc.sign.certificate.view` | create, post (ký), configure | Ký: người được ủy quyền (GD/KTT); certificate: ADM + KTT | C | Khóa/HSM chỉ tham chiếu; ký cần step-up MFA; người ký ≠ người lập khi policy yêu cầu |

### 4.5 CRM

| Catalog ID | Permission key | Action | Vai trò mặc định | Scope | Điều kiện/ghi chú |
|---|---|---|---|---|---|
| CRM-01 | `crm.lead.view`, `crm.lead.create`, `crm.lead.edit`, `crm.lead.assign`, `crm.lead.convert`, `crm.lead.import`, `crm.lead.export` | view, create, edit, import, export | NVB: view/create/convert (O); QLB: assign/import/export | O/B | Phát hiện trùng khi convert; export lead (PII) quyền riêng |
| CRM-02 | `crm.account.view`, `crm.account.create`, `crm.account.edit`, `crm.contact.view`, `crm.contact.edit`, `crm.consent.edit` | view, create, edit | NVB (O), QLB (B) | O/B | Consent/opt-out là dữ liệu cá nhân, ghi kèm bằng chứng (GRC-09) |
| CRM-03 | `crm.opportunity.view`, `crm.opportunity.create`, `crm.opportunity.edit`, `crm.opportunity.advance`, `crm.opportunity.close` | view, create, edit | NVB (O), QLB (B) | O/B | Stage có field/approval bắt buộc theo policy |
| CRM-04 | `crm.activity.view`, `crm.activity.create`, `crm.activity.edit` | view, create, edit | NVB (O), QLB (B) | O/B | Delegate thao tác theo hạn ủy quyền |

### 4.6 SAL — Bán hàng

| Catalog ID | Permission key | Action | Vai trò mặc định | Scope | Điều kiện/ghi chú |
|---|---|---|---|---|---|
| SAL-01 | `sal.quote.view`, `sal.quote.create`, `sal.quote.edit`, `sal.quote.submit`, `sal.quote.approve`, `sal.quote.cancel`, `sal.quote.print` | view, create, edit, submit, approve, cancel, print | NVB: create/submit (O); QLB: approve | O/B | Duyệt khi chiết khấu > N1; quote hết hạn cần xác nhận lại |
| SAL-02 | `sal.order.view`, `sal.order.create`, `sal.order.edit`, `sal.order.submit`, `sal.order.approve`, `sal.order.cancel`, `sal.order.amend` | view, create, edit, submit, approve, cancel | NVB: create/submit; QLB: approve ≤ N1; GD: approve > N1; KTCN/KTK: view | O/B | Sửa amount sau duyệt reset duyệt; hủy đơn đã giao cần reverse |
| SAL-03 | `sal.price_list.view`, `sal.price_list.configure`, `sal.price_list.approve`, `sal.discount.override` | view, configure, approve | QLB: configure/override trong hạn; GD: approve vượt hạn; NVB: view | C | Effective date + maker/checker; override ghi lý do |
| SAL-04 | `sal.credit_check.view`, `sal.credit_hold.override`, `sal.credit_hold.release` | view, approve | QLB: override ≤ N1; GD/KTT: > N1; KTCN: view | C | Người override ≠ người lập đơn; override có lý do + hạn; hạn mức do AR-06 sở hữu |
| SAL-05 | `sal.reservation.view`, `sal.reservation.create`, `sal.reservation.release`, `sal.delivery.view`, `sal.delivery.create`, `sal.delivery.post`, `sal.backorder.view` | view, create, post, cancel | NVB: reservation; TK: delivery post (kho mình); QLB: release | B | Giao vượt tolerance cần QLB duyệt; post giao hàng sinh movement (INV) |
| SAL-06 | `sal.invoice_request.create`, `sal.invoice_request.view`, `sal.invoice_request.cancel` | create, view, cancel | NVB/QLB: create; KTCN: view | B | Chỉ tạo yêu cầu; số/ký thuộc TAX-12, công nợ AR-01; idempotent |
| SAL-07 | `sal.return.view`, `sal.return.create`, `sal.return.submit`, `sal.return.approve`, `sal.return.post`, `sal.credit_note.request` | view, create, approve, post | NVB: create; QLB: approve; TK: nhận hàng trả (post); KTCN: credit note qua AR-03 | B | Không vượt số lượng gốc; người duyệt ≠ người lập |

### 4.7 PUR — Mua hàng

| Catalog ID | Permission key | Action | Vai trò mặc định | Scope | Điều kiện/ghi chú |
|---|---|---|---|---|---|
| PUR-01 | `pur.requisition.view`, `pur.requisition.create`, `pur.requisition.submit`, `pur.requisition.approve`, `pur.requisition.cancel` | view, create, submit, approve, cancel | Mọi NV (O); trưởng bộ phận/QLM/GD: approve | B (cost center) | Duyệt theo cost center + ngưỡng; hold ngân sách chỉ khi BUD bật |
| PUR-03 | `pur.order.view`, `pur.order.create`, `pur.order.edit`, `pur.order.submit`, `pur.order.approve`, `pur.order.amend`, `pur.order.cancel`, `pur.order.print` | view, create, edit, submit, approve, cancel, print | NVM: create/submit; QLM: approve ≤ N1; GD: > N1 | B/C | Change order sau duyệt tái duyệt; NVM không duyệt PO mình |
| PUR-04 | `pur.receipt.view`, `pur.receipt.create`, `pur.receipt.post`, `pur.receipt.reverse` | view, create, post, reverse | TK: create/post (kho mình); NVM: view; KTK: reverse | B | Nhận vượt tolerance cần QLM; người nhận ≠ người tạo PO (SOD-09) |
| PUR-05 | `pur.invoice.view`, `pur.invoice.match`, `pur.invoice.hold`, `pur.invoice.approve_exception` | view, edit, adjust, approve | KTCN: match/hold; QLM: approve_exception; NVM: view | C | Chỉ đối chiếu 2/3 chiều + hold, **không sinh bút toán**; hóa đơn NCC nhập/post ở AP-01 (`ap.invoice.post`). Match fail block post/thanh toán; override exception có lý do + người ≠ người lập |
| PUR-06 | `pur.return.view`, `pur.return.create`, `pur.return.approve`, `pur.return.post` | view, create, approve, post | NVM: create; QLM: approve; TK: xuất trả; KTCN: debit note | B | Không vượt số lượng còn được trả |

### 4.8 INV — Tồn kho

| Catalog ID | Permission key | Action | Vai trò mặc định | Scope | Điều kiện/ghi chú |
|---|---|---|---|---|---|
| INV-01 | `inv.stock.view`, `inv.stock.view_value` | view | TK: số lượng (kho mình); KTK/KTT/GD: + giá trị; NVB: available | B | Giá trị tồn/giá vốn là nhạy cảm, quyền riêng |
| INV-02 | `inv.movement.view`, `inv.movement.create`, `inv.movement.post`, `inv.movement.reverse` | view, create, post, reverse | TK: create/post (kho mình); KTK: reverse | B | Movement bất biến; sai sót đảo bằng movement mới; replay idempotent |
| INV-03 | `inv.transfer.view`, `inv.transfer.create`, `inv.transfer.submit`, `inv.transfer.ship`, `inv.transfer.receive`, `inv.transfer.cancel` | view, create, post | TK kho xuất: ship; TK kho nhận: receive; QLB/KTK: approve liên chi nhánh | B (hai kho) | Người ship ≠ người receive; không tăng tồn đích khi chưa receive |
| INV-04 | `inv.adjustment.view`, `inv.adjustment.create`, `inv.adjustment.submit`, `inv.adjustment.approve`, `inv.adjustment.post`, `inv.adjustment.reverse` | view, create, submit, approve, post, reverse | TK/KTK: create/submit; KTK: post (sau duyệt); KTT: approve; GD: approve thêm > N1 | B | Bắt buộc lý do; thủ kho không tự duyệt/post điều chỉnh mình (SOD-07); người duyệt ≠ người post (SOD-04) |
| INV-05 | `inv.count.view`, `inv.count.create`, `inv.count.freeze`, `inv.count.record`, `inv.count.approve_variance`, `inv.count.post` | view, create, approve, post | TK: freeze/record; KTK: create/post (sau duyệt); KTT: approve_variance | B | Người đếm ≠ người duyệt chênh lệch; người duyệt ≠ người post (SOD-04); blind count nếu policy |
| INV-06 | `inv.costing.view`, `inv.costing.configure`, `inv.costing.run`, `inv.costing.adjust`, `inv.costing.close` | view, configure, post, adjust | KTK: view/run; KTT: configure/adjust/close | C | Đổi phương pháp chỉ KTT + hiệu lực đầu kỳ; chạy lại idempotent; adjust tạo bút toán |
| INV-13 | `inv.transfer_doc.create`, `inv.transfer_doc.issue`, `inv.transfer_doc.view`, `inv.transfer_doc.cancel` | create, post, cancel | TK: create; QLB/KTK: issue; KTT: cancel | B | Rule pack VN cần xác minh; phát hành điện tử qua TAX-12/DOC-06; số liên tục |

### 4.9 FIN — Sổ cái

| Catalog ID | Permission key | Action | Vai trò mặc định | Scope | Điều kiện/ghi chú |
|---|---|---|---|---|---|
| FIN-01 | `fin.ledger.view`, `fin.ledger.configure`, `fin.account.view` | view, configure | KTT: configure; KTTH/KIT: view | C | Maker/checker; không đổi khi kỳ đã khóa |
| FIN-02 | `fin.period.view`, `fin.period.soft_close`, `fin.period.hard_close`, `fin.period.reopen_request`, `fin.period.reopen`, `fin.period.adjust_in_softclose` | view, close_period, reopen_period, adjust | KTT: soft/hard close, reopen_request, adjust; KTTH: view; GD: reopen (duyệt + mở) | C | `reopen` là quyền riêng: KTT đề nghị, GD duyệt; step-up MFA, lý do, thông báo, audit; không cấp `fin.period.reopen` cùng user với `fin.journal.post` (SOD-10); soft-close chỉ KTT/closer post adjustment |
| FIN-03 | `fin.journal.view`, `fin.journal.create`, `fin.journal.edit`, `fin.journal.submit`, `fin.journal.approve`, `fin.journal.post`, `fin.journal.cancel` | view, create, submit, approve, post, cancel | KTTH (hoặc người lập): create/submit/post; KTT: approve; KIT: view | C | Maker/checker: người lập ≠ người duyệt, người duyệt ≠ người post (SOD-04); template KTT không có `fin.journal.post` — tenant gán thêm cho KTT thì kiểm SoD lúc cấp chặn (SOD-04/10); journal tay > N1 cần KTT; kỳ khóa chặn |
| FIN-04 | `fin.posting.view`, `fin.posting.mapping.configure`, `fin.posting.mapping.approve`, `fin.posting.retry` | view, configure, approve | KTT: configure/approve; KTTH: view/retry; System: post | C | Mapping có version + maker/checker; user không post tay thay engine; retry idempotent |
| FIN-05 | `fin.recurring.view`, `fin.recurring.create`, `fin.recurring.edit`, `fin.recurring.approve`, `fin.recurring.run`, `fin.recurring.suspend` | view, create, approve, post | KTTH: create; KTT: approve; System: run | C | Template duyệt một lần; chạy bằng service identity; reversal đúng kỳ mở |
| FIN-06 | `fin.journal.reverse`, `fin.journal.correct` | reverse, adjust | KTTH: đề xuất; KTT: post | C | Lý do + tham chiếu; người đề xuất ≠ người post; kỳ khóa cần reopen |
| FIN-07 | `fin.report.view`, `fin.report.export`, `fin.report.drilldown` | view, export | KTT/KTTH/GD/KIT | C | Drill-down theo quyền nguồn; export có audit |
| FIN-08 | `fin.cashflow.view`, `fin.cashflow.configure`, `fin.cashflow.export` | view, configure, export | KTT: configure; KTTH/GD/KIT: view | C | Chọn phương pháp trực tiếp/gián tiếp là config có duyệt |
| FIN-09 | `fin.fx_reval.view`, `fin.fx_reval.run`, `fin.fx_reval.post`, `fin.fx_reval.reverse` | view, post, reverse | KTTH: run (preview); KTT: post/reverse | C | Chạy lại idempotent; kỳ khóa chặn; tỷ giá từ MDM-04 |
| FIN-17 | `fin.statutory.view`, `fin.statutory.generate`, `fin.statutory.approve`, `fin.statutory.export`, `fin.statutory.print` | view, post, export, print | KTTH: generate; KTT: approve; GD: ký; KIT: view | C | Mẫu pháp lý theo pack VN có version; bản phát hành là snapshot |
| FIN-18 | `fin.closing_entry.preview`, `fin.closing_entry.post`, `fin.closing_entry.reverse` | view, post, reverse | KTT: post/reverse; KTTH: preview | C | Chỉ sau khóa kỳ con; kết chuyển năm cần step-up + GD duyệt |
| FIN-19 | `fin.branch_ledger.view`, `fin.branch_ledger.post`, `fin.interbranch.reconcile`, `fin.interbranch.approve` | view, post, adjust | KTTH chi nhánh (B): view/post; KTT: reconcile/approve | B/C | Kế toán chi nhánh chỉ B của mình; chênh lệch 136/336 do KTT duyệt |
| FIN-20 | `fin.translation.view`, `fin.translation.configure`, `fin.translation.run`, `fin.translation.post` | view, configure, post | KTT: configure/post; KTTH: run | C | Rule tỷ giá có version; chạy lại tạo version mới |
| FIN-21 | `fin.provision.view`, `fin.provision.calculate`, `fin.provision.approve`, `fin.provision.post`, `fin.provision.reverse` | view, approve, post, reverse | KTCN/KTK: calculate; KTT: approve/post; GD: approve > N1 | C | Cơ sở tính có evidence; người tính ≠ người duyệt |

### 4.10 AR — Phải thu

| Catalog ID | Permission key | Action | Vai trò mặc định | Scope | Điều kiện/ghi chú |
|---|---|---|---|---|---|
| AR-01 | `ar.invoice.view`, `ar.invoice.create`, `ar.invoice.edit`, `ar.invoice.submit`, `ar.invoice.approve`, `ar.invoice.post`, `ar.invoice.cancel`, `ar.invoice.export`, `ar.invoice.print` | view, create, edit, submit, approve, post, cancel, export, print | KTCN: create/submit/post ≤ N1; KTT: approve/post > N1; NVB: view (O); KIT: view/export | C | Decimal; post bất biến; người tạo/post hóa đơn ghi nhận/allocate thu tiền cùng khoản → cảnh báo + duyệt bù (SOD-02, mức CB); hủy hóa đơn phát hành theo TAX-04 |
| AR-02 | `ar.receipt.view`, `ar.receipt.create`, `ar.receipt.post`, `ar.receipt.allocate`, `ar.receipt.unallocate`, `ar.receipt.reverse` | view, create, post, reverse | TQ/KTCN: create/post; KTCN: allocate; KTT: reverse | C | Allocate không vượt open amount; idempotent; unallocate/reverse có lý do |
| AR-03 | `ar.note.view`, `ar.note.create`, `ar.note.submit`, `ar.note.approve`, `ar.note.post` | view, create, approve, post | KTCN: create/submit; KTT: approve/post; QLB: approve (chiết khấu thương mại) | C | Vượt số được điều chỉnh cần duyệt riêng; tham chiếu hóa đơn gốc bắt buộc |
| AR-04 | `ar.aging.view`, `ar.aging.export`, `ar.statement.view`, `ar.statement.send` | view, export | KTCN, KTT, KTTH; QLB (khách mình); KIT | C/B | Gửi statement ra ngoài cần quyền `send` + log; PII khách trong export |

### 4.11 AP — Phải trả

| Catalog ID | Permission key | Action | Vai trò mặc định | Scope | Điều kiện/ghi chú |
|---|---|---|---|---|---|
| AP-01 | `ap.invoice.view`, `ap.invoice.create`, `ap.invoice.edit`, `ap.invoice.submit`, `ap.invoice.approve`, `ap.invoice.post`, `ap.invoice.cancel` | view, create, edit, approve, post, cancel | KTCN: create/submit/post; QLM: approve (nội dung); KTT: approve > N1 | C | Chủ duy nhất post hóa đơn NCC và mở công nợ 331; post cần match PUR-05 đạt hoặc exception đã duyệt. Chặn trùng NCC/số hóa đơn; người tạo/sửa NCC ≠ người post/thanh toán: CB khuyến nghị (SOD-16); đổi bank NCC + chi tiền: SOD-01 |
| AP-02 | `ap.hold.apply`, `ap.hold.release`, `ap.hold.override_approve` | adjust, approve | KTCN: apply; QLM + KTT: release/override | C | Release cần người ≠ người lập hóa đơn; lý do bắt buộc |
| AP-03 | `ap.prepayment.view`, `ap.prepayment.create`, `ap.prepayment.approve`, `ap.prepayment.post`, `ap.prepayment.apply`, `ap.prepayment.reverse` | view, create, approve, post, adjust | KTCN: create/apply; KTT: approve/post | C | Apply không vượt số ứng/còn nợ; ứng vượt ngưỡng cần GD |
| AP-04 | `ap.note.view`, `ap.note.create`, `ap.note.submit`, `ap.note.approve`, `ap.note.post` | view, create, approve, post | KTCN: create; KTT: approve/post | C | Gắn return/receipt; vượt số được điều chỉnh cần duyệt |
| AP-05 | `ap.aging.view`, `ap.aging.export`, `ap.statement.reconcile` | view, export | KTCN, KTT, KTTH; KIT | C | As-of; xác nhận số dư NCC: KTCN chuẩn bị, KTT ký |
| AP-09 | `ap.advance.view`, `ap.advance.create`, `ap.advance.approve`, `ap.advance.post`, `ap.expense_claim.create`, `ap.expense_claim.submit`, `ap.expense_claim.approve`, `ap.expense_claim.post`, `ap.employee_account.view` | view, create, approve, post | NV: create/submit (O); trưởng bộ phận: approve; KTCN: post; GD: approve > N1 | O/B | Người nhận ứng ≠ người duyệt; chặn ứng mới khi còn ứng quá hạn; tài khoản NV nhạy cảm; chi trả thực qua CAS-02 |
| AP-10 | `ap.inbound_invoice.view`, `ap.inbound_invoice.fetch`, `ap.inbound_invoice.verify`, `ap.inbound_invoice.accept`, `ap.inbound_invoice.configure` | view, import, approve, configure | KTCN: fetch/verify; KTT: review/accept theo rule hợp lệ | C | Credential là secret; review chỉ sửa phân loại khi có bằng chứng đáp ứng luật/rule được duyệt, không override nghĩa vụ pháp lý bằng quyền KTT hoặc lý do tự do |

### 4.12 CAS — Tiền

| Catalog ID | Permission key | Action | Vai trò mặc định | Scope | Điều kiện/ghi chú |
|---|---|---|---|---|---|
| CAS-01 | `cas.account.view`, `cas.account.create`, `cas.account.edit`, `cas.account.close`, `cas.signer.configure`, `cas.account.balance.view` | view, create, edit, configure | KTT: create/edit/configure; GD: approve; TQ: balance.view | C | Dữ liệu ngân hàng nhạy cảm: số tài khoản mask; đổi account/signer maker/checker + step-up; thủ quỹ không đổi account/signer |
| CAS-02 | `cas.payment.view`, `cas.payment.create`, `cas.payment.submit`, `cas.payment.approve`, `cas.payment.release`, `cas.payment.reverse`, `cas.receipt.view`, `cas.receipt.create`, `cas.receipt.post`, `cas.payment.export_bank_file` | view, create, submit, approve, post (release), reverse, export | KTCN/NVM: create đề nghị chi; KTT: approve ≤ N1; GD: > N1; **TQ: release (không duyệt)**; KTT: reverse | C | Tách ba bước tạo → duyệt → thực hiện; không chi vượt policy/kỳ; file ngân hàng chỉ TQ, step-up, ký 2 cấp theo ngưỡng; hóa đơn hold không vào payment run |
| CAS-03 | `cas.transfer.view`, `cas.transfer.create`, `cas.transfer.approve`, `cas.transfer.post` | view, create, approve, post | TQ: create; KTT: approve; TQ/KTTH: post | C | Vượt ngưỡng cần GD; phí/khác currency kiểm lại |
| CAS-04 | `cas.statement.view`, `cas.statement.import`, `cas.statement.delete` | view, import | KTTH: import; TQ: view; KTT: delete (audit) | C | Chống nhập trùng; import qua dry-run; sao kê nhạy cảm |
| CAS-05 | `cas.recon.view`, `cas.recon.match`, `cas.recon.unmatch`, `cas.recon.approve`, `cas.recon.post_adjustment` | view, edit, adjust, approve | KTTH: match/post_adjustment; KTT: approve/unmatch; TQ: chỉ view | C | Thủ quỹ không đối chiếu ngân hàng (SOD-06); unmatch có audit; chênh lệch GL-bank báo KTT |
| CAS-11 | `cas.loan.view`, `cas.loan.create`, `cas.loan.edit`, `cas.loan.approve`, `cas.loan.post`, `cas.loan.schedule.configure` | view, create, approve, post | KTT: create/post lãi; GD: approve giải ngân/hợp đồng; TQ: view lịch | C | Hợp đồng vay nhạy cảm; lịch gốc/lãi theo version hợp đồng |

### 4.13 TAX — Thuế

| Catalog ID | Permission key | Action | Vai trò mặc định | Scope | Điều kiện/ghi chú |
|---|---|---|---|---|---|
| TAX-01 | `tax.code.view`, `tax.code.configure`, `tax.code.approve` | view, configure, approve | KTT: configure; chuyên gia thuế: approve; KIT: view | C | Hiệu lực theo ngày; rule pack country có chuyên gia ký |
| TAX-02 | `tax.register.view`, `tax.register.export`, `tax.register.reconcile` | view, export | KTTH: view/reconcile; KTT: export; KIT | C | Tie-out hóa đơn/GL; export có audit |
| TAX-03 | `tax.einvoice.view`, `tax.einvoice.issue`, `tax.einvoice.retry`, `tax.einvoice.provider.configure`, `tax.einvoice.certificate.manage` | view, post, configure | KTCN: issue (theo SAL-06); KTT: provider/chứng thư; GD/người ký: ký | C | Chứng thư/khóa là secret; retry không phát hành trùng |
| TAX-04 | `tax.einvoice.adjust`, `tax.einvoice.replace`, `tax.einvoice.void`, `tax.einvoice.notify_error` | adjust, cancel, post | KTCN: đề xuất; KTT: duyệt/phát hành | C | Bản gốc bất biến; thông báo CQT theo pack VN; người xử lý ≠ người lập hóa đơn gốc (SOD-11) |
| TAX-05 | `tax.return.view`, `tax.return.prepare`, `tax.return.approve`, `tax.return.export`, `tax.return.mark_filed` | view, create, approve, export | KTTH: prepare; KTT: approve/export; GD: ký; Tax agent ngoài: view theo mời | C | Export không phải đã nộp; `mark_filed` cần số xác nhận; khóa working paper sau nộp |
| TAX-06 | `tax.withholding.view`, `tax.withholding.configure`, `tax.withholding.calculate`, `tax.withholding.post` | view, configure, post | KTTH: calculate; KTT: configure/post | C | Golden cases có chuyên gia ký; override cần lý do |
| TAX-09 | `tax.cit.view`, `tax.cit.prepare`, `tax.cit.adjust_nondeductible`, `tax.cit.approve` | view, create, adjust, approve | KTTH: prepare; KTT: approve | C | Điều chỉnh chi phí không được trừ có evidence; tie-out GL |
| TAX-10 | `tax.contractor.view`, `tax.contractor.calculate`, `tax.contractor.approve`, `tax.contractor.post`, `tax.contractor.export` | view, approve, post | KTTH: calculate; KTT: approve/post | C | Net/gross khớp chứng từ thanh toán; golden cases |
| TAX-11 | `tax.pit_cert.view`, `tax.pit_cert.sensitive.view`, `tax.pit_cert.issue`, `tax.pit_final.prepare`, `tax.pit_final.approve`, `tax.pit_final.export` | view, post, export | HR: prepare/issue; KTT: approve; NV: view chứng từ của mình (O) | C/O | PII + lương nhạy cảm; số chứng từ liên tục; export step-up; MST/CCCD che mặc định |
| TAX-12 | `tax.einvoice_lifecycle.view`, `tax.einvoice_lifecycle.register`, `tax.einvoice_lifecycle.series.configure`, `tax.einvoice_lifecycle.sign`, `tax.einvoice_lifecycle.submit_summary`, `tax.einvoice_lifecycle.notify_error` | view, configure, post, approve | KTT: register/series; GD/người ký: sign; KTCN: submit_summary (chuẩn bị) | C | Ký hiệu/mẫu số maker/checker; ký step-up; reserve số + pending/outbox trong transaction, gọi provider sau commit theo ARCH §4.2 |

### 4.14 AST — Tài sản

| Catalog ID | Permission key | Action | Vai trò mặc định | Scope | Điều kiện/ghi chú |
|---|---|---|---|---|---|
| AST-01 | `ast.asset.view`, `ast.asset.create`, `ast.asset.edit`, `ast.asset.assign_custodian`, `ast.asset.group.configure` | view, create, edit, configure | KTTH: create; KTT: configure; bộ phận quản lý tài sản: assign | C/B | Asset truy được invoice; đổi nguyên giá/nhóm sau post chỉ qua adjust |
| AST-02 | `ast.capitalization.view`, `ast.capitalization.create`, `ast.capitalization.approve`, `ast.capitalization.post`, `ast.capitalization.reverse` | view, create, approve, post, reverse | KTTH: create; KTT: approve/post/reverse | C | Tổng không vượt chi phí hợp lệ; người vốn hóa ≠ người duyệt |
| AST-03 | `ast.depreciation.policy.view`, `ast.depreciation.policy.configure`, `ast.depreciation.policy.approve` | view, configure, approve | KTT: configure/approve; KTTH: view | C | Đổi phương pháp/thời gian hữu dụng hiệu lực kỳ sau + duyệt |
| AST-04 | `ast.depreciation.view`, `ast.depreciation.run`, `ast.depreciation.post`, `ast.depreciation.reverse` | view, post, reverse | KTTH: run (preview); KTT: post/reverse | C | Rerun idempotent; kỳ khóa chặn |
| AST-06 | `ast.disposal.view`, `ast.disposal.create`, `ast.disposal.approve`, `ast.disposal.post`, `ast.disposal.reverse` | view, create, approve, post, reverse | KTTH: create; GD: approve; KTT: post | C | Bán cho bên liên quan cần GD; gain/loss tie-out; người nhận tiền ≠ người duyệt |
| AST-09 | `ast.prepaid.view`, `ast.prepaid.create`, `ast.prepaid.approve`, `ast.prepaid.post`, `ast.ccdc.view`, `ast.ccdc.issue`, `ast.ccdc.return`, `ast.ccdc.write_off` | view, create, approve, post | KTTH: create; KTT: approve/post; TK/bộ phận: issue/return | C/B | Lịch phân bổ khớp tổng; write-off cần KTT/GD duyệt |

### 4.15 PAY / GRC / INT / BIA

| Catalog ID | Permission key | Action | Vai trò mặc định | Scope | Điều kiện/ghi chú |
|---|---|---|---|---|---|
| PAY-09 | `pay.insurance.view`, `pay.insurance.sensitive.view`, `pay.insurance.declare`, `pay.insurance.approve`, `pay.insurance.export`, `pay.insurance.configure` | view, create, approve, export, configure | HR: declare/export; KTT: approve/configure tham số; GD: approve | C | Dữ liệu lương/BHXH/PII che mặc định; export step-up + log; tham số trần/mức theo pack VN có hiệu lực; tạo nhân viên ≠ duyệt lương (SOD-08) |
| GRC-09 | `grc.privacy.consent.view`, `grc.privacy.consent.configure`, `grc.privacy.dsr.view`, `grc.privacy.dsr.create`, `grc.privacy.dsr.process`, `grc.privacy.dsr.approve`, `grc.privacy.breach.record`, `grc.privacy.breach.notify`, `grc.privacy.dpa.view` | view, create, approve, configure | ADM/DPO: process/record; GD: approve thông báo vi phạm; KIT: view | T | DSR xóa/xuất cần xác minh danh tính + duyệt; không xóa bản ghi tài chính phải lưu theo luật; breach có SLA + log |
| INT-01 | `int.import.view`, `int.import.dry_run`, `int.import.commit`, `int.export.run`, `int.template.configure` | import, export, configure | Quyền import = quyền create/edit của thực thể + `int.import.commit`; ADM: template | Theo thực thể | Tương đương UI; dry-run không ghi; export nhạy cảm cần quyền `*.export` của đối tượng; lưu file nguồn có hash |
| INT-11 | `int.cutover.view`, `int.cutover.import_opening`, `int.cutover.reconcile`, `int.cutover.approve`, `int.cutover.lock`, `int.cutover.unlock` | import, approve, close_period, reopen_period | KTT: import_opening/reconcile/lock (chuẩn bị + post số dư); KTTH: import/reconcile; GD: approve/unlock; ADM: không | C | Số dư đầu kỳ nhập một lần trước go-live; người duyệt (GD) ≠ người chuẩn bị/post (KTT); khóa sau duyệt; sửa sau khóa chỉ qua journal điều chỉnh; `unlock` riêng như reopen (SOD-10) |
| BIA-01 | `bia.report.view`, `bia.report.export`, `bia.report.schedule`, `bia.report.configure` | view, export, configure | Theo vai trò/scope được cấp; KTT/GD: export; ADM: configure | Theo scope nguồn | Kế thừa quyền dữ liệu nguồn (company/branch/field mask); lịch gửi không vượt quyền người nhận |
| BIA-02 | `bia.dashboard.view`, `bia.dashboard.configure` | view, configure | Theo role workspace; ADM: configure | Theo scope nguồn | Hiển thị freshness; widget không vượt scope; chia sẻ không bypass quyền |

### 4.16 OPS / CFG

| Catalog ID | Permission key | Action | Vai trò mặc định | Scope | Điều kiện/ghi chú |
|---|---|---|---|---|---|
| OPS-01 | `ops.deploy.view`, `ops.deploy.execute`, `ops.migration.approve` | admin | Platform ops (ngoài role tenant) | Platform | Không deploy/migration production ngoài quy trình AGENTS #9; người chạy ≠ người duyệt |
| OPS-02 | `ops.observability.view`, `ops.alert.configure`, `ops.audit_log.view`, `ops.audit_log.export` | view, configure, export | Platform ops: metrics (không PII); ADM: audit log tenant; KIT: view | Platform/T | Log/trace mask PII/secret; audit log append-only; export audit quyền riêng |
| OPS-03 | `ops.backup.view`, `ops.restore.request`, `ops.restore.approve`, `ops.restore.execute`, `ops.keys.manage` | admin, support | Platform ops; ADM yêu cầu; GD tenant: approve restore | Platform/T | Restore cần hai người (yêu cầu ≠ thực hiện); khóa mã hóa tách khỏi người có dữ liệu; restore thử ở môi trường cô lập |
| OPS-04 | `ops.quota.view`, `ops.quota.configure`, `ops.ratelimit.configure` | view, configure | ADM: view; Platform: configure | Platform/T | Tenant không tự nâng quota; vượt hạn mức trả lỗi chuẩn, không mất transaction đã nhận |
| OPS-08 | `ops.security_scan.view`, `ops.sbom.view`, `ops.security_exception.approve` | view, approve | Security owner; Platform ops: view | Platform | Ngoại lệ blocker có hạn + lý do; ngoài scope dữ liệu tenant |
| CFG-01 | `cfg.registry.view`, `cfg.registry.define`, `cfg.value.view` | view, configure | ADM: view; Platform/Dev: define (qua release) | Platform/T | Key/type/scope guardrail trong code; secret không trả client |
| CFG-02 | `cfg.value.edit`, `cfg.resolved.view` | edit, view | ADM: edit không nhạy cảm; KTT: cấu hình kế toán; KIT: view | T/C/B | Company/branch không nới lỏng control bắt buộc cấp trên; nhạy cảm qua CFG-07 |
| CFG-03 | `cfg.schema.validate`, `cfg.merge_policy.view` | view | ADM, Dev | T | Kiểm tra tự động khi lưu; không phải quyền chỉnh |
| CFG-07 | `cfg.change.submit`, `cfg.change.approve`, `cfg.change.schedule`, `cfg.change.cancel` | submit, approve, post (publish) | ADM/KTT: submit; KTT: approve đề xuất của ADM; GD: approve đề xuất của KTT; ADM: schedule | T/C | Người duyệt ≠ người đề xuất (SOD-12); effective date không hồi tố posted |
| CFG-08 | `cfg.revision.view`, `cfg.revision.rollback` | view, reverse | ADM + KTT: rollback; KIT: view | T/C | Rollback tạo revision mới; config nhạy cảm cần duyệt như CFG-07 |
| CFG-11 | `cfg.snapshot.view`, `cfg.snapshot.migrate_inflight` | view, adjust | ADM + KTT: migrate in-flight (có duyệt); KIT: view | T/C | Quyền hiện tại luôn áp dụng; migrate không đổi số liệu đã post |
| CFG-13 | `cfg.secret.view_metadata`, `cfg.secret.create`, `cfg.secret.rotate`, `cfg.secret.revoke`, `cfg.secret.reveal` | configure, admin | ADM: create/rotate/revoke; `reveal` mặc định không cấp, chỉ break-glass | T | Secret ở vault, UI chỉ metadata; rotation có version + owner; không ra log/export (SOD-13) |

### 4.17 UXD — Trải nghiệm (hầu hết không có permission key riêng)

| Catalog ID | Permission key | Action | Vai trò mặc định | Scope | Điều kiện/ghi chú |
|---|---|---|---|---|---|
| UXD-01 | — | — | — | — | Design system, không dữ liệu/permission |
| UXD-02 | `fnd.context.switch` (FND-05) | switch | Mọi user nhiều company | C | Đổi company xóa cache/draft/selection |
| UXD-03 | `uxd.workspace.view`, `uxd.workspace.configure` | view, configure | Mọi role: view; ADM: configure layout mặc định | O | Menu/task/KPI chỉ hiện dữ liệu và action có quyền; không lộ qua số đếm |
| UXD-04 | — (dùng `view`/`export` của từng grid) | — | — | — | Grid kế thừa quyền nguồn; export cột nhạy cảm cần quyền riêng |
| UXD-05 | — (dùng action của chứng từ) | — | — | — | Nút chỉ hiện khi có quyền + state hợp lệ; server vẫn kiểm |
| UXD-08 | — (dùng action của task) | — | — | — | Approval trên mobile cùng permission, step-up nếu policy |
| UXD-09 | — | — | — | — | Yêu cầu phi chức năng |
| UXD-10 | — | — | — | — | Trạng thái pending/conflict; không bypass quyền |
| UXD-11 | — | — | — | — | Yêu cầu hiệu năng; cache không chứa dữ liệu ngoài quyền |
| UXD-12 | `uxd.onboarding.view`, `uxd.onboarding.configure` | view, configure | ADM: configure; mọi role: view | T | Hướng dẫn theo role; không hiện tính năng không có quyền |

### 4.18 WEB — Website công khai/CMS (nằm ngoài dữ liệu tenant ERP)

| Catalog ID | Permission key | Action | Vai trò mặc định | Scope | Điều kiện/ghi chú |
|---|---|---|---|---|---|
| WEB-01 | `web.page.view_draft`, `web.page.edit`, `web.page.publish` | view, edit, post | Content editor: edit; Content approver: publish | Site | Nội dung public không chứa dữ liệu khách; claim khớp catalog thật |
| WEB-02 | `web.cms.revision.view`, `web.cms.submit`, `web.cms.approve`, `web.cms.publish`, `web.cms.archive`, `web.cms.rollback`, `web.preview.view` | view, submit, approve, post, cancel | Editor: submit; Approver: approve/publish; Admin site: rollback/archive | Site | Người duyệt ≠ người sửa; preview token hết hạn, noindex |
| WEB-03 | `web.cache.purge`, `web.render.view` | admin | Platform ops / Admin site | Site | Không cache nội dung private |
| WEB-04 | `web.seo.metadata.view`, `web.seo.metadata.edit` | view, edit | Editor: edit; Approver: duyệt cùng nội dung | Site | Metadata không chứa dữ liệu chứng từ private |
| WEB-05 | `web.redirect.view`, `web.redirect.configure`, `web.url_policy.configure` | view, configure | Admin site | Site | Redirect/410 có audit; chặn open-redirect |
| WEB-06 | `web.sitemap.view`, `web.robots.configure`, `web.route_matrix.configure` | view, configure | Admin site; security owner duyệt route private | Site | robots không thay auth |
| WEB-08 | `web.structured_data.view`, `web.structured_data.edit` | view, edit | Editor; Approver | Site | Không đánh dấu nội dung không có thật |
| WEB-09 | `web.perf.view` | view | Platform ops, Admin site | Site | Chỉ đọc số đo RUM |
| WEB-10 | `web.docs.view`, `web.docs.edit`, `web.docs.publish` | view, edit, post | Docs editor/approver | Site | Không chứa secret/dữ liệu riêng; deprecation có policy |
| WEB-12 | `web.analytics.view`, `web.analytics.configure`, `web.consent.configure` | view, configure | Marketing: view; Admin site + DPO: configure | Site | Cần consent; không PII/token trong sự kiện (GRC-09) |

### 4.19 Permission cho các lát S1

Các key lặp dưới đây **dùng lại** key ở §4, không tạo engine hoặc grant ngầm mới. Mọi lát S1 cần allow/deny/field/export/job cases như ID tier S; phần ngoài lát giữ tier gốc. Khả năng nội bộ không có UI vẫn cần service identity, least privilege và audit.

| Catalog ID | Key/contract của lát S1 | Vai trò/scope và giới hạn |
|---|---|---|
| IAM-04 | `iam.scope.view`, `iam.scope.configure`; dùng `iam.grant.assign` khi gán scope | ADM đề xuất, người thứ hai duyệt mở rộng nhạy cảm; T/C/B/O theo nguồn, không tự mở rộng company |
| IAM-05 | `iam.field_policy.view`, `iam.field_policy.configure`; quyền sensitive/export của thực thể nguồn | Security owner định nghĩa masking; không một key chung mở mọi PII; giảm masking là thay đổi nhạy cảm |
| IAM-06 | `iam.sod_rule.view`, `iam.sod_rule.configure` | Security/KTT đề xuất, GD/người độc lập duyệt; tenant chỉ cấu hình trong guardrail, không tắt CC |
| MDM-08 | `mdm.party.merge` | KTT/ADM theo scope party; audit mapping ID, không sửa snapshot/chứng từ posted; không merge vượt tenant |
| WFL-02 | `wfl.policy.configure` + CFG-07 | ADM/KTT đề xuất, người độc lập duyệt ngưỡng/cấp; không sửa approval đã gắn version |
| WFL-04 | `wfl.delegation.view`, `wfl.delegation.create`, `wfl.delegation.revoke` | Người ủy quyền trong quyền hiện có hoặc quản trị có duyệt; scope/hạn/ngưỡng không vượt grant gốc, không né maker/checker |
| CAS-06 | `cas.payment.export_bank_file` (dùng lại CAS-02) | TQ sau duyệt batch/file manifest bất biến + step-up; export/re-export không đánh dấu đã thanh toán; thay beneficiary/amount phải duyệt lại |
| GRC-02 | `grc.sod_exception.view`, `grc.sod_exception.create`, `grc.sod_exception.approve` | Chủ rủi ro độc lập duyệt **CB** với scope/hạn/lý do; không duyệt ngoại lệ CC, không tự duyệt đề xuất |
| INT-04 | `int.outbox.view`, `int.outbox.retry` | Operator/service được cấp theo T/C; retry giữ event ID/business dedup, kiểm quyền side effect; payload restricted không hiện trong log |
| OPS-05 | `ops.job.view`, `ops.job.retry`, `ops.job.cancel` | Operator hoặc actor nguồn được cấp; chạy lại kiểm quyền nguồn hiện tại, không sửa SQL tay hoặc nâng quyền job |
| OPS-06 | `ops.failover.request`, `ops.failover.approve`, `ops.failover.execute` | Platform/SRE theo cell/runbook, người đề xuất ≠ người duyệt; failover tự động theo policy đã duyệt có fencing/audit; không cấp quyền đọc nghiệp vụ |

Bootstrap tenant MUST có danh tính owner/approver được xác minh, quy trình cấp quyền đầu tiên có audit và người chịu trách nhiệm độc lập; không tạo wildcard ADM hay đường tự duyệt để giải quyết thiếu người. Review policy/version bao gồm thay đổi role, delegation, scope và cache invalidation.

## 5. SoD conflict tối thiểu

**CC** = chặn cứng trong phạm vi áp dụng (không cấp cùng user / không cùng actor trên cùng chứng từ), không user/role nào override. Phạm vi áp dụng có thể theo ngưỡng (vd N0) do tenant cấu hình; đổi ngưỡng là thay đổi cấu hình nhạy cảm, cần người thứ hai duyệt + audit (config promotion, CFG-07/SOD-12). Giao dịch ngoài phạm vi ngưỡng không phải xung đột, không phải override. **CB** = cảnh báo + duyệt bù (ngoại lệ do chủ rủi ro ký, có hạn, log, review định kỳ).

| # | Xung đột (quyền A + quyền B) | Rủi ro | Mức | Compensating control cho SME ít người |
|---|---|---|---|---|
| SOD-01 | `mdm.party.create`/`mdm.party.bank.edit` (NCC) + `cas.payment.approve`/`release` | NCC giả/đổi tài khoản rồi tự chi | CC (bank.edit + release); CB (create + approve) | GD/chủ duyệt mọi thay đổi tài khoản NCC + xác minh lại bằng kênh khác; báo cáo thay đổi bank NCC hằng tháng gửi chủ |
| SOD-02 | `ar.invoice.create`/`post` + `ar.receipt.post`/`allocate` (cùng khoản) | Che giấu thu tiền, lapping | CB | Người khác hoặc chủ đối chiếu sao kê hằng tuần; báo cáo unapplied/allocate bất thường |
| SOD-03 | Tạo/submit + `approve` cùng chứng từ | Tự duyệt | CC ở mức giao dịch (kể cả delegate), phạm vi áp dụng: từ N0 trở lên | Dùng GD/chủ làm approver ngoài; tenant bật D1: chứng từ dưới N0 nằm ngoài phạm vi SOD-03 (không phải xung đột, không phải override), gắn cờ `self_approved` + chủ review hằng tuần |
| SOD-04 | `approve` + `post` cùng chứng từ tài chính (journal tay, payment, adjustment, disposal) | Tự duyệt và ghi sổ | CC với journal tay, payment, adjustment tồn (phạm vi áp dụng: từ ngưỡng N0 do tenant cấu hình); CB với chứng từ khác | Người duyệt (KTT/GD theo ngưỡng) ≠ người post; dưới N0 nằm ngoài phạm vi SOD-04: approve = post được, không phải xung đột/override, có log và review hằng tuần |
| SOD-05 | `iam.grant.assign` + dùng quyền vừa cấp (post/approve/pay/reveal) | Tự cấp quyền và dùng | CC (tự cấp cho chính mình); CB (ADM có nghiệp vụ) | ADM không phân công nghiệp vụ tài chính; gán role nhạy cảm cần người thứ hai duyệt (SOD-15); nếu trùng: mọi thay đổi quyền cảnh báo chủ + review quyền hằng quý |
| SOD-06 | `cas.payment.release` (thủ quỹ) + `cas.recon.match`/`post_adjustment`/`fin.journal.post` tiền | Chi tiền rồi che bằng đối chiếu/bút toán | CC | Kế toán tiền ≠ thủ quỹ; nếu chỉ 1 người: chủ tự đối chiếu sao kê trực tiếp từ ngân hàng hằng tuần |
| SOD-07 | `inv.movement.post`/`inv.adjustment.create` (thủ kho) + `inv.adjustment.approve`/`post`, `inv.costing.adjust` (kế toán kho) | Điều chỉnh tồn giấu thất thoát | CC (create + approve cùng chứng từ); CB (cùng người giữ kho và ghi sổ kho) | Kiểm kê chéo định kỳ do người ngoài kho; báo cáo điều chỉnh tồn gửi chủ hằng tháng |
| SOD-08 | `hr` tạo/sửa nhân viên (kể cả bank) + `pay.insurance.approve`/duyệt lương | Nhân viên ma | CC (tạo nhân viên + duyệt lương); CB (sửa nhân viên + chuẩn bị lương) | Chủ duyệt bảng lương tổng; đối chiếu số nhân viên với bảo hiểm/chấm công; so khớp tài khoản nhận lương hằng tháng |
| SOD-09 | `pur.order.approve` + `pur.receipt.post` + `ap.invoice.post` (cùng giao dịch mua) | Thông đồng mua – nhận – thanh toán | CC (tạo + duyệt PO; receipt ≠ người tạo PO); CB (nhận + hóa đơn) | Thủ kho độc lập với mua hàng; tenant nhỏ: 3-way match + báo cáo ngoại lệ gửi chủ |
| SOD-10 | `fin.period.reopen`/`int.cutover.unlock` + `fin.journal.post` | Mở kỳ rồi sửa số liệu | CC (reopen cần người thứ hai duyệt; không tự duyệt reopen của mình) | GD/chủ duyệt reopen; bút toán trong kỳ mở lại gắn nhãn và báo cáo cho chủ |
| SOD-11 | `tax.einvoice.issue`/`sign`/`void` + tạo hóa đơn gốc (`ar.invoice.create`, `sal.invoice_request.create`) | Phát hành/hủy hóa đơn khống | CB | Danh sách hóa đơn hủy/điều chỉnh gửi KTT hằng tuần; hủy chỉ theo TAX-04 |
| SOD-12 | `cfg.change.submit` + `cfg.change.approve` (config nhạy cảm: ngưỡng duyệt, tài khoản mặc định, SoD) | Tự đổi kiểm soát | CC | Người duyệt là chủ/GD độc lập; thiếu người duyệt thì giữ pending, không publish. Delay/thông báo không thay chữ ký người thứ hai |
| SOD-13 | `cfg.secret.reveal`/`ops.keys.manage` + quyền đọc dữ liệu tenant | Lấy khóa rồi đọc dữ liệu | CC | Chỉ break-glass có đồng ý tenant; không gán thường xuyên |
| SOD-14 | `iam.grant.assign` + `fin.*.post`/`cas.payment.release` trong cùng role | Admin kỹ thuật thao tác tài chính | CB | Tách tài khoản admin kỹ thuật khỏi tài khoản nghiệp vụ |
| SOD-15 | Cấp/mở rộng `iam.grant.assign` role nhạy cảm (có post/approve/pay/period/unlock/security) + `iam.grant.approve_sensitive` cùng yêu cầu gán | ADM leo thang: tự gán hoặc gán cho tài khoản mình tạo rồi dùng | CC | Gán chỉ hiệu lực sau người thứ hai (GD hoặc KTT theo cấu hình, ≠ người gán) duyệt; ADM không tự gán, không gán cho tài khoản do chính mình tạo khi chưa có duyệt; thông báo chủ |
| SOD-16 | `mdm.party.create`/`edit` (NCC) + `ap.invoice.post`/`cas.payment.create` | NCC giả rồi ghi nợ/đề nghị chi | CB (khuyến nghị) | Báo cáo NCC mới/sửa có hóa đơn trong 30 ngày gửi KTT; đổi bank NCC vẫn theo SOD-01 |

Quy tắc chung: (1) ngoại lệ CB cần chủ rủi ro, hạn dùng, lý do, ghi audit/GRC-02; (2) SoD chạy grant-time (chặn/cảnh báo khi gán, kể cả kế thừa/delegation) và transaction-time (so sánh actor các bước trên cùng chứng từ); (3) tier S tối thiểu bắt buộc kiểm transaction-time cứng cho SOD-03, SOD-04, SOD-09, SOD-10, SOD-12, SOD-15 và có log để review; (4) role template §3/§4 không được vi phạm SOD mức CC (với SOD mức giao dịch: template không buộc cùng actor làm hai bước trên cùng chứng từ) — role tùy biến của tenant kiểm lúc cấp; báo cáo SoD đầy đủ (IAM-06/GRC-02) ở tier E.

## 6. Quyết định thiết kế đã chọn — D1..D13

Không còn yêu cầu người dùng chọn lại các mặc định dưới đây. Vai trò owner là trách nhiệm vận hành/kiểm chứng, không phải người thật đã ký; quyền production và mọi legal identity vẫn cần xác minh đúng quy trình.

| # | Quyết định | Đề xuất mặc định | Chủ quyết định |
|---|---|---|---|
| D1 | Phạm vi áp dụng SOD-03/SOD-04 bắt đầu từ ngưỡng N0 ở tenant 1–2 người (dưới N0 tự duyệt/approve = post không phải xung đột)? | N0 = 0: tự duyệt mặc định tắt cho mọi chứng từ tài chính; không dùng SME ít người để nới CC. Có thể đổi ngưỡng qua CFG-07 theo guardrail, hai người duyệt | Chủ dự án + KTT |
| D2 | Giá trị và cấp config của ngưỡng N0/N1/N2 (đơn bán, PO, chi tiền, điều chỉnh tồn, ứng) | Approval xét trị tuyệt đối gross gồm thuế/phí, chuẩn hóa về VND theo approval-rate snapshot: N1 = 50 triệu, N2 = 500 triệu. ≤N1: KTT; >N1 và ≤N2: KTT → GD; >N2: KTT → GD → approver cấp 3 độc lập được chỉ định. Không có người đủ quyền thì pending; maker/poster không tự trở thành approver. Tái duyệt nếu amount/beneficiary/scope/version đổi | Chủ dự án + KTT |
| D3 | `fin.period.reopen`: bắt buộc GD duyệt hay chỉ KTT + step-up? | Reopen cần GD/chủ được ủy quyền độc lập duyệt + step-up + reason; KTT đề nghị, không tự duyệt đề nghị của mình | KTT + security owner |
| D4 | ADM tenant mặc định có `view` dữ liệu tài chính/lương không? | ADM không mặc định xem finance/payroll/bank sensitive, không post/pay; grant tường minh theo permission matrix | Security owner |
| D5 | Thủ quỹ và kế toán tiền tách bắt buộc hay cảnh báo? | Tách payment release và bank reconcile/adjustment; chủ doanh nghiệp chỉ đối soát nếu là actor độc lập thực sự, không override CC bằng checkbox | KTT |
| D6 | Engine phân quyền (ADR-015) và cách kiểm SoD transaction-time | Policy service .NET nội bộ theo ADR-015; cùng policy ở query/command/job/export, kiểm SoD lúc grant và transaction | Architect + security owner |
| D7 | Mức mask mặc định lương, ngân hàng, CCCD/MST cá nhân cho role đọc báo cáo/export | PII/bank/payroll masked mặc định; view/export sensitive là grant riêng + step-up/audit. Không dùng general report/export để unmask | Security owner + DPO |
| D8 | Break-glass/support: thời hạn tối đa, ai đồng ý, có đọc dữ liệu nhạy cảm không | Support access mặc định ≤1 giờ, ticket/reason, tenant consent theo policy, dual approval cho dữ liệu nhạy cảm; không full PII/secret mặc định. Secret reveal đặc biệt ≤15 phút, audit và least privilege | Chủ dự án + security owner |
| D9 | Role platform (provisioning, ops, content) ngoài matrix tenant: quản lý ở tài liệu nào? | Role platform tách: PlatformOperator (infra), PlatformApprover (duyệt thay đổi/restore), SecurityReviewer (policy/evidence), ContentEditor và ContentPublisher độc lập; WorkerIdentity scoped theo job. Không role nào tự đọc ledger tenant; data access qua time-bound support contract | Chủ dự án |
| D10 | Delegation/ủy quyền duyệt tạm: thời hạn, ngưỡng, có áp SoD không | Delegation mặc định 7 ngày, tối đa 30; scope/amount không vượt grant gốc, revoke có hiệu lực hiện hành; lưu actor + delegator, vẫn kiểm SoD | KTT + security owner |
| D11 | UXD tier S không có permission key riêng (dùng quyền nguồn): chấp nhận? | UXD không tạo key riêng cho quyền dữ liệu; dùng action/field/scope nguồn, personalization chỉ own UX | Chủ dự án |
| D12 | Người ký/nộp/ủy quyền cho TAX/PAY/FIN-17/INV-13 theo pháp lý VN | Statutory signer là identity có affiliation/ủy quyền/chứng thư được xác minh của company; không cấp quyền ký thật cho agent hoặc seed GD giả. Fixture dùng signer synthetic; production binding kiểm trước phát hành | Chuyên gia thuế/kế toán |
| D13 | Input PAY-09 ở S2 và SOD-08 khi HRM/PAY engine chưa có | S2 import BH/lương: company, EmployeeExternalRef, kỳ, dates, salary basis/contribution components, amounts/currency, policy revision, source batch/hash/approvals. Payroll engine không là dependency S2; nguồn employee/claim duyệt độc lập, không dùng UserId làm người nhận lương | Chủ dự án + HR/KTT + security owner |
