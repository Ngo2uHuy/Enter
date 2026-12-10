using Erp.Core.Modules.Workflow.Application;
using Erp.Core.Modules.Workflow.Contracts;
using Erp.Core.Platform.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Erp.Infrastructure.Modules.Workflow;

public static class WorkflowInfrastructureModule
{
    public static IServiceCollection AddWorkflowModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, WorkflowPermissionModule>();
        services.AddScoped<IWorkflowStore, WorkflowStore>();
        services.AddScoped<ApprovalPolicyAdministration>();
        services.AddScoped<ApprovalDelegationAdministration>();
        services.AddScoped<ApprovalWorkflowService>();
        return services;
    }
}
