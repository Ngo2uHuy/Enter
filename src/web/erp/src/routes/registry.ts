// Route registry S1: nguồn duy nhất cho router, nav, breadcrumb và traceability capability (H1-08).
// Convention:
//  - path tương đối dưới /t/:tenantId/c/:companyId/ (khớp API /api/v1/tenants/{tenantId}/companies/{companyId}).
//  - capability = ID catalog (type-check bắt đầu bằng mã module); permission = key trong ERP-PERMISSION-MATRIX.
//  - blockedBy: 'G0-ux' = route chỉ đăng ký, KHÔNG có màn hình (DECISIONS §9.3) tới khi có formative người thật.
export const moduleCodes = [
  'FND', 'IAM', 'MDM', 'WFL', 'DOC', 'SAL', 'PUR', 'INV', 'FIN', 'AR', 'AP',
  'CAS', 'TAX', 'AST', 'GRC', 'INT', 'OPS', 'UXD', 'CFG',
] as const;
export type ModuleCode = (typeof moduleCodes)[number];
export type Capability = `${ModuleCode}-${number}`;

export interface RouteDef {
  capability: Capability;
  module: ModuleCode;
  path: string;
  permission: string;
  title: { vi: string; en: string };
  /** API base mà màn hình dùng: company (mặc định) hoặc tenant-shared. */
  apiScope: 'company' | 'tenant';
  /** Hiện trong menu (route :param, route blocked thì không). */
  nav: boolean;
  blockedBy?: 'G0-ux';
}

type Opts = { tenant?: boolean; blockedBy?: 'G0-ux' };
const r = (capability: Capability, path: string, permission: string, vi: string, en: string, o: Opts = {}): RouteDef => ({
  capability,
  module: capability.split('-')[0] as ModuleCode,
  path,
  permission,
  title: { vi, en },
  apiScope: o.tenant ? 'tenant' : 'company',
  nav: !o.blockedBy && !path.includes(':'),
  blockedBy: o.blockedBy,
});

export const routeRegistry: readonly RouteDef[] = [
  r('UXD-03', 'workspace', 'uxd.workspace.view', 'Việc cần làm', 'My work'),
  r('UXD-12', 'workspace/onboarding', 'uxd.onboarding.view', 'Thiết lập ban đầu', 'Onboarding'),

  r('FND-01', 'foundation/tenants', 'fnd.tenant.view', 'Tenant', 'Tenant', { tenant: true }),
  r('FND-02', 'foundation/legal-entities', 'fnd.legal_entity.view', 'Pháp nhân', 'Legal entities'),
  r('FND-03', 'foundation/org-units', 'fnd.org_unit.view', 'Đơn vị tổ chức', 'Organization units'),
  r('FND-04', 'foundation/warehouses', 'fnd.warehouse.view', 'Kho', 'Warehouses'),
  r('FND-05', 'foundation/memberships', 'fnd.membership.view', 'Thành viên công ty', 'Memberships'),
  r('FND-06', 'foundation/entitlements', 'fnd.entitlement.view', 'Hạn mức gói dịch vụ', 'Entitlements', { tenant: true }),

  r('IAM-01', 'iam/sessions', 'iam.session.view', 'Phiên đăng nhập', 'Sessions', { tenant: true }),
  r('IAM-02', 'iam/users', 'iam.user.view', 'Người dùng', 'Users', { tenant: true }),
  r('IAM-03', 'iam/roles', 'iam.role.view', 'Vai trò và quyền', 'Roles and permissions', { tenant: true }),
  r('IAM-03', 'iam/grants', 'iam.grant.view', 'Cấp quyền', 'Grants', { tenant: true }),
  r('IAM-04', 'iam/scopes', 'iam.scope.view', 'Phạm vi theo chi nhánh/kho', 'Data scopes'),
  r('IAM-05', 'iam/field-policies', 'iam.field_policy.view', 'Che trường nhạy cảm', 'Field masking'),
  r('IAM-06', 'iam/sod-rules', 'iam.sod_rule.view', 'Quy tắc tách nhiệm', 'Segregation of duties'),

  r('MDM-01', 'master-data/parties', 'mdm.party.view', 'Đối tác', 'Parties', { tenant: true }),
  r('MDM-02', 'master-data/items', 'mdm.item.view', 'Hàng hóa, dịch vụ', 'Items', { tenant: true }),
  r('MDM-03', 'master-data/uoms', 'mdm.uom.view', 'Đơn vị tính', 'Units of measure', { tenant: true }),
  r('MDM-04', 'master-data/fx-rates', 'mdm.fx_rate.view', 'Tỷ giá', 'Exchange rates', { tenant: true }),
  r('MDM-05', 'master-data/terms', 'mdm.terms.view', 'Điều khoản thanh toán', 'Payment terms', { tenant: true }),
  r('MDM-06', 'master-data/chart-of-accounts', 'mdm.coa.view', 'Hệ thống tài khoản', 'Chart of accounts'),
  r('MDM-08', 'master-data/party-merge', 'mdm.party.merge', 'Gộp đối tác trùng', 'Merge duplicate parties', { tenant: true }),

  r('WFL-01', 'approvals/inbox', 'wfl.request.view', 'Hộp duyệt', 'Approval inbox'),
  r('WFL-02', 'approvals/policies', 'wfl.policy.configure', 'Chính sách duyệt theo ngưỡng', 'Approval policies'),
  r('WFL-04', 'approvals/delegations', 'wfl.delegation.view', 'Ủy quyền duyệt', 'Delegations'),

  r('DOC-01', 'documents/files', 'doc.file.view', 'Tệp đính kèm', 'Attachments'),
  r('DOC-02', 'documents/templates', 'doc.template.view', 'Mẫu chứng từ', 'Document templates'),
  r('DOC-03', 'documents/discussions', 'doc.comment.view', 'Trao đổi', 'Discussions'),
  r('DOC-04', 'documents/search', 'doc.search.query', 'Tìm kiếm tài liệu', 'Document search'),
  r('DOC-06', 'documents/signatures', 'doc.sign.request', 'Chữ ký số', 'Digital signatures'),

  r('SAL-01', 'sales/quotes', 'sal.quote.view', 'Báo giá', 'Quotes'),
  r('SAL-02', 'sales/orders', 'sal.order.view', 'Đơn bán hàng', 'Sales orders'),
  r('SAL-02', 'sales/orders/new', 'sal.order.create', 'Tạo đơn bán hàng', 'New sales order'),
  r('SAL-03', 'sales/price-lists', 'sal.price_list.view', 'Bảng giá', 'Price lists'),
  r('SAL-04', 'sales/credit-checks', 'sal.credit_check.view', 'Kiểm tra hạn mức', 'Credit checks'),
  r('SAL-05', 'sales/reservations', 'sal.reservation.view', 'Giữ hàng', 'Reservations'),
  r('SAL-06', 'sales/invoice-requests', 'sal.invoice_request.view', 'Yêu cầu xuất hóa đơn', 'Invoice requests'),
  r('SAL-07', 'sales/returns', 'sal.return.view', 'Hàng bán trả lại', 'Sales returns'),

  r('PUR-01', 'purchasing/requisitions', 'pur.requisition.view', 'Đề nghị mua hàng', 'Requisitions'),
  r('PUR-03', 'purchasing/orders', 'pur.order.view', 'Đơn mua hàng', 'Purchase orders'),
  r('PUR-03', 'purchasing/orders/new', 'pur.order.create', 'Tạo đơn mua hàng', 'New purchase order'),
  r('PUR-03', 'purchasing/orders/:orderId/edit', 'pur.order.amend', 'Thay đổi đơn mua hàng', 'Amend purchase order'),
  r('PUR-04', 'purchasing/receipts', 'pur.receipt.view', 'Nhận hàng', 'Goods receipts'),
  r('PUR-04', 'purchasing/receipts/new', 'pur.receipt.create', 'Tạo phiếu nhận hàng', 'New goods receipt'),
  r('PUR-05', 'purchasing/invoices', 'pur.invoice.view', 'Đối chiếu hóa đơn mua', 'Invoice matching'),
  r('PUR-05', 'payables/invoices/:invoiceId/matching', 'pur.invoice.view', 'Đối chiếu 3 bên', 'Three-way matching'),
  r('PUR-06', 'purchasing/returns', 'pur.return.view', 'Hàng mua trả lại', 'Purchase returns'),

  r('INV-01', 'inventory/stock', 'inv.stock.view', 'Tồn kho', 'Stock on hand'),
  r('INV-02', 'inventory/movements', 'inv.movement.view', 'Biến động kho', 'Stock movements'),
  r('INV-03', 'inventory/transfers', 'inv.transfer.view', 'Chuyển kho', 'Transfers'),
  r('INV-04', 'inventory/adjustments', 'inv.adjustment.view', 'Điều chỉnh tồn', 'Adjustments'),
  r('INV-05', 'inventory/counts', 'inv.count.view', 'Kiểm kê', 'Physical counts'),
  r('INV-06', 'inventory/costing', 'inv.costing.view', 'Giá vốn', 'Costing'),
  r('INV-13', 'inventory/transfer-docs', 'inv.transfer_doc.view', 'Phiếu xuất kho kiêm vận chuyển', 'Transfer documents'),

  r('FIN-01', 'finance/ledgers', 'fin.ledger.view', 'Sổ cái', 'Ledgers'),
  r('FIN-02', 'finance/periods', 'fin.period.view', 'Kỳ kế toán', 'Fiscal periods'),
  r('FIN-03', 'finance/journals', 'fin.journal.view', 'Bút toán', 'Journals'),
  r('FIN-04', 'finance/postings', 'fin.posting.view', 'Ghi sổ tự động', 'Automatic postings'),
  r('FIN-05', 'finance/recurring', 'fin.recurring.view', 'Bút toán định kỳ', 'Recurring journals'),
  r('FIN-06', 'finance/reversals', 'fin.journal.reverse', 'Đảo và điều chỉnh bút toán', 'Reversals and corrections'),
  r('FIN-07', 'finance/reports', 'fin.report.view', 'Báo cáo tài chính', 'Financial reports'),
  r('FIN-07', 'finance/trial-balance', 'fin.report.view', 'Bảng cân đối số phát sinh', 'Trial balance'),
  r('FIN-08', 'finance/cash-flow', 'fin.cashflow.view', 'Lưu chuyển tiền tệ', 'Cash flow'),
  r('FIN-09', 'finance/fx-revaluation', 'fin.fx_reval.view', 'Đánh giá lại tỷ giá', 'FX revaluation'),
  r('FIN-17', 'finance/statutory-reports', 'fin.statutory.view', 'Báo cáo tài chính theo mẫu VN', 'Statutory reports'),
  r('FIN-18', 'finance/closing-entries', 'fin.closing_entry.preview', 'Kết chuyển cuối kỳ', 'Closing entries'),
  r('FIN-19', 'finance/branch-ledgers', 'fin.branch_ledger.view', 'Sổ chi nhánh', 'Branch ledgers'),
  r('FIN-20', 'finance/translation', 'fin.translation.view', 'Quy đổi báo cáo sang VND', 'Translation to VND'),
  r('FIN-21', 'finance/provisions', 'fin.provision.view', 'Dự phòng', 'Provisions'),

  r('AR-01', 'receivables/invoices', 'ar.invoice.view', 'Hóa đơn bán', 'Customer invoices'),
  r('AR-02', 'receivables/receipts', 'ar.receipt.view', 'Thu tiền', 'Receipts'),
  r('AR-03', 'receivables/notes', 'ar.note.view', 'Giấy báo điều chỉnh phải thu', 'AR notes'),
  r('AR-04', 'receivables/aging', 'ar.aging.view', 'Tuổi nợ phải thu', 'AR aging'),

  r('AP-01', 'payables/invoices', 'ap.invoice.view', 'Hóa đơn mua', 'Supplier invoices'),
  r('AP-02', 'payables/holds', 'ap.hold.apply', 'Tạm giữ thanh toán', 'Payment holds'),
  r('AP-03', 'payables/prepayments', 'ap.prepayment.view', 'Trả trước nhà cung cấp', 'Prepayments'),
  r('AP-04', 'payables/notes', 'ap.note.view', 'Giấy báo điều chỉnh phải trả', 'AP notes'),
  r('AP-05', 'payables/aging', 'ap.aging.view', 'Tuổi nợ phải trả', 'AP aging'),
  r('AP-09', 'payables/advances', 'ap.advance.view', 'Tạm ứng và hoàn ứng', 'Employee advances'),
  r('AP-10', 'payables/inbound-invoices', 'ap.inbound_invoice.view', 'Hóa đơn đầu vào', 'Inbound invoices'),

  r('CAS-01', 'cash/accounts', 'cas.account.view', 'Tài khoản tiền', 'Cash and bank accounts'),
  r('CAS-02', 'cash/payments', 'cas.payment.view', 'Thu chi tiền', 'Cash receipts and payments'),
  r('CAS-03', 'cash/transfers', 'cas.transfer.view', 'Chuyển tiền nội bộ', 'Transfers'),
  r('CAS-04', 'cash/statements', 'cas.statement.view', 'Sao kê ngân hàng', 'Bank statements'),
  r('CAS-05', 'cash/reconciliation', 'cas.recon.view', 'Đối chiếu ngân hàng', 'Bank reconciliation'),
  r('CAS-06', 'cash/payment-batches', 'cas.payment.export_bank_file', 'Xuất file thanh toán', 'Payment files'),
  r('CAS-11', 'cash/loans', 'cas.loan.view', 'Vay ngân hàng', 'Bank loans'),

  r('TAX-01', 'tax/codes', 'tax.code.view', 'Mã thuế', 'Tax codes'),
  r('TAX-02', 'tax/registers', 'tax.register.view', 'Bảng kê thuế GTGT', 'VAT registers'),
  r('TAX-03', 'tax/e-invoices', 'tax.einvoice.view', 'Hóa đơn điện tử', 'E-invoices'),
  r('TAX-04', 'tax/e-invoice-adjustments', 'tax.einvoice.adjust', 'Điều chỉnh hóa đơn', 'Invoice adjustments'),
  r('TAX-05', 'tax/returns', 'tax.return.view', 'Tờ khai thuế', 'Tax returns'),
  r('TAX-06', 'tax/withholding', 'tax.withholding.view', 'Khấu trừ thuế', 'Withholding'),
  r('TAX-09', 'tax/cit', 'tax.cit.view', 'Thuế TNDN', 'Corporate income tax'),
  r('TAX-10', 'tax/contractor', 'tax.contractor.view', 'Thuế nhà thầu', 'Contractor tax'),
  r('TAX-11', 'tax/pit-certificates', 'tax.pit_cert.view', 'Chứng từ khấu trừ TNCN', 'PIT certificates'),
  r('TAX-12', 'tax/e-invoice-lifecycle', 'tax.einvoice_lifecycle.view', 'Vòng đời hóa đơn điện tử', 'E-invoice lifecycle'),

  r('AST-01', 'assets/register', 'ast.asset.view', 'Sổ tài sản', 'Asset register'),
  r('AST-02', 'assets/capitalization', 'ast.capitalization.view', 'Ghi tăng tài sản', 'Capitalization'),
  r('AST-03', 'assets/depreciation-policies', 'ast.depreciation.policy.view', 'Chính sách khấu hao', 'Depreciation policies'),
  r('AST-04', 'assets/depreciation', 'ast.depreciation.view', 'Khấu hao', 'Depreciation'),
  r('AST-06', 'assets/disposals', 'ast.disposal.view', 'Thanh lý tài sản', 'Disposals'),
  r('AST-09', 'assets/prepaid', 'ast.prepaid.view', 'Công cụ dụng cụ, chi phí chờ phân bổ', 'Prepaid expenses'),

  r('GRC-02', 'governance/sod-exceptions', 'grc.sod_exception.view', 'Ngoại lệ tách nhiệm', 'SoD exceptions'),
  r('GRC-09', 'governance/privacy', 'grc.privacy.consent.view', 'Bảo vệ dữ liệu cá nhân', 'Personal data protection'),

  r('INT-01', 'integration/imports', 'int.import.view', 'Nhập dữ liệu', 'Data import', { tenant: true }),
  r('INT-04', 'integration/outbox', 'int.outbox.view', 'Hàng đợi sự kiện', 'Event outbox'),
  r('INT-11', 'integration/cutover', 'int.cutover.view', 'Số dư đầu kỳ và chuyển đổi', 'Opening balances and cutover'),

  r('OPS-01', 'operations/deploys', 'ops.deploy.view', 'Phát hành', 'Deployments', { tenant: true }),
  r('OPS-02', 'operations/observability', 'ops.observability.view', 'Giám sát và nhật ký', 'Observability and audit log', { tenant: true }),
  r('OPS-03', 'operations/backups', 'ops.backup.view', 'Sao lưu và phục hồi', 'Backups', { tenant: true }),
  r('OPS-04', 'operations/quotas', 'ops.quota.view', 'Hạn mức sử dụng', 'Quotas', { tenant: true }),
  r('OPS-05', 'operations/jobs', 'ops.job.view', 'Tác vụ nền', 'Background jobs'),
  r('OPS-06', 'operations/failover', 'ops.failover.request', 'Chuyển đổi dự phòng', 'Failover', { tenant: true }),
  r('OPS-08', 'operations/security-scans', 'ops.security_scan.view', 'Quét bảo mật', 'Security scans', { tenant: true }),

  r('CFG-01', 'configuration/registry', 'cfg.registry.view', 'Danh mục khóa cấu hình', 'Configuration registry', { tenant: true }),
  r('CFG-02', 'configuration/values', 'cfg.resolved.view', 'Giá trị cấu hình', 'Configuration values'),
  r('CFG-03', 'configuration/validation', 'cfg.merge_policy.view', 'Kiểm tra và gộp cấu hình', 'Validation and merge policy'),
  r('CFG-07', 'configuration/changes', 'cfg.change.submit', 'Thay đổi chờ duyệt', 'Pending changes'),
  r('CFG-08', 'configuration/revisions', 'cfg.revision.view', 'Lịch sử phiên bản cấu hình', 'Revisions'),
  r('CFG-11', 'configuration/snapshots', 'cfg.snapshot.view', 'Bản chụp chính sách', 'Policy snapshots'),
  r('CFG-13', 'configuration/secrets', 'cfg.secret.view_metadata', 'Tham chiếu bí mật', 'Secret references'),
];

export const homeRoute = routeRegistry[0]!;
export const blockedRoutes = routeRegistry.filter((x) => x.blockedBy);
