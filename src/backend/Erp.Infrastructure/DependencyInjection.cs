using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Configuration;
using Erp.Core.Platform.Foundation;
using Erp.Core.Platform.Governance;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Identity;
using Erp.Core.Platform.Jobs;
using Erp.Core.Platform.Numbering;
using Erp.Core.Platform.Outbox;
using Erp.Core.Platform.Reference;
using Erp.Core.Platform.Transactions;
using Erp.Infrastructure.Audit;
using Erp.Infrastructure.Configuration;
using Erp.Infrastructure.Foundation;
using Erp.Infrastructure.Governance;
using Erp.Infrastructure.Identity;
using Erp.Infrastructure.Idempotency;
using Erp.Infrastructure.Jobs;
using Erp.Infrastructure.Modules.Assets;
using Erp.Infrastructure.Modules.Cutover;
using Erp.Infrastructure.Modules.Document;
using Erp.Infrastructure.Modules.Finance;
using Erp.Infrastructure.Modules.Inventory;
using Erp.Infrastructure.Modules.MasterData;
using Erp.Infrastructure.Modules.Payables;
using Erp.Infrastructure.Modules.Purchasing;
using Erp.Infrastructure.Modules.Receivables;
using Erp.Infrastructure.Modules.Sales;
using Erp.Infrastructure.Modules.Tax;
using Erp.Infrastructure.Modules.Treasury;
using Erp.Infrastructure.Modules.Workflow;
using Erp.Infrastructure.Numbering;
using Erp.Infrastructure.Operations;
using Erp.Infrastructure.Outbox;
using Erp.Infrastructure.Persistence;
using Erp.Infrastructure.Persistence.Migrations;
using Erp.Infrastructure.Reference;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Erp.Infrastructure;

/// <summary>Composition root dùng chung Api/Worker. Connection string chỉ đọc khi resolve (build-time OpenAPI không cần DB).</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddErpInfrastructure(this IServiceCollection services, ErpInfrastructureOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        services.AddSingleton(options);
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IIdGenerator, UuidV7Generator>();
        services.AddSingleton(_ => new NpgsqlDataSourceBuilder(
                options.ConnectionString ?? throw new InvalidOperationException("Thiếu cấu hình Erp:ConnectionString (đặt qua biến môi trường)."))
            .Build());
        services.AddDbContext<ErpDbContext>((sp, builder) => builder
            .UseNpgsql(sp.GetRequiredService<NpgsqlDataSource>(), npgsql => npgsql.SetPostgresVersion(17, 0))
            .AddInterceptors(TenantContextInterceptor.Instance, ExplicitTransactionGuardInterceptor.Instance));
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<ErpDbContext>());

        services.AddScoped<IExecutionScopeAccessor, ExecutionScopeAccessor>();
        services.AddScoped<IdempotencyContext>();
        services.AddScoped<IdempotencyCompletion>();
        services.AddScoped<IIdempotencyService, IdempotencyService>();
        services.AddScoped<ITransactionRunner, TransactionRunner>();
        services.AddScoped<IOutboxWriter, OutboxWriter>();
        services.AddScoped<IAuditWriter, AuditWriter>();
        services.AddScoped<INumberingService, NumberingService>();
        services.AddScoped<IConfigRegistry, ConfigRegistry>();
        services.AddSingleton<ConfigCatalog>();
        services.AddSingleton<IPermissionModule, ConfigPermissionModule>();
        services.AddScoped<IConfigChangeStore, ConfigChangeStore>();
        services.AddScoped<ConfigChangeHandler>();
        services.AddScoped<IConfigGovernanceStore, ConfigGovernanceStore>();
        services.AddScoped<ConfigSnapshotAdministration>();
        services.AddScoped<SecretReferenceAdministration>();
        services.AddScoped<IJobHandler, ConfigActivationJob>();
        services.AddScoped<IJobScheduler, JobScheduler>();
        services.AddScoped<ICurrencyCatalog, CurrencyCatalog>();
        services.AddScoped<IPermissionService, PermissionService>();
        services.AddSingleton<IPermissionModule, IamPermissionModule>();
        services.AddScoped<IIamAdministrationStore, IamAdministrationStore>();
        services.AddScoped<IamAdministration>();
        services.AddScoped<IInvitationStore, InvitationStore>();
        services.AddScoped<IInvitationAcceptanceStore, InvitationAcceptanceStore>();
        services.AddScoped<InvitationAdministration>();
        services.AddScoped<InvitationAcceptance>();
        services.AddScoped<ISessionRegistry, SessionRegistry>();
        services.AddScoped<ITenantSessionStore, TenantSessionStore>();
        services.AddScoped<SessionAdministration>();
        services.AddScoped<IAuthPolicyStore, AuthPolicyStore>();
        services.AddScoped<IStepUpVerifier, StepUpVerifier>();
        services.AddScoped<AuthPolicyAdministration>();
        services.AddSingleton<IPermissionModule, FoundationPermissionModule>();
        services.AddScoped<IFoundationTenantStore, FoundationTenantStore>();
        services.AddScoped<ILegalEntityStore, LegalEntityStore>();
        services.AddScoped<IOrgStructureStore, OrgStructureStore>();
        services.AddScoped<TenantAdministration>();
        services.AddScoped<LegalEntityAdministration>();
        services.AddScoped<OrgUnitAdministration>();
        services.AddScoped<WarehouseAdministration>();
        services.AddSingleton<IPermissionModule, GovernancePermissionModule>();
        services.AddScoped<IGovernanceStore, GovernanceStore>();
        services.AddScoped<IAbacScopeEvaluator, AbacScopeEvaluator>();
        services.AddScoped<DataScopeAdministration>();
        services.AddScoped<FieldMaskingAdministration>();
        services.AddScoped<IFieldMaskingService>(sp => sp.GetRequiredService<FieldMaskingAdministration>());
        services.AddScoped<SodRuleAdministration>();
        services.AddScoped<SodExceptionAdministration>();
        services.AddScoped<IMembershipResolver, MembershipResolver>();
        services.AddScoped<CellTenantDirectory>();
        services.AddScoped<OutboxDispatcher>();
        services.AddScoped<InboxProcessor>();
        services.AddScoped<JobRunner>();
        services.AddSingleton<IIntegrationEventPublisher, InProcessEventPublisher>();
        services.AddSingleton<SqlMigrationRunner>();

        services.AddFinanceModule();
        services.AddMasterDataModule();
        services.AddWorkflowModule();
        services.AddDocumentModule();
        services.AddTaxModule();
        services.AddCutoverModule();
        services.AddReceivablesModule();
        services.AddPayablesModule();
        services.AddTreasuryModule();
        services.AddAssetsModule();
        services.AddInventoryModule();
        services.AddPurchasingModule();
        services.AddSalesModule();
        services.AddOperationsModule();
        services.AddSingleton(sp => new PermissionCatalog(sp.GetServices<IPermissionModule>()));
        return services;
    }
}
