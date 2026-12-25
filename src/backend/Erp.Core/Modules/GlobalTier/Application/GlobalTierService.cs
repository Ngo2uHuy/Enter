using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.GlobalTier.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.GlobalTier.Application;

public interface IGlobalTierStore
{
    Task<IReadOnlyList<DataResidencyPolicyDto>> ListResidencyAsync(int limit, CancellationToken ct);
    Task<DataResidencyPolicyDto?> GetActiveResidencyAsync(CancellationToken ct);
    Task InsertResidencyAsync(DataResidencyPolicyDto dto, Guid updatedBy, CancellationToken ct);
    Task<IReadOnlyList<GroupRestatementPackDto>> ListRestatementsAsync(int limit, CancellationToken ct);
    Task<GroupRestatementPackDto?> GetRestatementAsync(Guid id, CancellationToken ct);
    Task InsertRestatementAsync(GroupRestatementPackDto dto, decimal eqAdj, CancellationToken ct);
    Task UpdateRestatementAsync(GroupRestatementPackDto dto, CancellationToken ct);
    Task<IReadOnlyList<AiGovernancePolicyDto>> ListAiPoliciesAsync(int limit, CancellationToken ct);
    Task InsertAiPolicyAsync(AiGovernancePolicyDto dto, decimal budget, Guid updatedBy, CancellationToken ct);
    Task<IReadOnlyList<CrossCellEventDto>> ListCrossCellEventsAsync(int limit, CancellationToken ct);
    Task InsertCrossCellEventAsync(CrossCellEventDto dto, Guid createdBy, CancellationToken ct);
}

[Capability("FND-10"), Capability("IAM-10"), Capability("MDM-10"), Capability("WFL-08"), Capability("DOC-08"), Capability("WMS-08")]
[Capability("FIN-16"), Capability("CAS-10"), Capability("TAX-08"), Capability("PLN-08"), Capability("MFG-10"), Capability("QMS-08")]
[Capability("MNT-08"), Capability("HRM-10"), Capability("PAY-08"), Capability("SVC-08"), Capability("RET-08"), Capability("SCM-08")]
[Capability("ICO-08"), Capability("CON-09"), Capability("CON-10"), Capability("EPM-08"), Capability("GRC-07"), Capability("GRC-08")]
[Capability("INT-10"), Capability("BIA-08"), Capability("OPS-09"), Capability("OPS-10"), Capability("EXT-08")]
public sealed class GlobalTierService(
    ITransactionRunner transactions, IGlobalTierStore store, IPermissionService permissions,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<DataResidencyPolicyDto>> ListResidencyAsync(int limit, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireTenant(); await permissions.RequireAsync(GlobalTierPermissions.ResidencyManage, ct).ConfigureAwait(false); return await store.ListResidencyAsync(Math.Clamp(limit, 1, 100), ct).ConfigureAwait(false); }, ct0);

    public Task<DataResidencyPolicyDto> CreateResidencyPolicyAsync(string policyCode, string allowedRegions, string releaseRing, bool privilegedTicketRequired, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireTenant();
            await permissions.RequireAsync(GlobalTierPermissions.ResidencyManage, ct).ConfigureAwait(false);
            if (releaseRing is not ("canary" or "early" or "general" or "pinned")) throw Invalid("releaseRing", "canary|early|general|pinned.");
            var dto = new DataResidencyPolicyDto(ids.NewId(), Text(policyCode, "policyCode", 64), Text(allowedRegions, "allowedRegions", 256), releaseRing, privilegedTicketRequired, "active", 1);
            await store.InsertResidencyAsync(dto, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("global.residency.created", "global.residency", dto.Id, "FND-10", dto.AllowedRegions), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "global.residency", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<IReadOnlyList<GroupRestatementPackDto>> ListRestatementsAsync(int limit, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireTenant(); await permissions.RequireAsync(GlobalTierPermissions.RestatementManage, ct).ConfigureAwait(false); return await store.ListRestatementsAsync(Math.Clamp(limit, 1, 100), ct).ConfigureAwait(false); }, ct0);

    public Task<GroupRestatementPackDto> CreateRestatementPackAsync(string packCode, string periodYm, int restatementNo, string asPublishedHash, string? restatementReason, string equityAdjustment, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireTenant();
            await permissions.RequireAsync(GlobalTierPermissions.RestatementManage, ct).ConfigureAwait(false);
            if (restatementNo < 0) throw Invalid("restatementNo", ">= 0.");
            if (restatementNo > 0 && string.IsNullOrWhiteSpace(restatementReason))
                throw new ErpException(new ErpError("con.restatement.reason_required", ErrorKind.Validation, "CON-10 restatement requires an explicit audit reason."));
            var hash = Text(asPublishedHash, "asPublishedHash", 128);
            if (hash.Length < 16) throw Invalid("asPublishedHash", "Min 16 chars.");
            var eq = Dec(equityAdjustment, "equityAdjustment");
            var dto = new GroupRestatementPackDto(ids.NewId(), Text(packCode, "packCode", 64), Text(periodYm, "periodYm", 7), restatementNo, hash, restatementReason?.Trim(), DecimalText.Format(eq), "draft", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertRestatementAsync(dto, eq, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "global.restatement", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<GroupRestatementPackDto> ApproveAndLockRestatementAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireTenant();
            await permissions.RequireAsync(GlobalTierPermissions.RestatementApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetRestatementAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("restatement pack"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "CON-10/EPM-08 preparer cannot self-lock group pack."));
            var next = cur with { Status = "locked", ApprovedBy = actor };
            await store.UpdateRestatementAsync(next, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("global.restatement.locked", "global.restatement", id, "CON-10", cur.PackCode), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "global.restatement", id, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    public Task<IReadOnlyList<AiGovernancePolicyDto>> ListAiPoliciesAsync(int limit, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireTenant(); await permissions.RequireAsync(GlobalTierPermissions.AiGovernanceManage, ct).ConfigureAwait(false); return await store.ListAiPoliciesAsync(Math.Clamp(limit, 1, 100), ct).ConfigureAwait(false); }, ct0);

    public Task<AiGovernancePolicyDto> CreateAiPolicyAsync(string providerRegion, bool consentRequired, bool externalTransferAllowed, string monthlyBudgetVnd, bool killSwitchEnabled, string assessmentKind, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireTenant();
            await permissions.RequireAsync(GlobalTierPermissions.AiGovernanceManage, ct).ConfigureAwait(false);
            if (assessmentKind is not ("self_assessment" or "independent_certification")) throw Invalid("assessmentKind", "Invalid kind.");
            var reg = Text(providerRegion, "providerRegion", 64);
            var activeResidency = await store.GetActiveResidencyAsync(ct).ConfigureAwait(false);
            if (activeResidency is not null && !RegionAllowed(activeResidency.AllowedRegions, reg))
                throw new ErpException(new ErpError("global.residency.violation", ErrorKind.Forbidden, "EXT-08/FND-10 AI provider region violates tenant data residency policy."));
            var budget = NonNeg(monthlyBudgetVnd, "monthlyBudgetVnd");
            var dto = new AiGovernancePolicyDto(ids.NewId(), reg, consentRequired, externalTransferAllowed, DecimalText.Format(budget), killSwitchEnabled, assessmentKind, 1);
            await store.InsertAiPolicyAsync(dto, budget, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "global.ai_policy", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<CrossCellEventDto> RecordCrossCellEventAsync(string capabilityId, string correlationKey, long sequenceNo, string manifestHash, string targetRegion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(GlobalTierPermissions.CrossCellOperate, ct).ConfigureAwait(false);
            if (sequenceNo < 1) throw Invalid("sequenceNo", ">= 1.");
            var hash = Text(manifestHash, "manifestHash", 128);
            if (hash.Length < 16) throw Invalid("manifestHash", "Min 16 chars.");
            var reg = Text(targetRegion, "targetRegion", 64);
            var activeResidency = await store.GetActiveResidencyAsync(ct).ConfigureAwait(false);
            if (activeResidency is not null && !RegionAllowed(activeResidency.AllowedRegions, reg))
                throw new ErpException(new ErpError("global.residency.violation", ErrorKind.Forbidden, "FND-10/BIA-08 target region violates tenant data residency policy."));
            var dto = new CrossCellEventDto(ids.NewId(), Text(capabilityId, "capabilityId", 16), Text(correlationKey, "correlationKey", 128), sequenceNo, hash, reg, "reconciled", 1);
            await store.InsertCrossCellEventAsync(dto, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "global.cross_cell", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    private static bool RegionAllowed(string allowedCsv, string target)
        => allowedCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(r => string.Equals(r, target, StringComparison.OrdinalIgnoreCase));

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("global.company_scope")); _ = scopes.Current.RequiredTenant; }
    private void RequireTenant() { _ = scopes.Current.RequiredTenant; _ = scopes.Current.RequiredUser; }
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static decimal NonNeg(string v, string f) => DecimalText.TryParse(v, 8, 20, out var d) && d >= 0m ? d : throw Invalid(f, ">= 0.");
    private static decimal Dec(string v, string f) => DecimalText.TryParse(v, 8, 20, out var d) ? d : throw Invalid(f, "Invalid decimal.");
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "global.input.invalid", m));
}
