using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Platform.Operations;

[Capability("UXD-03")]
[Capability("UXD-12")]
public sealed class WorkspaceAndOnboardingService(ITransactionRunner tx, IOperationsStore store, IPermissionService perms,
    IExecutionScopeAccessor scopes, IAuditWriter audit, IdempotencyCompletion idem)
{
    public Task<UxWorkspacePreferenceDto> GetMyPreferencesAsync(CancellationToken ct) => tx.ReadAsync(async c =>
    {
        if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("uxd.company_scope"));
        await perms.RequireAsync(OperationsPermissions.WorkspaceView, c).ConfigureAwait(false);
        var uid = scopes.Current.RequiredUser.Value;
        return await store.GetWorkspacePrefAsync(uid, c).ConfigureAwait(false) ?? new UxWorkspacePreferenceDto(uid, "comfortable", "[]", "[]", 0);
    }, ct);

    public Task<UxWorkspacePreferenceDto> SaveMyPreferencesAsync(string density, string pinnedJson, string onboardingJson, CancellationToken ct0)
    {
        if (density is not ("comfortable" or "compact")) throw new ErpException(PlatformErrors.InvalidField("density", "uxd.input.invalid", "comfortable|compact."));
        return tx.ExecuteAsync(async ct =>
        {
            if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("uxd.company_scope"));
            await perms.RequireAsync(OperationsPermissions.WorkspaceView, ct).ConfigureAwait(false);
            var uid = scopes.Current.RequiredUser.Value;
            var cur = await store.GetWorkspacePrefAsync(uid, ct).ConfigureAwait(false);
            var dto = new UxWorkspacePreferenceDto(uid, density, string.IsNullOrWhiteSpace(pinnedJson) ? "[]" : pinnedJson, string.IsNullOrWhiteSpace(onboardingJson) ? "[]" : onboardingJson, (cur?.Version ?? 0) + 1);
            await store.UpsertWorkspacePrefAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("uxd.workspace.updated", "uxd.preference", uid, "UXD-03", density), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(200, "uxd.preference", uid, dto.Version, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }
}
