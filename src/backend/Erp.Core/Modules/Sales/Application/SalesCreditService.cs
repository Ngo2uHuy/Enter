using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Sales.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Sales.Application;

[Capability("SAL-04")]
public sealed class SalesCreditService(ITransactionRunner tx, ISalesStore store, IPermissionService perms,
    IExecutionScopeAccessor scopes, IClock clock, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idem)
{
    public Task<IReadOnlyList<CreditCheckDto>> ListAsync(int limit, CancellationToken ct)
        => tx.ReadAsync(async c => { SalUtil.RequireCompany(scopes); await perms.RequireAsync(SalesPermissions.CreditCheckView, c).ConfigureAwait(false); return await store.ListCreditChecksAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<CreditCheckDto> CheckAsync(Guid soId, string limitT, string exposureT, bool hasOverdue, CancellationToken ct0)
    {
        if (soId == Guid.Empty) throw SalUtil.Bad("salesOrderId", "Required.");
        if (!DecimalText.TryParse(limitT, 8, 20, out var lim) || lim < 0m || !DecimalText.TryParse(exposureT, 8, 20, out var exp) || exp < 0m) throw SalUtil.Bad("creditLimit", "Invalid.");
        return tx.ExecuteAsync(async ct =>
        {
            SalUtil.RequireCompany(scopes);
            await perms.RequireAsync(SalesPermissions.CreditCheckView, ct).ConfigureAwait(false);
            var so = await store.GetOrderAsync(soId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("sales order"));
            var amt = SalUtil.Dec(so.TotalAmount);
            var passed = SalesMath.EvaluateCreditPassed(lim, exp, amt, hasOverdue);
            var dto = new CreditCheckDto(ids.NewId(), soId, so.CustomerPartyId, DecimalText.Format(lim), DecimalText.Format(exp), DecimalText.Format(amt), hasOverdue, passed ? "passed" : "held", null, null, scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertCreditCheckAsync(dto, lim, exp, amt, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("sal.credit_check.evaluated", "sal.credit_check", dto.Id, "SAL-04", dto.Status), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(201, "sal.credit_check", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    public Task<CreditCheckDto> OverrideHoldAsync(Guid id, long ver, string reason, int validHours, CancellationToken ct0)
    {
        if (validHours is < 1 or > 168) throw SalUtil.Bad("validHours", "1..168.");
        var r = SalUtil.Txt(reason, "reason", 300);
        return tx.ExecuteAsync(async ct =>
        {
            SalUtil.RequireCompany(scopes);
            await perms.RequireAsync(SalesPermissions.CreditHoldOverride, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetCreditCheckAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("credit check"));
            if (cur.Version != ver) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status != "held") throw new ErpException(new ErpError("sal.credit.not_held", ErrorKind.Conflict, "Not held."));
            var so = await store.GetOrderAsync(cur.SalesOrderId, ct).ConfigureAwait(false);
            if (cur.CheckedBy == actor || so?.CreatedBy == actor) throw SalUtil.Sod("Override approver must differ from SO creator/checker (SAL-04).");
            var next = cur with { Status = "overridden", OverrideReason = r, OverrideExpiresAt = clock.UtcNow.AddHours(validHours), OverrideBy = actor };
            await store.UpdateCreditCheckAsync(next, ct).ConfigureAwait(false);
            var saved = await store.GetCreditCheckAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("sal.credit_hold.overridden", "sal.credit_check", id, "SAL-04", r), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(200, "sal.credit_check", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, ct0);
    }
}
