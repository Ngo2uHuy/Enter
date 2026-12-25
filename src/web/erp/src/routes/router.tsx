import { useTranslation } from 'react-i18next';
import { useEffect, useRef } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { createBrowserRouter, Navigate, useParams, type RouteObject } from 'react-router-dom';
import { EmptyState } from '@erp/design-system';
import { DirtyGuardProvider } from '../context/DirtyGuard';
import { companyKeyPrefix } from '../api/queryKeys';
import { NotFoundPage } from '../pages/NotFoundPage';
import { CompanyScopeProvider } from '../session/CompanyScope';
import { useSession } from '../session/SessionProvider';
import { AppShell } from '../shell/AppShell';
import { homeRoute, routeRegistry, type RouteDef } from './registry';

/** Vào "/" -> company đầu tiên của membership đầu tiên. Server vẫn xác minh membership ở mọi request. */
function RootRedirect() {
  const { t } = useTranslation();
  const session = useSession();
  const m = session.memberships.find((x) => x.companies.length > 0);
  const c = m?.companies[0];
  if (!m || !c) return <EmptyState title={t('shell.noCompany')} description="" />;
  return <Navigate to={`/t/${encodeURIComponent(m.tenantId)}/c/${encodeURIComponent(c.id)}/${homeRoute.path}`} replace />;
}

function CompanyLayout() {
  const { t } = useTranslation();
  const { tenantId, companyId } = useParams();
  const session = useSession();
  const client = useQueryClient();
  const previousScope = useRef<{ tenantId: string; companyId: string } | null>(null);
  useEffect(() => {
    const previous = previousScope.current;
    previousScope.current = tenantId && companyId ? { tenantId, companyId } : null;
    if (previous && (previous.tenantId !== tenantId || previous.companyId !== companyId)) {
      const queryKey = companyKeyPrefix(previous.tenantId, previous.companyId);
      void client.cancelQueries({ queryKey });
      client.removeQueries({ queryKey });
    }
    // Không dùng effect cleanup: StrictMode replay không được xóa cache scope hiện tại.
  }, [client, tenantId, companyId]);
  const allowed = session.memberships.some(
    (m) => m.tenantId === tenantId && m.companies.some((c) => c.id === companyId),
  );
  // Ngoài membership -> 404 (không lộ tồn tại); key theo company để bỏ toàn bộ state form/selection cũ.
  if (!tenantId || !companyId || !allowed) return <EmptyState title={t('shell.notMember')} description="" />;
  return (
    <CompanyScopeProvider key={`${tenantId}/${companyId}`} tenantId={tenantId} companyId={companyId}>
      <DirtyGuardProvider>
        <AppShell tenantId={tenantId} companyId={companyId} />
      </DirtyGuardProvider>
    </CompanyScopeProvider>
  );
}

const toRoute = (def: RouteDef): RouteObject => ({
  path: def.path,
  handle: { def },
  lazy: async () => {
    if (def.path === 'workspace') { const { WorkspacePage } = await import('../workspace/WorkspacePages'); return { Component: WorkspacePage }; }
    if (def.path === 'workspace/onboarding') { const { OnboardingPage } = await import('../workspace/WorkspacePages'); return { Component: OnboardingPage }; }
    if (def.path === 'foundation/tenants') { const { TenantOverviewPage } = await import('../foundation/TenantOverviewPage'); return { Component: TenantOverviewPage }; }
    if (def.path === 'foundation/entitlements') { const { EntitlementsPage } = await import('../foundation/TenantOverviewPage'); return { Component: EntitlementsPage }; }
    if (def.path === 'foundation/legal-entities') { const { LegalEntitiesPage } = await import('../foundation/LegalEntitiesPage'); return { Component: LegalEntitiesPage }; }
    if (def.path === 'foundation/org-units') { const { OrgUnitsPage } = await import('../foundation/OrgUnitsPage'); return { Component: OrgUnitsPage }; }
    if (def.path === 'foundation/warehouses') { const { WarehousesPage } = await import('../foundation/WarehousesPage'); return { Component: WarehousesPage }; }
    if (def.path === 'foundation/memberships') { const { CompanyMembershipsPage } = await import('../foundation/CompanyMembershipsPage'); return { Component: CompanyMembershipsPage }; }
    if (def.path === 'iam/sessions') {
      const { SessionsPage } = await import('../identity/SessionsPage');
      return { Component: SessionsPage };
    }
    if (def.path === 'iam/users') {
      const { MembersPage } = await import('../identity/MembersPage');
      return { Component: MembersPage };
    }
    if (def.path === 'iam/roles') {
      const { RolesPage } = await import('../identity/RolesPage');
      return { Component: RolesPage };
    }
    if (def.path === 'iam/grants') {
      const { GrantsPage } = await import('../identity/GrantsPage');
      return { Component: GrantsPage };
    }
    if (def.path === 'iam/scopes') { const { DataScopesPage } = await import('../governance/DataScopesPage'); return { Component: DataScopesPage }; }
    if (def.path === 'iam/field-policies') { const { FieldPoliciesPage } = await import('../governance/FieldPoliciesPage'); return { Component: FieldPoliciesPage }; }
    if (def.path === 'iam/sod-rules') { const { SodRulesPage } = await import('../governance/SodRulesPage'); return { Component: SodRulesPage }; }
    if (def.path === 'governance/sod-exceptions') { const { SodExceptionsPage } = await import('../governance/SodExceptionsPage'); return { Component: SodExceptionsPage }; }
    if (def.path === 'governance/privacy') { const { PrivacyPage } = await import('../operations/PrivacyPage'); return { Component: PrivacyPage }; }
    if (def.path === 'integration/imports') { const { DataImportsPage } = await import('../operations/ImportAndOutboxPages'); return { Component: DataImportsPage }; }
    if (def.path === 'integration/outbox') { const { EventOutboxPage } = await import('../operations/ImportAndOutboxPages'); return { Component: EventOutboxPage }; }
    if (def.path === 'operations/deploys') { const { OpsDeploysPage } = await import('../operations/OperationsCorePages'); return { Component: OpsDeploysPage }; }
    if (def.path === 'operations/observability') { const { OpsObservabilityPage } = await import('../operations/OperationsCorePages'); return { Component: OpsObservabilityPage }; }
    if (def.path === 'operations/backups') { const { OpsBackupsPage } = await import('../operations/OperationsCorePages'); return { Component: OpsBackupsPage }; }
    if (def.path === 'operations/quotas') { const { OpsQuotasAndJobsPage } = await import('../operations/OperationsCorePages'); return { Component: () => <OpsQuotasAndJobsPage mode="quotas" /> }; }
    if (def.path === 'operations/jobs') { const { OpsQuotasAndJobsPage } = await import('../operations/OperationsCorePages'); return { Component: () => <OpsQuotasAndJobsPage mode="jobs" /> }; }
    if (def.path === 'operations/failover') { const { OpsFailoverPage } = await import('../operations/OperationsResiliencePages'); return { Component: OpsFailoverPage }; }
    if (def.path === 'operations/security-scans') { const { OpsSecurityScansPage } = await import('../operations/OperationsResiliencePages'); return { Component: OpsSecurityScansPage }; }
    if (def.path === 'master-data/parties') { const { PartiesPage } = await import('../masterData/PartiesPage'); return { Component: PartiesPage }; }
    if (def.path === 'master-data/party-merge') { const { PartyMergePage } = await import('../masterData/PartyMergePage'); return { Component: PartyMergePage }; }
    if (def.path === 'master-data/items') { const { ItemsPage } = await import('../masterData/ItemsPage'); return { Component: ItemsPage }; }
    if (def.path === 'master-data/uoms') { const { UomsPage } = await import('../masterData/UomsPage'); return { Component: UomsPage }; }
    if (def.path === 'master-data/fx-rates') { const { FxRatesPage } = await import('../masterData/FxRatesPage'); return { Component: FxRatesPage }; }
    if (def.path === 'master-data/terms') { const { PaymentTermsPage } = await import('../masterData/PaymentTermsPage'); return { Component: PaymentTermsPage }; }
    if (def.path === 'master-data/chart-of-accounts') { const { CoaPage } = await import('../masterData/CoaPage'); return { Component: CoaPage }; }
    if (def.path === 'approvals/inbox') { const { ApprovalInboxPage } = await import('../workflow/ApprovalInboxPage'); return { Component: ApprovalInboxPage }; }
    if (def.path === 'approvals/policies') { const { ApprovalPoliciesPage } = await import('../workflow/ApprovalPoliciesPage'); return { Component: ApprovalPoliciesPage }; }
    if (def.path === 'approvals/delegations') { const { DelegationsPage } = await import('../workflow/DelegationsPage'); return { Component: DelegationsPage }; }
    if (def.path === 'documents/files') { const { DocumentFilesPage } = await import('../document/DocumentFilesPage'); return { Component: DocumentFilesPage }; }
    if (def.path === 'documents/templates') { const { DocumentTemplatesPage } = await import('../document/DocumentTemplatesPage'); return { Component: DocumentTemplatesPage }; }
    if (def.path === 'documents/discussions') { const { DocumentDiscussionsPage } = await import('../document/DocumentDiscussionsPage'); return { Component: DocumentDiscussionsPage }; }
    if (def.path === 'documents/search') { const { DocumentSearchPage } = await import('../document/DocumentSearchPage'); return { Component: DocumentSearchPage }; }
    if (def.path === 'documents/signatures') { const { DocumentSignaturesPage } = await import('../document/DocumentSignaturesPage'); return { Component: DocumentSignaturesPage }; }
    if (def.path === 'sales/quotes') { const { SalesQuotesPage } = await import('../sales/SalesCorePages'); return { Component: SalesQuotesPage }; }
    if (def.path === 'sales/orders') { const { SalesOrdersPage } = await import('../sales/SalesCorePages'); return { Component: SalesOrdersPage }; }
    if (def.path === 'sales/orders/new') { const { NewSalesOrderPage } = await import('../sales/NewSalesOrderPage'); return { Component: NewSalesOrderPage }; }
    if (def.path === 'sales/price-lists') { const { PriceListsPage } = await import('../sales/SalesCorePages'); return { Component: PriceListsPage }; }
    if (def.path === 'sales/credit-checks') { const { CreditChecksPage } = await import('../sales/SalesOpsPages'); return { Component: CreditChecksPage }; }
    if (def.path === 'sales/reservations') { const { SalesDeliveriesPage } = await import('../sales/SalesOpsPages'); return { Component: SalesDeliveriesPage }; }
    if (def.path === 'sales/invoice-requests') { const { InvoiceRequestsPage } = await import('../sales/SalesOpsPages'); return { Component: InvoiceRequestsPage }; }
    if (def.path === 'sales/returns') { const { SalesReturnsPage } = await import('../sales/SalesOpsPages'); return { Component: SalesReturnsPage }; }
    if (def.path === 'crm/leads') { const { CrmLeadsPage } = await import('../s2/S2Pages'); return { Component: CrmLeadsPage }; }
    if (def.path === 'crm/contacts') { const { CrmContactsPage } = await import('../s2/S2Pages'); return { Component: CrmContactsPage }; }
    if (def.path === 'crm/opportunities') { const { CrmOpportunitiesPage } = await import('../s2/S2Pages'); return { Component: CrmOpportunitiesPage }; }
    if (def.path === 'crm/activities') { const { CrmActivitiesPage } = await import('../s2/S2Pages'); return { Component: CrmActivitiesPage }; }
    if (def.path === 'payroll/insurance') { const { PayrollInsurancePage } = await import('../s2/S2Pages'); return { Component: PayrollInsurancePage }; }
    if (def.path === 'analytics/reports') { const { AnalyticsReportsPage } = await import('../s2/S2Pages'); return { Component: AnalyticsReportsPage }; }
    if (def.path === 'analytics/dashboards') { const { AnalyticsDashboardsPage } = await import('../s2/S2Pages'); return { Component: AnalyticsDashboardsPage }; }
    if (def.path === 'web/pages') { const { WebCmsPagesPage } = await import('../s2/S2Pages'); return { Component: WebCmsPagesPage }; }
    if (def.path === 'web/redirects') { const { WebRedirectsPage } = await import('../s2/S2Pages'); return { Component: WebRedirectsPage }; }
    if (def.path === 'web/seo-governance') { const { WebSeoGovernancePage } = await import('../s2/S2Pages'); return { Component: WebSeoGovernancePage }; }
    if (def.path === 'extensions/contracts') { const { ExtensionsHubPage } = await import('../m/MPages'); return { Component: ExtensionsHubPage }; }
    if (def.path === 'wms/bins') { const { WmsOperationsPage } = await import('../m/MPages'); return { Component: WmsOperationsPage }; }
    if (def.path === 'scm/shipments') { const { ScmShipmentsPage } = await import('../m/MPages'); return { Component: ScmShipmentsPage }; }
    if (def.path === 'mfg/production-orders') { const { ManufacturingOrdersPage } = await import('../m/MPages'); return { Component: ManufacturingOrdersPage }; }
    if (def.path === 'budget/envelopes') { const { BudgetEnvelopesPage } = await import('../m/MPages'); return { Component: BudgetEnvelopesPage }; }
    if (def.path === 'hrm/employees') { const { HrmEmployeesPage } = await import('../m/MPages'); return { Component: HrmEmployeesPage }; }
    if (def.path === 'payroll/runs') { const { PayrollRunsPage } = await import('../m/MPages'); return { Component: PayrollRunsPage }; }
    if (def.path === 'projects/list') { const { ProjectsHubPage } = await import('../m/MPages'); return { Component: ProjectsHubPage }; }
    if (def.path === 'service/tickets') { const { ServiceTicketsPage } = await import('../m/MPages'); return { Component: ServiceTicketsPage }; }
    if (def.path === 'retail/pos-shifts') { const { RetailPosPage } = await import('../m/MPages'); return { Component: RetailPosPage }; }
    if (def.path === 'intercompany/transactions') { const { IntercompanyPage } = await import('../e/EPages'); return { Component: IntercompanyPage }; }
    if (def.path === 'consolidation/packages') { const { ConsolidationPackagesPage } = await import('../e/EPages'); return { Component: ConsolidationPackagesPage }; }
    if (def.path === 'epm/scenarios') { const { EpmScenariosPage } = await import('../e/EPages'); return { Component: EpmScenariosPage }; }
    if (def.path === 'grc/enterprise-risks') { const { EnterpriseGrcPage } = await import('../e/EPages'); return { Component: EnterpriseGrcPage }; }
    if (def.path === 'enterprise/placements') { const { CellPlacementsPage } = await import('../e/EPages'); return { Component: CellPlacementsPage }; }
    if (def.path === 'global/residency') { const { DataResidencyPage } = await import('../t/TPages'); return { Component: DataResidencyPage }; }
    if (def.path === 'global/restatements') { const { GroupRestatementPage } = await import('../t/TPages'); return { Component: GroupRestatementPage }; }
    if (def.path === 'global/ai-governance') { const { AiGovernancePage } = await import('../t/TPages'); return { Component: AiGovernancePage }; }
    if (def.path === 'inventory/material-reservations') { const { MaterialReservationsPage } = await import('../operations/VerpBusinessPages'); return { Component: MaterialReservationsPage }; }
    if (def.path === 'mfg/material-snapshots') { const { MaterialSnapshotsPage } = await import('../operations/VerpBusinessPages'); return { Component: MaterialSnapshotsPage }; }
    if (def.path === 'qms/inspection-batches') { const { QcInspectionBatchesPage } = await import('../operations/VerpBusinessPages'); return { Component: QcInspectionBatchesPage }; }
    if (def.path === 'sales/order-progress') { const { OrderPriorityProgressPage } = await import('../operations/VerpBusinessPages'); return { Component: OrderPriorityProgressPage }; }
    if (def.path === 'purchasing/assignments') { const { PoAssignmentsPage } = await import('../operations/VerpModulesPages'); return { Component: PoAssignmentsPage }; }
    if (def.path === 'inventory/packages') { const { StockPackagesPage } = await import('../operations/VerpModulesPages'); return { Component: StockPackagesPage }; }
    if (def.path === 'mfg/handovers') { const { ProductionHandoversPage } = await import('../operations/VerpModulesPages'); return { Component: ProductionHandoversPage }; }
    if (def.path === 'finance/cost-clearing') { const { CostingAndClearingPage } = await import('../operations/VerpModulesPages'); return { Component: CostingAndClearingPage }; }
    if (def.path === 'hrm/attendance-summary') { const { AttendanceSummaryPage } = await import('../operations/VerpModulesPages'); return { Component: AttendanceSummaryPage }; }
    if (def.path === 'payroll/f3p') { const { Payroll3PPage } = await import('../operations/VerpModulesPages'); return { Component: Payroll3PPage }; }
    if (def.path === 'purchasing/requisitions') { const { RequisitionsPage } = await import('../purchasing/PurchasingCorePages'); return { Component: RequisitionsPage }; }
    if (def.path === 'purchasing/orders') { const { PurchaseOrdersPage } = await import('../purchasing/PurchasingCorePages'); return { Component: PurchaseOrdersPage }; }
    if (def.path === 'purchasing/orders/new' || def.path === 'purchasing/orders/:orderId/edit') { const { PurchaseOrderEditorPage } = await import('../purchasing/PurchaseOrderEditorPage'); return { Component: PurchaseOrderEditorPage }; }
    if (def.path === 'purchasing/receipts') { const { GoodsReceiptsPage } = await import('../purchasing/PurchasingCorePages'); return { Component: GoodsReceiptsPage }; }
    if (def.path === 'purchasing/receipts/new') { const { NewGoodsReceiptPage } = await import('../purchasing/NewGoodsReceiptPage'); return { Component: NewGoodsReceiptPage }; }
    if (def.path === 'purchasing/invoices') { const { InvoiceMatchingPage } = await import('../purchasing/PurchasingOpsPages'); return { Component: InvoiceMatchingPage }; }
    if (def.path === 'payables/invoices/:invoiceId/matching') { const { ThreeWayMatchingPage } = await import('../purchasing/ThreeWayMatchingPage'); return { Component: ThreeWayMatchingPage }; }
    if (def.path === 'purchasing/returns') { const { PurchaseReturnsPage } = await import('../purchasing/PurchasingOpsPages'); return { Component: PurchaseReturnsPage }; }
    if (def.path === 'inventory/stock') { const { StockOnHandPage } = await import('../inventory/InventoryCorePages'); return { Component: StockOnHandPage }; }
    if (def.path === 'inventory/movements') { const { StockMovementsPage } = await import('../inventory/InventoryCorePages'); return { Component: StockMovementsPage }; }
    if (def.path === 'inventory/transfers') { const { StockTransfersPage } = await import('../inventory/InventoryOpsPages'); return { Component: StockTransfersPage }; }
    if (def.path === 'inventory/adjustments') { const { StockAdjustmentsPage } = await import('../inventory/InventoryOpsPages'); return { Component: StockAdjustmentsPage }; }
    if (def.path === 'inventory/counts') { const { PhysicalCountsPage } = await import('../inventory/InventoryOpsPages'); return { Component: PhysicalCountsPage }; }
    if (def.path === 'inventory/costing') { const { InventoryCostingPage } = await import('../inventory/InventoryCorePages'); return { Component: InventoryCostingPage }; }
    if (def.path === 'inventory/transfer-docs') { const { TransferDocsPage } = await import('../inventory/InventoryCorePages'); return { Component: TransferDocsPage }; }
    if (def.path === 'finance/ledgers') { const { LedgersPage } = await import('../finance/LedgersPage'); return { Component: LedgersPage }; }
    if (def.path === 'finance/periods') { const { PeriodsPage } = await import('../finance/PeriodsPage'); return { Component: PeriodsPage }; }
    if (def.path === 'finance/journals' || def.path === 'finance/reversals') { const { JournalsPage } = await import('../finance/JournalsPage'); return { Component: JournalsPage }; }
    if (def.path === 'finance/postings') { const { PostingsPage } = await import('../finance/PostingsPage'); return { Component: PostingsPage }; }
    if (def.path === 'finance/recurring') { const { RecurringPage } = await import('../finance/RecurringPage'); return { Component: RecurringPage }; }
    if (def.path === 'finance/reports') { const { FinanceReportsPage } = await import('../finance/CashFlowAndFxPages'); return { Component: FinanceReportsPage }; }
    if (def.path === 'finance/trial-balance') { const { TrialBalancePage } = await import('../finance/TrialBalancePage'); return { Component: TrialBalancePage }; }
    if (def.path === 'finance/cash-flow') { const { CashFlowPage } = await import('../finance/CashFlowAndFxPages'); return { Component: CashFlowPage }; }
    if (def.path === 'finance/fx-revaluation') { const { FxRevaluationPage } = await import('../finance/CashFlowAndFxPages'); return { Component: FxRevaluationPage }; }
    if (def.path === 'finance/statutory-reports') { const { StatutoryReportsPage } = await import('../finance/StatutoryReportsPage'); return { Component: StatutoryReportsPage }; }
    if (def.path === 'finance/closing-entries') { const { ClosingEntriesPage } = await import('../finance/ClosingAndBranchPages'); return { Component: ClosingEntriesPage }; }
    if (def.path === 'finance/branch-ledgers') { const { BranchLedgersPage } = await import('../finance/ClosingAndBranchPages'); return { Component: BranchLedgersPage }; }
    if (def.path === 'finance/translation') { const { TranslationPage } = await import('../finance/TranslationAndProvisionsPages'); return { Component: TranslationPage }; }
    if (def.path === 'finance/provisions') { const { ProvisionsPage } = await import('../finance/TranslationAndProvisionsPages'); return { Component: ProvisionsPage }; }
    if (def.path === 'integration/cutover') { const { CutoverPage } = await import('../cutover/CutoverPage'); return { Component: CutoverPage }; }
    if (def.path === 'receivables/invoices') { const { ArInvoicesPage } = await import('../subledger/ArInvoicesReceiptsPages'); return { Component: ArInvoicesPage }; }
    if (def.path === 'receivables/receipts') { const { ArReceiptsPage } = await import('../subledger/ArInvoicesReceiptsPages'); return { Component: ArReceiptsPage }; }
    if (def.path === 'receivables/notes') { const { ArNotesPage } = await import('../subledger/ArNotesAgingPages'); return { Component: ArNotesPage }; }
    if (def.path === 'receivables/aging') { const { ArAgingPage } = await import('../subledger/ArNotesAgingPages'); return { Component: ArAgingPage }; }
    if (def.path === 'payables/invoices' || def.path === 'payables/holds' || def.path === 'payables/aging') { const { ApInvoicesPage } = await import('../subledger/ApCorePages'); return { Component: ApInvoicesPage }; }
    if (def.path === 'payables/prepayments') { const { ApPrepaymentsPage } = await import('../subledger/ApCorePages'); return { Component: ApPrepaymentsPage }; }
    if (def.path === 'payables/notes') { const { ApNotesPage } = await import('../subledger/ApCorePages'); return { Component: ApNotesPage }; }
    if (def.path === 'payables/advances') { const { EmployeeAdvancesPage } = await import('../subledger/EmployeeAdvancesPage'); return { Component: EmployeeAdvancesPage }; }
    if (def.path === 'payables/inbound-invoices') { const { InboundInvoicesPage } = await import('../subledger/InboundInvoicesPage'); return { Component: InboundInvoicesPage }; }
    if (def.path === 'cash/accounts') { const { CashAccountsPage } = await import('../subledger/CashCorePages'); return { Component: CashAccountsPage }; }
    if (def.path === 'cash/payments') { const { CashPaymentsPage } = await import('../subledger/CashCorePages'); return { Component: CashPaymentsPage }; }
    if (def.path === 'cash/transfers') { const { CashTransfersPage } = await import('../subledger/CashCorePages'); return { Component: CashTransfersPage }; }
    if (def.path === 'cash/statements' || def.path === 'cash/reconciliation') { const { BankStatementsPage } = await import('../subledger/CashReconLoanPages'); return { Component: BankStatementsPage }; }
    if (def.path === 'cash/payment-batches') { const { PaymentBatchesPage } = await import('../subledger/CashReconLoanPages'); return { Component: PaymentBatchesPage }; }
    if (def.path === 'cash/loans') { const { BankLoansPage } = await import('../subledger/CashReconLoanPages'); return { Component: BankLoansPage }; }
    if (def.path === 'tax/codes') { const { TaxCodesPage } = await import('../tax/TaxCodesPage'); return { Component: TaxCodesPage }; }
    if (def.path === 'tax/registers') { const { TaxRegistersPage } = await import('../tax/TaxRegistersAndReturnsPages'); return { Component: TaxRegistersPage }; }
    if (def.path === 'tax/e-invoices') { const { TaxEinvoicesPage } = await import('../tax/TaxEinvoicePages'); return { Component: TaxEinvoicesPage }; }
    if (def.path === 'tax/e-invoice-adjustments') { const { TaxEinvoiceAdjustmentsPage } = await import('../tax/TaxEinvoiceAdjustmentsPage'); return { Component: TaxEinvoiceAdjustmentsPage }; }
    if (def.path === 'tax/returns') { const { TaxReturnsPage } = await import('../tax/TaxReturnsPage'); return { Component: TaxReturnsPage }; }
    if (def.path === 'tax/withholding') { const { TaxWithholdingPage } = await import('../tax/TaxRegistersAndReturnsPages'); return { Component: TaxWithholdingPage }; }
    if (def.path === 'tax/cit') { const { TaxCitPage } = await import('../tax/TaxCitFctPitPages'); return { Component: TaxCitPage }; }
    if (def.path === 'tax/contractor') { const { TaxContractorPage } = await import('../tax/TaxCitFctPitPages'); return { Component: TaxContractorPage }; }
    if (def.path === 'tax/pit-certificates') { const { TaxPitCertificatesPage } = await import('../tax/TaxCitFctPitPages'); return { Component: TaxPitCertificatesPage }; }
    if (def.path === 'tax/e-invoice-lifecycle') { const { TaxEinvoiceLifecyclePage } = await import('../tax/TaxEinvoicePages'); return { Component: TaxEinvoiceLifecyclePage }; }
    if (def.path === 'assets/register') { const { AssetRegisterPage } = await import('../assets/AssetsCorePages'); return { Component: AssetRegisterPage }; }
    if (def.path === 'assets/capitalization') { const { AssetCapitalizationPage } = await import('../assets/AssetsCorePages'); return { Component: AssetCapitalizationPage }; }
    if (def.path === 'assets/depreciation-policies') { const { DepreciationPoliciesPage } = await import('../assets/AssetsCorePages'); return { Component: DepreciationPoliciesPage }; }
    if (def.path === 'assets/depreciation') { const { AssetDepreciationPage } = await import('../assets/AssetsOpsPages'); return { Component: AssetDepreciationPage }; }
    if (def.path === 'assets/disposals') { const { AssetDisposalsPage } = await import('../assets/AssetsOpsPages'); return { Component: AssetDisposalsPage }; }
    if (def.path === 'assets/prepaid') { const { PrepaidToolsPage } = await import('../assets/PrepaidToolsPage'); return { Component: PrepaidToolsPage }; }
    if (def.path === 'configuration/registry' || def.path === 'configuration/validation') {
      const { ConfigurationRegistryPage } = await import('../configuration/ConfigurationRegistryPage');
      return { Component: ConfigurationRegistryPage };
    }
    if (def.path === 'configuration/values' || def.path === 'configuration/changes' || def.path === 'configuration/revisions') {
      const { ConfigurationPage } = await import('../configuration/ConfigurationPage');
      return { Component: ConfigurationPage };
    }
    if (def.path === 'configuration/snapshots') {
      const { PolicySnapshotsPage } = await import('../configuration/PolicySnapshotsPage');
      return { Component: PolicySnapshotsPage };
    }
    if (def.path === 'configuration/secrets') {
      const { SecretReferencesPage } = await import('../configuration/SecretReferencesPage');
      return { Component: SecretReferencesPage };
    }
    if (def.path === 'hrm/leaves') { const { LeaveRequestsPage } = await import('../operations/VerpWave1HrmPages'); return { Component: LeaveRequestsPage }; }
    if (def.path === 'hrm/leave-quotas') { const { LeaveQuotasPage } = await import('../operations/VerpWave1HrmPages'); return { Component: LeaveQuotasPage }; }
    if (def.path === 'hrm/overtime') { const { OvertimeRequestsPage } = await import('../operations/VerpWave1HrmPages'); return { Component: OvertimeRequestsPage }; }
    if (def.path === 'hrm/shifts') { const { ShiftTimesheetPage } = await import('../operations/VerpWave1HrmPages'); return { Component: ShiftTimesheetPage }; }
    if (def.path === 'payroll/additions') { const { PayrollAdditionsPage } = await import('../operations/VerpWave1HrmPages'); return { Component: PayrollAdditionsPage }; }
    if (def.path === 'payroll/my-payslips') { const { MyPayslipsPage } = await import('../operations/VerpWave1HrmPages'); return { Component: MyPayslipsPage }; }
    if (def.path === 'inventory/boms') { const { ProductBomPage } = await import('../operations/VerpWave2InventoryPages'); return { Component: ProductBomPage }; }
    if (def.path === 'inventory/requirements') { const { StockRequirementsPage } = await import('../operations/VerpWave2InventoryPages'); return { Component: StockRequirementsPage }; }
    if (def.path === 'wms/layout') { const { WarehouseLayoutPage } = await import('../operations/VerpWave2InventoryPages'); return { Component: WarehouseLayoutPage }; }
    if (def.path === 'inventory/stock-take-confirm') { const { StockTakeConfirmPage } = await import('../operations/VerpWave2InventoryPages'); return { Component: StockTakeConfirmPage }; }
    if (def.path === 'mfg/steps-plans') { const { MfgStepsPlansPage } = await import('../operations/VerpExtendedSuitePages'); return { Component: MfgStepsPlansPage }; }
    if (def.path === 'mfg/outsource-labor') { const { MfgOutsourceLaborPage } = await import('../operations/VerpExtendedSuitePages'); return { Component: MfgOutsourceLaborPage }; }
    if (def.path === 'qms/standards-aql') { const { QmsStandardsAqlPage } = await import('../operations/VerpExtendedSuitePages'); return { Component: QmsStandardsAqlPage }; }
    if (def.path === 'qms/capa-complaints') { const { QmsCapaComplaintsPage } = await import('../operations/VerpExtendedSuitePages'); return { Component: QmsCapaComplaintsPage }; }
    if (def.path === 'purchasing/suggestions-tiers') { const { PurSalAdvancedPage } = await import('../operations/VerpExtendedSuitePages'); return { Component: PurSalAdvancedPage }; }
    if (def.path === 'finance/order-pnl') { const { FinPnlOverheadPage } = await import('../operations/VerpExtendedSuitePages'); return { Component: FinPnlOverheadPage }; }
    if (def.path === 'configuration/gencode-calendar') { const { PlatformGovExtensionsPage } = await import('../operations/VerpExtendedSuitePages'); return { Component: PlatformGovExtensionsPage }; }
    if (def.path === 'integration/mcp-server') { const { McpServerPage } = await import('../operations/McpServerPage'); return { Component: McpServerPage }; }
    if (def.path === 'mfg/molds-month-plan') { const { MfgMoldsMonthPlanPage } = await import('../operations/VerpGapClosurePages'); return { Component: MfgMoldsMonthPlanPage }; }
    if (def.path === 'mfg/kiosk-board') { const { MfgKioskBoardPage } = await import('../operations/MfgKioskBoardPage'); return { Component: MfgKioskBoardPage }; }
    if (def.path === 'inventory/purity-rotation') { const { InvPurityRotationPage } = await import('../operations/VerpGapClosurePages'); return { Component: InvPurityRotationPage }; }
    if (def.path === 'inventory/min-max-alerts') { const { InvMinMaxAndFlowPage } = await import('../operations/InvMinMaxAndFlowPage'); return { Component: InvMinMaxAndFlowPage }; }
    if (def.path === 'purchasing/material-calc-pricing') { const { PurMaterialCalcPricingPage } = await import('../operations/VerpGapClosurePages'); return { Component: PurMaterialCalcPricingPage }; }
    if (def.path === 'hrm/symbols-calendar') { const { HrmSymbolsCalendarPage } = await import('../operations/VerpGapClosurePages'); return { Component: HrmSymbolsCalendarPage }; }
    if (def.path === 'configuration/barcode-guides') { const { CfgBarcodeGuidesPage } = await import('../operations/VerpGapClosurePages'); return { Component: CfgBarcodeGuidesPage }; }
    const { RoutePage } = await import('../pages/RoutePage');
    return { Component: () => <RoutePage def={def} /> };
  },
});

export const router = createBrowserRouter([
  { path: '/', element: <RootRedirect /> },
  {
    path: '/invitations/accept',
    lazy: async () => {
      const { AcceptInvitationPage } = await import('../identity/AcceptInvitationPage');
      return { Component: AcceptInvitationPage };
    },
  },
  {
    path: '/t/:tenantId/c/:companyId',
    element: <CompanyLayout />,
    children: [
      { index: true, element: <Navigate to={homeRoute.path} replace /> },
      ...routeRegistry.map(toRoute),
      { path: '*', element: <NotFoundPage /> },
    ],
  },
  { path: '*', element: <NotFoundPage /> },
]);
