using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Identity;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Platform.Governance;

[Capability("IAM-05")]
public sealed class FieldMaskingAdministration(ITransactionRunner transactions, IGovernanceStore store,
    IPermissionService permissions, IStepUpVerifier stepUp, IExecutionScopeAccessor scopes,
    IAuditWriter audit, IdempotencyCompletion idempotency) : IFieldMaskingService
{
    public string? Mask(string? value, string strategy)
    {
        if (string.IsNullOrEmpty(value)) return value;
        return strategy switch
        {
            "last4" => value.Length <= 4 ? "••••" : "••••" + value[^4..],
            "email_partial" => value.IndexOf('@') is > 0 and var at ? value[0] + "***" + value[at..] : "••••••",
            _ => "••••••",
        };
    }

    public async Task<string?> ApplyAsync(string fieldKey, string? value, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(value)) return value;
        var merged = await GetEffectivePoliciesAsync(cancellationToken).ConfigureAwait(false);
        var rule = merged.FirstOrDefault(r => string.Equals(r.FieldKey, fieldKey, StringComparison.Ordinal));
        if (rule is null) return value;
        if (await permissions.HasAsync(new PermissionKey(rule.UnmaskPermissionKey), cancellationToken).ConfigureAwait(false))
            return value;
        return Mask(value, rule.MaskStrategy);
    }

    public Task<IReadOnlyList<FieldMaskingRule>> ListAsync(CancellationToken ct)
        => transactions.ReadAsync(async c =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(GovernancePermissions.FieldPolicyView, c).ConfigureAwait(false);
            return await GetEffectivePoliciesAsync(c).ConfigureAwait(false);
        }, ct);

    public Task<FieldMaskingRule> SaveAsync(SaveFieldMaskingCommand cmd, Guid currentSessionId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        if (cmd.MaskStrategy is not ("full" or "last4" or "email_partial"))
            throw new ErpException(PlatformErrors.InvalidField("maskStrategy", "iam.field_policy.invalid_strategy", "Chiến lược che phải là full, last4 hoặc email_partial (không được tắt che)."));
        if (string.IsNullOrWhiteSpace(cmd.Reason) || cmd.Reason.Trim().Length > 500)
            throw new ErpException(PlatformErrors.InvalidField("reason", "iam.input.invalid", "Lý do bắt buộc, tối đa 500 ký tự."));
        var baseline = GovernanceCatalogs.DefaultFieldPolicies.FirstOrDefault(x => x.FieldKey == cmd.FieldKey)
            ?? throw new ErpException(PlatformErrors.NotFound("field masking policy"));

        return transactions.ExecuteAsync(async ct =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(GovernancePermissions.FieldPolicyConfigure, ct).ConfigureAwait(false);
            if (idempotency.Replay is not null)
                return (await GetEffectivePoliciesAsync(ct).ConfigureAwait(false)).First(x => x.FieldKey == cmd.FieldKey);
            var current = (await GetEffectivePoliciesAsync(ct).ConfigureAwait(false)).First(x => x.FieldKey == cmd.FieldKey);
            if (current.Version != cmd.Version) throw new ErpException(PlatformErrors.VersionMismatch());
            if (current.MaskStrategy == "full" && cmd.MaskStrategy != "full")
                await stepUp.RequireStepUpAsync(currentSessionId, "iam.field_policy.weaken", ct).ConfigureAwait(false);
            var updated = baseline with { MaskStrategy = cmd.MaskStrategy, Version = current.Version + 1, Reason = cmd.Reason.Trim() };
            await store.UpsertFieldPolicyAsync(updated, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("iam.field_policy.changed", "iam.field_policy", Guid.Empty, "IAM-05", cmd.Reason.Trim(),
                Before: JsonSerializer.SerializeToElement(current), After: JsonSerializer.SerializeToElement(updated)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "iam.field_policy", null, updated.Version, null, null, null, null), ct).ConfigureAwait(false);
            return updated;
        }, cancellationToken);
    }

    private async Task<IReadOnlyList<FieldMaskingRule>> GetEffectivePoliciesAsync(CancellationToken ct)
    {
        var overrides = (await store.ListFieldPoliciesAsync(ct).ConfigureAwait(false)).ToDictionary(x => x.FieldKey, StringComparer.Ordinal);
        return GovernanceCatalogs.DefaultFieldPolicies.Select(d => overrides.TryGetValue(d.FieldKey, out var o) ? o : d).ToList();
    }

    private void RequireTenantScope() { if (scopes.Current.Kind != ScopeKind.Tenant || scopes.Current.Company is not null) throw new ErpException(PlatformErrors.Forbidden("iam.tenant_scope")); _ = scopes.Current.RequiredTenant; }
}
