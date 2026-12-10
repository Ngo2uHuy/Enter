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

[Capability("IAM-06")]
public sealed class SodRuleAdministration(ITransactionRunner transactions, IGovernanceStore store,
    IIamAdministrationStore iam, IPermissionService permissions, IStepUpVerifier stepUp,
    IExecutionScopeAccessor scopes, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<SodRuleDefinition>> ListRulesAsync(CancellationToken ct)
        => transactions.ReadAsync(async c =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(GovernancePermissions.SodRuleView, c).ConfigureAwait(false);
            return await GetEffectiveRulesAsync(c).ConfigureAwait(false);
        }, ct);

    public Task<SodRuleDefinition> SaveRuleAsync(SaveSodRuleCommand cmd, Guid currentSessionId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        if (cmd.Enforcement is not ("block" or "warn")) throw new ErpException(PlatformErrors.InvalidField("enforcement", "iam.input.invalid", "Phải là block hoặc warn."));
        if (string.IsNullOrWhiteSpace(cmd.Reason) || cmd.Reason.Trim().Length > 500) throw new ErpException(PlatformErrors.InvalidField("reason", "iam.input.invalid", "Lý do bắt buộc, tối đa 500 ký tự."));
        var baseline = GovernanceCatalogs.BaselineSodRules.FirstOrDefault(r => r.RuleId == cmd.RuleId)
            ?? throw new ErpException(PlatformErrors.NotFound("SoD rule"));
        if (baseline.HardBlockLocked && (!cmd.Enabled || cmd.Enforcement != "block"))
            throw new ErpException(new ErpError("iam.sod.hard_block_immutable", ErrorKind.Forbidden, $"{cmd.RuleId} là kiểm soát cứng CC; không được tắt hoặc hạ mức."));
        return transactions.ExecuteAsync(async ct =>
        {
            RequireTenantScope();
            await iam.LockPolicyAsync(ct).ConfigureAwait(false);
            await permissions.RequireAsync(GovernancePermissions.SodRuleConfigure, ct).ConfigureAwait(false);
            if (idempotency.Replay is not null)
                return (await GetEffectiveRulesAsync(ct).ConfigureAwait(false)).First(r => r.RuleId == cmd.RuleId);
            await stepUp.RequireStepUpAsync(currentSessionId, "iam.sod_rule.configure", ct).ConfigureAwait(false);
            var current = (await GetEffectiveRulesAsync(ct).ConfigureAwait(false)).First(r => r.RuleId == cmd.RuleId);
            if (current.Version != cmd.Version) throw new ErpException(PlatformErrors.VersionMismatch());
            await store.UpsertSodOverrideAsync(cmd.RuleId, cmd.Enforcement, cmd.Enabled, current.Version, cmd.Reason.Trim(), ct).ConfigureAwait(false);
            var updated = (await GetEffectiveRulesAsync(ct).ConfigureAwait(false)).First(r => r.RuleId == cmd.RuleId);
            await audit.WriteAsync(new AuditEntry("iam.sod_rule.changed", "iam.sod_rule", Guid.Empty, "IAM-06", cmd.Reason.Trim(),
                Before: JsonSerializer.SerializeToElement(current), After: JsonSerializer.SerializeToElement(updated)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "iam.sod_rule", null, updated.Version, null, null, null, null), ct).ConfigureAwait(false);
            return updated;
        }, cancellationToken);
    }

    private async Task<IReadOnlyList<SodRuleDefinition>> GetEffectiveRulesAsync(CancellationToken ct)
    {
        var map = (await store.ListSodOverridesAsync(ct).ConfigureAwait(false)).ToDictionary(x => x.RuleId, StringComparer.Ordinal);
        return GovernanceCatalogs.BaselineSodRules.Select(r => map.TryGetValue(r.RuleId, out var o) ? r with { Enforcement = o.Enforcement, Enabled = o.Enabled, Version = o.Version } : r).ToList();
    }

    private void RequireTenantScope() { if (scopes.Current.Kind != ScopeKind.Tenant || scopes.Current.Company is not null) throw new ErpException(PlatformErrors.Forbidden("iam.tenant_scope")); _ = scopes.Current.RequiredTenant; }
}
