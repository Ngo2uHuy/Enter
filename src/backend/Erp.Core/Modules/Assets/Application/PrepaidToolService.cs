using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Assets.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Assets.Application;

[Capability("AST-09")]
public sealed class PrepaidToolService(ITransactionRunner transactions, IAssetStore store,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<PrepaidToolItemDto>> ListAsync(int limit, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(AssetPermissions.PrepaidView, c).ConfigureAwait(false); return await store.ListPrepaidItemsAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<PrepaidToolItemDto> CreateAsync(Guid ledgerId, string code, string name, string kind, Guid? custodianId, string? location, DateOnly startDate, string totalText, int periods, string currency, CancellationToken cancellationToken)
    {
        if (ledgerId == Guid.Empty || kind is not ("ccdc" or "prepaid_expense") || periods <= 0) throw Invalid("totalPeriods", "Invalid.");
        if (!DecimalText.TryParse(totalText, 8, 20, out var tot) || tot <= 0m) throw Invalid("totalAmount", "> 0.");
        var c = string.IsNullOrWhiteSpace(code) ? throw Invalid("code", "Required.") : code.Trim().ToUpperInvariant();
        var n = string.IsNullOrWhiteSpace(name) ? throw Invalid("name", "Required.") : name.Trim();
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(AssetPermissions.PrepaidCreate, ct).ConfigureAwait(false);
            var dto = new PrepaidToolItemDto(ids.NewId(), ledgerId, c, n, kind, custodianId, location?.Trim(), startDate, DecimalText.Format(tot), "0", periods, 0, currency.Trim().ToUpperInvariant(), "active", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertPrepaidItemAsync(dto, tot, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("ast.prepaid.created", "ast.prepaid", dto.Id, "AST-09", dto.Code), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "ast.prepaid", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<PrepaidToolItemDto> AllocatePeriodAsync(Guid id, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(AssetPermissions.PrepaidPost, ct).ConfigureAwait(false);
            var cur = await store.GetPrepaidItemAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("prepaid/ccdc item"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status != "active") throw new ErpException(new ErpError("ast.prepaid.not_active", ErrorKind.Conflict, "Not active."));
            var tot = DecimalText.TryParse(cur.TotalAmount, 8, 20, out var t) ? t : 0m;
            var alloc = DecimalText.TryParse(cur.AllocatedAmount, 8, 20, out var a) ? a : 0m;
            var step = AssetMath.ComputePrepaidAllocation(tot, alloc, cur.TotalPeriods, cur.AllocatedPeriods, 0);
            var nextAlloc = alloc + step;
            var nextPeriods = cur.AllocatedPeriods + 1;
            var nextStatus = nextPeriods >= cur.TotalPeriods ? "completed" : "active";
            await store.UpdatePrepaidItemAsync(cur with { AllocatedPeriods = nextPeriods, Status = nextStatus }, nextAlloc, ct).ConfigureAwait(false);
            var saved = await store.GetPrepaidItemAsync(id, ct).ConfigureAwait(false) ?? cur with { AllocatedAmount = DecimalText.Format(nextAlloc), AllocatedPeriods = nextPeriods, Status = nextStatus, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("ast.prepaid.allocated", "ast.prepaid", id, "AST-09", $"Period {nextPeriods}/{cur.TotalPeriods}: {DecimalText.Format(step)}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "ast.prepaid", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<PrepaidToolItemDto> TransitionCcdcAsync(Guid id, long expectedVersion, string targetStatus, CancellationToken cancellationToken)
    {
        if (targetStatus is not ("returned" or "written_off")) throw Invalid("status", "returned|written_off.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(targetStatus == "returned" ? AssetPermissions.CcdcReturn : AssetPermissions.CcdcWriteOff, ct).ConfigureAwait(false);
            var cur = await store.GetPrepaidItemAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("prepaid/ccdc item"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status != "active") throw new ErpException(new ErpError("ast.prepaid.not_active", ErrorKind.Conflict, "Only active CCDC can transition."));
            var alloc = DecimalText.TryParse(cur.AllocatedAmount, 8, 20, out var a) ? a : 0m;
            var next = cur with { Status = targetStatus };
            await store.UpdatePrepaidItemAsync(next, alloc, ct).ConfigureAwait(false);
            var saved = await store.GetPrepaidItemAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("ast.ccdc." + targetStatus, "ast.prepaid", id, "AST-09", cur.Code), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "ast.prepaid", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);
    }

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("ast.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "ast.input.invalid", m));
}
