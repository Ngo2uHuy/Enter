using Erp.Core.Modules.Finance.Application;
using Erp.Core.Modules.Finance.Application.ApproveJournal;
using Erp.Core.Modules.Finance.Application.CancelJournal;
using Erp.Core.Modules.Finance.Application.CreateManualJournal;
using Erp.Core.Modules.Finance.Application.GetJournal;
using Erp.Core.Modules.Finance.Application.GetTrialBalance;
using Erp.Core.Modules.Finance.Application.Ports;
using Erp.Core.Modules.Finance.Application.Posting;
using Erp.Core.Modules.Finance.Application.PostJournal;
using Erp.Core.Modules.Finance.Application.ReverseJournal;
using Erp.Core.Modules.Finance.Application.SubmitJournal;
using Erp.Core.Modules.Finance.Application.UpdateManualJournal;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Erp.Infrastructure.Modules.Finance;

/// <summary>Đăng ký module Finance (FIN-03/04/06/07): adapter Infrastructure + handler Core.</summary>
public static class FinanceInfrastructureModule
{
    public static IServiceCollection AddFinanceModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, FinancePermissionModule>();
        services.AddSingleton<IConfigModule, FinanceConfigurationModule>();
        services.AddScoped<IJournalStore, JournalStore>();
        services.AddScoped<ILedgerStore, LedgerStore>();
        services.AddScoped<IFinanceFoundationStore, FinanceFoundationStore>();
        services.AddScoped<IFinanceExtendedStore, FinanceExtendedStore>();
        services.AddScoped<LedgerAdministration>();
        services.AddScoped<FiscalPeriodAdministration>();
        services.AddScoped<FinanceOperationsService>();
        services.AddScoped<FinanceReportingAndCloseService>();
        services.AddScoped<FinanceProvisionService>();
        services.AddScoped<IFinanceQueries, FinanceQueries>();
        services.AddScoped<PostingLockState>();
        services.AddScoped<JournalLineFactory>();
        services.AddScoped<PostingService>();
        services.AddScoped<IPostingService>(sp => sp.GetRequiredService<PostingService>());
        services.AddScoped<IReceiptAccounting, ReceiptAccounting>();
        services.AddScoped<IApInvoiceAccounting, ApInvoiceAccounting>();
        services.AddScoped<ITreasuryAccounting, TreasuryAccounting>();
        services.AddScoped<IPurchaseReturnAccounting, PurchaseReturnAccounting>();
        services.AddScoped<IServiceAcceptanceAccounting, ServiceAcceptanceAccounting>();
        services.AddScoped<CreateManualJournalHandler>();
        services.AddScoped<UpdateManualJournalHandler>();
        services.AddScoped<SubmitJournalHandler>();
        services.AddScoped<ApproveJournalHandler>();
        services.AddScoped<RejectJournalHandler>();
        services.AddScoped<CancelJournalHandler>();
        services.AddScoped<PostJournalHandler>();
        services.AddScoped<ReverseJournalHandler>();
        services.AddScoped<GetJournalHandler>();
        services.AddScoped<GetTrialBalanceHandler>();
        return services;
    }
}
