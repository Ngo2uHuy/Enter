using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Workflow.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Reference;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Workflow.Application;

[Capability("WFL-02")]
public sealed class ApprovalPolicyAdministration(ITransactionRunner transactions, IWorkflowStore store, ICurrencyCatalog currencies,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<ApprovalPolicyDto>> ListAsync(string? documentType, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "1..100.");
        return transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(WorkflowPermissions.PolicyConfigure, c).ConfigureAwait(false); return await store.ListPoliciesAsync(documentType, limit, c).ConfigureAwait(false); }, ct);
    }

    public Task<ApprovalPolicyDto> ProposeAsync(ProposeApprovalPolicyCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var docType = Code(cmd.DocumentType, "documentType", 64);
        var cur = Code(cmd.CurrencyCode, "currencyCode", 10).ToUpperInvariant();
        if (!DecimalText.TryParse(cmd.N0Amount, 8, 20, out var n0) || n0 != 0m) throw new ErpException(PlatformErrors.InvalidField("n0Amount", "wfl.policy.n0_must_be_zero", "N0 must be 0."));
        if (!DecimalText.TryParse(cmd.N1Amount, 8, 20, out var n1) || n1 <= 0m) throw Invalid("n1Amount", "N1 > 0.");
        if (!DecimalText.TryParse(cmd.N2Amount, 8, 20, out var n2) || n2 < n1) throw Invalid("n2Amount", "N2 >= N1.");
        var l1 = Code(cmd.Level1RoleCode, "level1RoleCode", 32);
        var l2 = Code(cmd.Level2RoleCode, "level2RoleCode", 32);
        var l3 = Code(cmd.Level3RoleCode, "level3RoleCode", 32);
        var reason = string.IsNullOrWhiteSpace(cmd.Reason) || cmd.Reason.Trim().Length > 500 ? throw Invalid("reason", "1..500.") : cmd.Reason.Trim();
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(WorkflowPermissions.PolicyConfigure, ct).ConfigureAwait(false);
            if (await currencies.FindAsync(cur, ct).ConfigureAwait(false) is null) throw Invalid("currencyCode", "Unknown.");
            var rev = await store.GetLatestPolicyRevisionAsync(docType, ct).ConfigureAwait(false) + 1;
            var actor = scopes.Current.RequiredUser.Value;
            var sum = WorkflowMath.ComputePolicyChecksum(scopes.Current.RequiredTenant.Value, scopes.Current.RequiredCompany.Value, docType, rev, cur, n0, n1, n2, l1, l2, l3, cmd.RequireStepUpAboveN1);
            var dto = new ApprovalPolicyDto(ids.NewId(), docType, rev, cur, DecimalText.Format(n0), DecimalText.Format(n1), DecimalText.Format(n2), l1, l2, l3, cmd.RequireStepUpAboveN1, "pending_approval", actor, null, sum, reason, 1);
            await store.InsertPolicyAsync(dto, n0, n1, n2, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("wfl.policy.proposed", "wfl.policy", dto.Id, "WFL-02", reason, After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "wfl.policy", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<ApprovalPolicyDto> ApproveAsync(Guid policyId, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(WorkflowPermissions.PolicyConfigure, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetPolicyAsync(policyId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("approval policy"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status != "pending_approval") throw new ErpException(new ErpError("wfl.policy.invalid_state", ErrorKind.Conflict, "Not pending."));
            if (cur.ProposedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Independent approver required (SOD-12)."));
            await store.ActivatePolicyAsync(cur, actor, ct).ConfigureAwait(false);
            var saved = await store.GetPolicyAsync(policyId, ct).ConfigureAwait(false) ?? cur with { Status = "active", ApprovedBy = actor, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("wfl.policy.approved", "wfl.policy", saved.Id, "WFL-02", "Approve policy", Before: JsonSerializer.SerializeToElement(cur), After: JsonSerializer.SerializeToElement(saved)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "wfl.policy", saved.Id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("wfl.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static string Code(string? v, string f, int max) { var s = v?.Trim() ?? ""; if (s.Length < 1 || s.Length > max || !s.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.')) throw Invalid(f, "ASCII."); return s; }
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "wfl.input.invalid", m));
}
