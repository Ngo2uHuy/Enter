// Route registry S1: nguồn duy nhất cho router, nav, breadcrumb và traceability capability (H1-08).
// Convention:
//  - path tương đối dưới /t/:tenantId/c/:companyId/ (khớp API /api/v1/tenants/{tenantId}/companies/{companyId}).
//  - capability = ID catalog (type-check bắt đầu bằng mã module); permission = key trong ERP-PERMISSION-MATRIX.
//  - blockedBy: 'G0-ux' = route chỉ đăng ký, KHÔNG có màn hình (DECISIONS §9.3) tới khi có formative người thật.
import type { Language } from '@erp/configuration-contracts';
import { routeExtraTitles } from './routeTitles';

export const moduleCodes = [
  'FND', 'IAM', 'MDM', 'WFL', 'DOC', 'CRM', 'SAL', 'PUR', 'INV', 'WMS', 'SCM', 'PLN', 'MFG', 'QMS', 'MNT',
  'FIN', 'AR', 'AP', 'CAS', 'TAX', 'AST', 'BUD', 'CST', 'HRM', 'PAY', 'PRJ', 'SVC', 'RET',
  'ICO', 'CON', 'EPM', 'GRC', 'INT', 'BIA', 'OPS', 'EXT', 'UXD', 'CFG', 'WEB',
] as const;
export type ModuleCode = (typeof moduleCodes)[number];
export type Capability = `${ModuleCode}-${number}`;

export interface RouteDef {
  capability: Capability;
  module: ModuleCode;
  path: string;
  permission: string;
  title: Record<Language, string>;
  /** API base mà màn hình dùng: company (mặc định) hoặc tenant-shared. */
  apiScope: 'company' | 'tenant';
  /** Hiện trong menu (route :param, route blocked thì không). */
  nav: boolean;
  blockedBy?: 'G0-ux';
}

type Opts = { tenant?: boolean; blockedBy?: 'G0-ux' };
const r = (capability: Capability, path: string, permission: string, vi: string, en: string, o: Opts = {}): RouteDef => {
  const extra = routeExtraTitles[path];
  if (!extra) throw new Error(`Missing localized route title for ${path}`);
  return {
    capability,
    module: capability.split('-')[0] as ModuleCode,
    path,
    permission,
    title: { vi, en, ja: extra.ja, 'zh-TW': extra['zh-TW'], ko: extra.ko },
    apiScope: o.tenant ? 'tenant' : 'company',
    nav: !o.blockedBy && !path.includes(':'),
    blockedBy: o.blockedBy,
  };
};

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
  r('INT-02', 'integration/mcp-server', 'int.mcp.view', 'MCP Server & Tích hợp AI', 'MCP Server & AI Integration'),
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

  // Release S2: CRM-01..04, PAY-09, BIA-01..02, WEB-01..06/08..10/12
  r('CRM-01', 'crm/leads', 'crm.lead.view', 'Khách hàng tiềm năng', 'Leads'),
  r('CRM-02', 'crm/contacts', 'crm.contact.view', 'Liên hệ & đồng ý', 'Contacts & consent'),
  r('CRM-03', 'crm/opportunities', 'crm.opportunity.view', 'Cơ hội bán hàng', 'Opportunities'),
  r('CRM-04', 'crm/activities', 'crm.activity.view', 'Hoạt động CRM', 'CRM activities'),
  r('PAY-09', 'payroll/insurance', 'pay.insurance.view', 'Bảo hiểm xã hội VN', 'VN social insurance'),
  r('BIA-01', 'analytics/reports', 'bia.report.view', 'Báo cáo vận hành', 'Operational reports'),
  r('BIA-02', 'analytics/dashboards', 'bia.dashboard.view', 'Dashboard theo vai trò', 'Role dashboards'),
  r('WEB-01', 'web/pages', 'web.page.view_draft', 'Trang công khai & CMS', 'Public pages & CMS', { tenant: true }),
  r('WEB-05', 'web/redirects', 'web.redirect.view', 'Điều hướng & 410', 'Redirects & 410', { tenant: true }),
  r('WEB-06', 'web/seo-governance', 'web.sitemap.view', 'Quản trị SEO & Sitemap', 'SEO & sitemap governance', { tenant: true }),

  // Release M: EXT/WMS/SCM/MFG/BUD/HRM/PAY/PRJ/SVC/RET
  r('EXT-01', 'extensions/contracts', 'comm.blanket_contract.manage', 'Hợp đồng khung & mở rộng', 'Blanket contracts & extensions'),
  r('WMS-01', 'wms/bins', 'wms.operations.manage', 'Quản lý vị trí kho WMS', 'WMS bin locations'),
  r('SCM-01', 'scm/shipments', 'scm.shipment.manage', 'Vận đơn & giao vận SCM', 'SCM shipments & freight'),
  r('MFG-03', 'mfg/production-orders', 'mfg.production.manage', 'Lệnh sản xuất MFG', 'Production orders'),
  r('BUD-01', 'budget/envelopes', 'bud.envelope.manage', 'Ngân sách & kiểm soát cam kết', 'Budget envelopes'),
  r('HRM-01', 'hrm/employees', 'hrm.employee.manage', 'Hồ sơ nhân sự HRM', 'Employees & HRM'),
  r('PAY-02', 'payroll/runs', 'pay.run.manage', 'Kỳ tính lương Payroll', 'Payroll runs'),
  r('PRJ-01', 'projects/list', 'prj.project.manage', 'Quản lý dự án PRJ', 'Projects & WBS'),
  r('SVC-02', 'service/tickets', 'svc.ticket.manage', 'Yêu cầu bảo hành & dịch vụ', 'Field service tickets'),
  r('RET-01', 'retail/pos-shifts', 'ret.pos.operate', 'Ca bán hàng POS', 'Retail POS shifts'),

  // Release E: ICO/CON/EPM/GRC/FND-08
  r('ICO-01', 'intercompany/transactions', 'ico.transaction.manage', 'Giao dịch nội bộ tập đoàn', 'Intercompany transactions'),
  r('CON-01', 'consolidation/packages', 'con.package.manage', 'Hợp nhất báo cáo tài chính', 'Consolidation packages', { tenant: true }),
  r('EPM-01', 'epm/scenarios', 'epm.scenario.manage', 'Hoạch định & dự báo EPM', 'EPM plans & scenarios'),
  r('GRC-01', 'grc/enterprise-risks', 'grc.enterprise.manage', 'Quản trị rủi ro & kiểm soát GRC', 'Enterprise risk & controls'),
  r('FND-08', 'enterprise/placements', 'ent.cell_placement.manage', 'Phân bổ cell & lưu trữ pháp lý', 'Cell placement & legal hold', { tenant: true }),

  // Release T: Global Residency, Restatement & AI Governance
  r('FND-10', 'global/residency', 'global.residency.manage', 'Cư trú dữ liệu & vòng phát hành', 'Data residency & release rings', { tenant: true }),
  r('CON-10', 'global/restatements', 'global.restatement.manage', 'Điều chỉnh hồi tố & báo cáo HĐQT', 'Group restatements & board packs', { tenant: true }),
  r('EXT-08', 'global/ai-governance', 'global.ai_governance.manage', 'Quản trị AI & kiểm soát dữ liệu', 'AI governance & residency', { tenant: true }),

  // VErp Business Practices Operational Screens (BP-01, BP-03, BP-10, BP-11)
  r('INV-02', 'inventory/material-reservations', 'inv.reservation.manage', 'Tạm giữ vật tư & thay thế', 'Material reservations & substitutes'),
  r('MFG-04', 'mfg/material-snapshots', 'mfg.material_snapshot.manage', 'Snapshot vật tư & chi phí LSX', 'Production material snapshots'),
  r('QMS-02', 'qms/inspection-batches', 'qms.batch.inspect', 'Phiếu kiểm tra chất lượng QC', 'QC inspection batches'),
  r('SAL-05', 'sales/order-progress', 'sal.order_progress.manage', 'Tiến độ & ưu tiên đơn hàng', 'Order priority & progress'),
  r('PUR-02', 'purchasing/assignments', 'pur.assignment.manage', 'Giao việc mua hàng & báo giá NCC', 'PO assignments & vendor quotes'),
  r('INV-05', 'inventory/packages', 'inv.package.manage', 'Quản lý kiện hàng (Tách / Gộp)', 'Stock packages (Split / Merge)'),
  r('MFG-05', 'mfg/handovers', 'mfg.handover.manage', 'Bàn giao sản lượng công đoạn', 'Production step handovers'),
  r('CST-04', 'finance/cost-clearing', 'fin.cost_clearing.manage', 'Giá thành sản phẩm & bù trừ công nợ', 'Product costing & AR/AP clearing'),
  r('HRM-05', 'hrm/attendance-summary', 'hrm.attendance.manage', 'Tổng hợp công & thống kê vắng mặt', 'Attendance & absence statistics'),
  r('PAY-02', 'payroll/f3p', 'pay.f3p.manage', 'Bảng tính lương 3P (SX / KD / GT)', '3P performance payroll'),

  // VErp Full Suite Waves 1-6
  r('HRM-02', 'hrm/leaves', 'hrm.leave_request.create', 'Đơn xin nghỉ phép', 'Leave requests'),
  r('HRM-02', 'hrm/leave-quotas', 'hrm.leave_quota.manage', 'Quỹ phép năm & quy tắc', 'Annual leave quotas'),
  r('HRM-03', 'hrm/overtime', 'hrm.overtime.manage', 'Đơn làm thêm giờ (OT)', 'Overtime requests'),
  r('HRM-04', 'hrm/shifts', 'hrm.shift_timesheet.manage', 'Ca làm việc & chấm công ngày', 'Shifts & daily timesheet'),
  r('PAY-02', 'payroll/additions', 'pay.addition.manage', 'Khoản cộng / trừ kỳ lương', 'Payroll additions & deductions'),
  r('PAY-05', 'payroll/my-payslips', 'pay.my_payslip.view', 'Phiếu lương & phép của tôi (ESS)', 'My payslips & leave (ESS)'),
  r('INV-02', 'inventory/boms', 'inv.bom.manage', 'Định mức vật tư (BOM) & nổ BOM', 'Product BOM & explosion'),
  r('INV-02', 'inventory/requirements', 'inv.stock_req.manage', 'Phiếu yêu cầu nhập / xuất kho', 'Stock requirements'),
  r('WMS-01', 'wms/layout', 'wms.layout.manage', 'Sơ đồ vị trí kho (Zone/Aisle/Bin)', 'Warehouse layout (Zone/Bin)'),
  r('INV-05', 'inventory/stock-take-confirm', 'inv.stock_take.confirm', 'Kiểm kê theo khu vực & xác nhận KT', 'Zone stock-take & confirmation'),
  r('MFG-01', 'mfg/steps-plans', 'mfg.work_step.manage', 'Công đoạn, khuôn & kế hoạch SX', 'Work steps, molds & plans'),
  r('MFG-05', 'mfg/outsource-labor', 'mfg.outsource.manage', 'Gia công ngoài & nhật ký nhân công', 'Outsource & labor logs'),
  r('QMS-01', 'qms/standards-aql', 'qms.standard.manage', 'Tiêu chuẩn QC & bảng mẫu AQL', 'QC standards & AQL rules'),
  r('QMS-03', 'qms/capa-complaints', 'qms.capa.manage', 'Phiếu CAPA & khiếu nại khách hàng', 'CAPA & customer complaints'),
  r('PUR-01', 'purchasing/suggestions-tiers', 'pur.suggest.manage', 'Đề xuất mua, bậc giá & nghiệm thu', 'Purchase suggestions, tiers & acceptance'),
  r('FIN-10', 'finance/order-pnl', 'fin.order_pnl.manage', 'Lãi lỗ đơn hàng (P&L) & phân bổ CP', 'Order P&L & overhead allocation'),
  r('CFG-01', 'configuration/gencode-calendar', 'cfg.gencode_calendar.manage', 'Sinh mã tự động, lịch lễ & tích hợp', 'Auto-numbering, calendar & mappings'),
  r('MFG-04', 'mfg/molds-month-plan', 'mfg.mold_semi.manage', 'Khuôn mẫu, BTP, kế hoạch tháng & gia công', 'Molds, semi-finished, month plan & outsource'),
  r('MFG-02', 'mfg/kiosk-board', 'mfg.plan.manage', 'Bảng tiến độ Xưởng (Kiosk / Quét QR)', 'Shop-floor Kiosk & QR Progress Board'),
  r('INV-07', 'inventory/purity-rotation', 'inv.purity_rotation.manage', 'Hàm lượng tinh khiết, thuộc tính & vòng quay kho', 'Purity calc, properties & inventory rotation'),
  r('INV-07', 'inventory/min-max-alerts', 'inv.reservation.manage', 'Cảnh báo tồn kho Min/Max & Chuỗi chứng từ', 'Min/Max stock alerts & document flow'),
  r('PUR-03', 'purchasing/material-calc-pricing', 'pur.material_calc_pricing.manage', 'Tính nhu cầu vật tư (MRP) & giá NCC', 'Material calc (MRP) & supplier pricing'),
  r('HRM-04', 'hrm/symbols-calendar', 'hrm.timekeeping_symbol_cal.manage', 'Ký hiệu chấm công & lịch phòng ban', 'Timekeeping symbols & department calendar'),
  r('CFG-01', 'configuration/barcode-guides', 'cfg.barcode_notify.manage', 'Mã vạch / QR, thông báo & hướng dẫn SOP', 'Barcode/QR, notifications & user guides'),
];

export const homeRoute = routeRegistry[0]!;
export const blockedRoutes = routeRegistry.filter((x) => x.blockedBy);
