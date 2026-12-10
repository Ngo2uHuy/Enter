using Erp.Core.Modules.Tax.Application;
using Erp.Core.Modules.Tax.Contracts;
using Erp.Core.Platform.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Erp.Infrastructure.Modules.Tax;

public static class TaxInfrastructureModule
{
    public static IServiceCollection AddTaxModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, TaxPermissionModule>();
        services.AddScoped<ITaxCodeStore, TaxCodeStore>();
        services.AddScoped<TaxCodeAdministration>();
        services.AddScoped<ITaxComplianceStore, TaxComplianceStore>();
        services.AddScoped<TaxEinvoiceSeriesService>();
        services.AddScoped<TaxEinvoiceIssueService>();
        services.AddScoped<TaxEinvoiceCorrectionService>();
        services.AddScoped<TaxReturnAndRegisterService>();
        services.AddScoped<TaxFctAndPitService>();
        return services;
    }
}
