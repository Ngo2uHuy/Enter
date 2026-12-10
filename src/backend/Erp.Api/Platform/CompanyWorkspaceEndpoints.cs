using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Operations;

namespace Erp.Api.Platform;

[Capability("UXD-03")]
[Capability("UXD-12")]
public static class CompanyWorkspaceEndpoints
{
    public static RouteGroupBuilder MapCompanyWorkspace(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/workspace").WithTags("Workspace");
        g.MapGet("/preferences", async (WorkspaceAndOnboardingService h, CancellationToken ct) =>
            TypedResults.Ok(await h.GetMyPreferencesAsync(ct).ConfigureAwait(false))).WithName("GetWorkspacePreferences");
        g.MapPut("/preferences", async (HttpContext http, WorkspaceAndOnboardingService h, SaveWorkspacePrefRequest b, CancellationToken ct) =>
        {
            var r = await h.SaveMyPreferencesAsync(b.Density, b.PinnedRoutesJson, b.OnboardingStepsJson, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version);
            return TypedResults.Ok(r);
        }).WithName("SaveWorkspacePreferences").RequireIdempotency("uxd.workspace.save").WithEntityVersion();
        return company;
    }
}
