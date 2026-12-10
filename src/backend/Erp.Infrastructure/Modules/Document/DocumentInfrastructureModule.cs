using Erp.Core.Modules.Document.Application;
using Erp.Core.Modules.Document.Contracts;
using Erp.Core.Platform.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Erp.Infrastructure.Modules.Document;

public static class DocumentInfrastructureModule
{
    public static IServiceCollection AddDocumentModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, DocumentPermissionModule>();
        services.AddScoped<IDocumentStore, DocumentStore>();
        services.AddScoped<DocumentFileAdministration>();
        services.AddScoped<DocumentTemplateAdministration>();
        services.AddScoped<DocumentCollaborationService>();
        services.AddScoped<DocumentSigningAdministration>();
        return services;
    }
}
