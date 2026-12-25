using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.ProjectServiceRetail.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.ProjectServiceRetail.Application;

public interface IProjectServiceRetailStore
{
    Task<IReadOnlyList<ProjectHeaderDto>> ListProjectsAsync(int limit, CancellationToken ct);
    Task<ProjectHeaderDto?> GetProjectAsync(Guid id, CancellationToken ct);
    Task InsertProjectAsync(ProjectHeaderDto dto, decimal budget, decimal retention, CancellationToken ct);
    Task UpdateProjectAsync(ProjectHeaderDto dto, decimal actualCost, decimal billed, CancellationToken ct);
    Task<IReadOnlyList<ServiceTicketDto>> ListTicketsAsync(int limit, CancellationToken ct);
    Task InsertTicketAsync(ServiceTicketDto dto, decimal billable, Guid createdBy, CancellationToken ct);
    Task<IReadOnlyList<PosShiftDto>> ListShiftsAsync(int limit, CancellationToken ct);
    Task<bool> HasOpenShiftAsync(string storeCode, string registerCode, CancellationToken ct);
    Task<PosShiftDto?> GetShiftAsync(Guid id, CancellationToken ct);
    Task InsertShiftAsync(PosShiftDto dto, decimal openingFloat, CancellationToken ct);
    Task UpdateShiftAsync(PosShiftDto dto, decimal expected, decimal? counted, decimal variance, CancellationToken ct);
    Task<PosSaleDto?> GetSaleAsync(Guid id, CancellationToken ct);
    Task<PosSaleDto?> FindSaleByOfflineKeyAsync(string offlineSyncKey, CancellationToken ct);
    Task InsertSaleAsync(PosSaleDto dto, decimal amountDue, decimal tenderTotal, Guid createdBy, CancellationToken ct);
    Task UpdateSaleRefundAsync(PosSaleDto dto, decimal refunded, CancellationToken ct);
}

[Capability("PRJ-01"), Capability("PRJ-02"), Capability("PRJ-03"), Capability("PRJ-04"), Capability("PRJ-05")]
[Capability("SVC-01"), Capability("SVC-02"), Capability("SVC-03"), Capability("SVC-04"), Capability("SVC-05"), Capability("SVC-06")]
[Capability("RET-01"), Capability("RET-02"), Capability("RET-03"), Capability("RET-04"), Capability("RET-05")]
public sealed class ProjectServiceRetailService(
    ITransactionRunner transactions, IProjectServiceRetailStore store, IPermissionService permissions,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<ProjectHeaderDto>> ListProjectsAsync(int limit, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(ProjectServiceRetailPermissions.ProjectManage, ct).ConfigureAwait(false); return await store.ListProjectsAsync(Math.Clamp(limit, 1, 200), ct).ConfigureAwait(false); }, ct0);

    public Task<ProjectHeaderDto> CreateProjectAsync(string projectCode, string name, string billingModel, string baselineBudget, string retentionPercent, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(ProjectServiceRetailPermissions.ProjectManage, ct).ConfigureAwait(false);
            if (billingModel is not ("tm" or "fixed_price" or "milestone")) throw Invalid("billingModel", "tm|fixed_price|milestone.");
            var bud = NonNeg(baselineBudget, "baselineBudget");
            var ret = NonNeg(retentionPercent, "retentionPercent");
            if (ret > 100m) throw Invalid("retentionPercent", "0..100.");
            var dto = new ProjectHeaderDto(ids.NewId(), Text(projectCode, "projectCode", 64), Text(name, "name", 200), billingModel, DecimalText.Format(bud), "0", "0", DecimalText.Format(ret), "draft", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertProjectAsync(dto, bud, ret, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "prj.project", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<ProjectHeaderDto> ApproveProjectBaselineAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(ProjectServiceRetailPermissions.ProjectApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetProjectAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("project"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "PRJ-02 project creator cannot self-approve baseline."));
            var next = cur with { Status = "active", ApprovedBy = actor };
            await store.UpdateProjectAsync(next, NonNeg(cur.ActualCost, "c"), NonNeg(cur.BilledAmount, "b"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "prj.project", id, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    public Task<IReadOnlyList<ServiceTicketDto>> ListTicketsAsync(int limit, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(ProjectServiceRetailPermissions.ServiceManage, ct).ConfigureAwait(false); return await store.ListTicketsAsync(Math.Clamp(limit, 1, 200), ct).ConfigureAwait(false); }, ct0);

    public Task<ServiceTicketDto> CreateTicketAsync(string ticketNo, string installedAssetCode, string entitlementKind, string severity, int slaMinutes, string billableAmount, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(ProjectServiceRetailPermissions.ServiceManage, ct).ConfigureAwait(false);
            if (entitlementKind is not ("warranty" or "contract" or "billable")) throw Invalid("entitlementKind", "warranty|contract|billable.");
            if (severity is not ("p1" or "p2" or "p3" or "p4")) throw Invalid("severity", "p1..p4.");
            if (slaMinutes <= 0) throw Invalid("slaMinutes", "> 0.");
            var amt = NonNeg(billableAmount, "billableAmount");
            if (entitlementKind == "warranty" && amt > 0m) throw new ErpException(new ErpError("svc.warranty.non_zero_billable", ErrorKind.Validation, "SVC-01/06 warranty ticket cannot bill customer directly."));
            var dto = new ServiceTicketDto(ids.NewId(), Text(ticketNo, "ticketNo", 64), Text(installedAssetCode, "installedAssetCode", 64), entitlementKind, severity, slaMinutes, null, DecimalText.Format(amt), "open", 1);
            await store.InsertTicketAsync(dto, amt, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "svc.ticket", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<IReadOnlyList<PosShiftDto>> ListShiftsAsync(int limit, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(ProjectServiceRetailPermissions.RetailOperate, ct).ConfigureAwait(false); return await store.ListShiftsAsync(Math.Clamp(limit, 1, 200), ct).ConfigureAwait(false); }, ct0);

    public Task<PosShiftDto> OpenShiftAsync(string storeCode, string registerCode, string shiftNo, string openingFloat, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(ProjectServiceRetailPermissions.RetailOperate, ct).ConfigureAwait(false);
            var sc = Text(storeCode, "storeCode", 32);
            var rc = Text(registerCode, "registerCode", 32);
            if (await store.HasOpenShiftAsync(sc, rc, ct).ConfigureAwait(false))
                throw new ErpException(new ErpError("ret.shift.already_open", ErrorKind.Conflict, "RET-01 register already has an open shift."));
            var flt = NonNeg(openingFloat, "openingFloat");
            var dto = new PosShiftDto(ids.NewId(), sc, rc, Text(shiftNo, "shiftNo", 64), scopes.Current.RequiredUser.Value, DecimalText.Format(flt), DecimalText.Format(flt), null, "0", "open", null, 1);
            await store.InsertShiftAsync(dto, flt, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "ret.shift", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<PosSaleDto> RecordPosSaleAsync(Guid shiftId, string receiptNo, string? offlineSyncKey, string amountDue, string tenderTotal, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(ProjectServiceRetailPermissions.RetailOperate, ct).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(offlineSyncKey))
            {
                var existing = await store.FindSaleByOfflineKeyAsync(offlineSyncKey.Trim(), ct).ConfigureAwait(false);
                if (existing is not null) return existing;
            }
            var due = NonNeg(amountDue, "amountDue");
            var tender = NonNeg(tenderTotal, "tenderTotal");
            if (tender != due) throw new ErpException(new ErpError("ret.sale.tender_mismatch", ErrorKind.Validation, "RET-02 tender total must equal amount due."));
            var dto = new PosSaleDto(ids.NewId(), shiftId, Text(receiptNo, "receiptNo", 64), offlineSyncKey?.Trim(), DecimalText.Format(due), DecimalText.Format(tender), "0", "completed", 1);
            await store.InsertSaleAsync(dto, due, tender, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "ret.sale", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<PosSaleDto> RefundPosSaleAsync(Guid saleId, long expectedVersion, string refundAmount, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(ProjectServiceRetailPermissions.RetailOperate, ct).ConfigureAwait(false);
            var cur = await store.GetSaleAsync(saleId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("pos sale"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            var due = NonNeg(cur.AmountDue, "due");
            var nextRefund = NonNeg(cur.RefundedAmount, "refunded") + Pos(refundAmount, "refundAmount");
            if (nextRefund > due) throw new ErpException(new ErpError("ret.refund.exceeds_remaining", ErrorKind.Conflict, "RET-03 refund cannot exceed remaining sale amount."));
            var next = cur with { RefundedAmount = DecimalText.Format(nextRefund), Status = nextRefund == due ? "refunded" : "partially_refunded" };
            await store.UpdateSaleRefundAsync(next, nextRefund, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "ret.sale", saleId, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    public Task<PosShiftDto> ReconcileShiftAsync(Guid shiftId, long expectedVersion, string countedCash, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(ProjectServiceRetailPermissions.RetailReconcileApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetShiftAsync(shiftId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("pos shift"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.CashierUserId == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "RET-04 cashier cannot self-approve drawer reconciliation."));
            var expected = NonNeg(cur.ExpectedCash, "expectedCash");
            var counted = NonNeg(countedCash, "countedCash");
            var variance = counted - expected;
            var next = cur with { CountedCash = DecimalText.Format(counted), VarianceAmount = DecimalText.Format(variance), Status = "reconciled", ApprovedBy = actor };
            await store.UpdateShiftAsync(next, expected, counted, variance, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("ret.shift.reconciled", "ret.shift", shiftId, "RET-04", cur.ShiftNo), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "ret.shift", shiftId, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("ret.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static decimal Pos(string v, string f) => DecimalText.TryParse(v, 8, 20, out var d) && d > 0m ? d : throw Invalid(f, "> 0.");
    private static decimal NonNeg(string v, string f) => DecimalText.TryParse(v, 8, 20, out var d) && d >= 0m ? d : throw Invalid(f, ">= 0.");
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "ret.input.invalid", m));
}
