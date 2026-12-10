using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Payables.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Payables.Application;

[Capability("AP-09")]
public sealed class ApAdvanceService(ITransactionRunner transactions, IApStore store,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<EmployeeAdvanceDto>> ListAdvancesAsync(Guid? empId, int limit, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(ApPermissions.AdvanceView, c).ConfigureAwait(false); return await store.ListAdvancesAsync(empId, Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<EmployeeAdvanceDto> CreateAdvanceAsync(Guid ledgerId, Guid empId, DateOnly advDate, DateOnly dueDate, string currency, string amountText, string purpose, CancellationToken cancellationToken)
    {
        if (ledgerId == Guid.Empty || empId == Guid.Empty || dueDate < advDate) throw Invalid("dueDate", "Invalid.");
        if (!DecimalText.TryParse(amountText, 8, 20, out var amt) || amt <= 0m) throw Invalid("amount", "> 0.");
        var p = string.IsNullOrWhiteSpace(purpose) || purpose.Trim().Length > 300 ? throw Invalid("purpose", "1..300.") : purpose.Trim();
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(ApPermissions.AdvanceCreate, ct).ConfigureAwait(false);
            if (await store.HasOverdueUnsettledAdvanceAsync(empId, advDate, ct).ConfigureAwait(false))
                throw new ErpException(new ErpError("ap.advance.overdue_exists", ErrorKind.Conflict, "Overdue advance exists (AP-09)."));
            var dto = new EmployeeAdvanceDto(ids.NewId(), ledgerId, empId, advDate, dueDate, currency.Trim().ToUpperInvariant(), DecimalText.Format(amt), "0", p, "draft", null, scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertAdvanceAsync(dto, amt, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("ap.advance.created", "ap.advance", dto.Id, "AP-09", p), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "ap.advance", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<EmployeeAdvanceDto> ApproveAdvanceAsync(Guid id, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(ApPermissions.AdvanceApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetAdvanceAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("advance"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.CreatedBy == actor || cur.EmployeeUserId == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Cannot self-approve advance."));
            var settled = DecimalText.TryParse(cur.SettledAmount, 8, 20, out var s) ? s : 0m;
            await store.UpdateAdvanceAsync(cur with { State = "approved", ApprovedBy = actor }, settled, ct).ConfigureAwait(false);
            var saved = await store.GetAdvanceAsync(id, ct).ConfigureAwait(false) ?? cur with { State = "approved", ApprovedBy = actor, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("ap.advance.approved", "ap.advance", id, "AP-09", "Approved"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "ap.advance", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("ap.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "ap.input.invalid", m));
}
