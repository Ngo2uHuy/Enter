using Erp.Core.Modules.MasterData.Application;
using Erp.Core.Modules.MasterData.Contracts;
using Erp.Core.Platform.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Erp.Infrastructure.Modules.MasterData;

public static class MasterDataInfrastructureModule
{
    public static IServiceCollection AddMasterDataModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, MasterDataPermissionModule>();
        services.AddScoped<IPartyStore, PartyStore>();
        services.AddScoped<IItemUomStore, ItemUomStore>();
        services.AddScoped<IRatesTermsCoaStore, RatesTermsCoaStore>();
        services.AddScoped<PartyAdministration>();
        services.AddScoped<ItemUomAdministration>();
        services.AddScoped<FxRateAdministration>();
        services.AddScoped<PaymentTermAdministration>();
        services.AddScoped<CoaAdministration>();
        return services;
    }
}
