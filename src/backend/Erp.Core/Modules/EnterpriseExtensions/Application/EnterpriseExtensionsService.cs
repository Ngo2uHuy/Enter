using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.EnterpriseExtensions.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.EnterpriseExtensions.Application;

public interface IEnterpriseExtensionsStore
{
    Task<IReadOnlyList<TenantCellPlacementDto>> ListPlacementsAsync(int limit, CancellationToken ct);
    Task<TenantCellPlacementDto?> GetPlacementAsync(Guid id, CancellationToken ct);
    Task InsertPlacementAsync(TenantCellPlacementDto dto, Guid updatedBy, CancellationToken ct);
    Task UpdatePlacementAsync(TenantCellPlacementDto dto, Guid updatedBy, CancellationToken ct);
    Task<BreakGlassGrantDto?> GetBreakGlassAsync(Guid id, CancellationToken ct);
    Task InsertBreakGlassAsync(BreakGlassGrantDto dto, CancellationToken ct);
    Task UpdateBreakGlassAsync(BreakGlassGrantDto dto, CancellationToken ct);
    Task<IReadOnlyList<EnterpriseLedgerItemDto>> ListLedgerItemsAsync(int limit, CancellationToken ct);
    Task<EnterpriseLedgerItemDto?> GetLedgerItemAsync(Guid id, CancellationToken ct);
    Task InsertLedgerItemAsync(EnterpriseLedgerItemDto dto, decimal principal, decimal adj, CancellationToken ct);
    Task UpdateLedgerItemAsync(EnterpriseLedgerItemDto dto, CancellationToken ct);
}

[Capability("FND-08"), Capability("FND-09"), Capability("IAM-06"), Capability("IAM-07"), Capability("IAM-08"), Capability("IAM-09"), Capability("MDM-09")]
[Capability("WFL-06"), Capability("WFL-07"), Capability("DOC-07"), Capability("CRM-08"), Capability("SAL-09"), Capability("SAL-10"), Capability("PUR-10")]
[Capability("INV-11"), Capability("INV-12"), Capability("WMS-07"), Capability("FIN-13"), Capability("FIN-14"), Capability("FIN-15")]
[Capability("AR-08"), Capability("AP-08"), Capability("CAS-08"), Capability("CAS-09"), Capability("TAX-07"), Capability("TAX-13"), Capability("AST-07"), Capability("AST-08")]
[Capability("BUD-07"), Capability("BUD-08"), Capability("CST-07"), Capability("CST-08"), Capability("PLN-06"), Capability("PLN-07"), Capability("MFG-08"), Capability("MFG-09")]
[Capability("QMS-05"), Capability("QMS-06"), Capability("QMS-07"), Capability("MNT-06"), Capability("MNT-07"), Capability("HRM-08"), Capability("HRM-09"), Capability("PAY-07")]
[Capability("PRJ-06"), Capability("PRJ-07"), Capability("PRJ-08"), Capability("SVC-07"), Capability("RET-06"), Capability("RET-07"), Capability("SCM-05"), Capability("SCM-06"), Capability("SCM-07")]
[Capability("INT-06"), Capability("INT-07"), Capability("INT-08"), Capability("INT-09"), Capability("BIA-05"), Capability("BIA-06"), Capability("BIA-07")]
[Capability("OPS-06"), Capability("OPS-07"), Capability("EXT-03"), Capability("EXT-04"), Capability("EXT-06"), Capability("EXT-07"), Capability("CFG-14"), Capability("WEB-11")]
public sealed class EnterpriseExtensionsService(
    ITransactionRunner transactions, IEnterpriseExtensionsStore store, IPermissionService permissions,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public const int MinVnAccountingRetentionMonths = 120; // Luật Kế toán / NĐ174/2016 baseline (10 years)

    public Task<IReadOnlyList<TenantCellPlacementDto>> ListPlacementsAsync(int limit, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireTenant(); await permissions.RequireAsync(EnterpriseExtPermissions.CellPlacementManage, ct).ConfigureAwait(false); return await store.ListPlacementsAsync(Math.Clamp(limit, 1, 200), ct).ConfigureAwait(false); }, ct0);

    public Task<TenantCellPlacementDto> RegisterPlacementAsync(string cellCode, string regionCode, int retentionMonths, bool legalHoldActive, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireTenant();
            await permissions.RequireAsync(EnterpriseExtPermissions.CellPlacementManage, ct).ConfigureAwait(false);
            if (retentionMonths < MinVnAccountingRetentionMonths)
                throw new ErpException(new ErpError("doc.retention.below_statutory_min", ErrorKind.Validation, "DOC-07 VN accounting retention cannot be shorter than 120 months (10 years)."));
            var dto = new TenantCellPlacementDto(ids.NewId(), Text(cellCode, "cellCode", 64), Text(regionCode, "regionCode", 32), 1, retentionMonths, legalHoldActive, "active", 1);
            await store.InsertPlacementAsync(dto, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "ent.placement", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<TenantCellPlacementDto> TransitionPlacementAsync(Guid id, long expectedVersion, long expectedRoutingVersion, string targetStatus, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireTenant();
            await permissions.RequireAsync(EnterpriseExtPermissions.CellPlacementManage, ct).ConfigureAwait(false);
            var cur = await store.GetPlacementAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("cell placement"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (expectedRoutingVersion != cur.RoutingVersion)
                throw new ErpException(new ErpError("fnd.routing.stale_version", ErrorKind.Conflict, "FND-08 blocks write from stale cell routing version."));
            if (targetStatus == "offboarding" && cur.LegalHoldActive)
                throw new ErpException(new ErpError("fnd.offboard.legal_hold_active", ErrorKind.Conflict, "FND-09 blocks offboarding/deletion while legal hold is active."));
            var next = cur with { RoutingVersion = cur.RoutingVersion + 1, Status = targetStatus };
            await store.UpdatePlacementAsync(next, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "ent.placement", id, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    public Task<BreakGlassGrantDto> RequestBreakGlassAsync(Guid granteeUserId, string permissionKey, string reason, int durationMinutes, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(EnterpriseExtPermissions.BreakGlassRequest, ct).ConfigureAwait(false);
            if (durationMinutes is < 1 or > 240) throw Invalid("durationMinutes", "1..240.");
            var rsn = Text(reason, "reason", 500);
            if (rsn.Length < 5) throw Invalid("reason", "Min 5 chars.");
            var dto = new BreakGlassGrantDto(ids.NewId(), granteeUserId, Text(permissionKey, "permissionKey", 128), rsn, durationMinutes, "requested", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertBreakGlassAsync(dto, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "ent.break_glass", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<BreakGlassGrantDto> ApproveBreakGlassAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(EnterpriseExtPermissions.BreakGlassApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetBreakGlassAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("break-glass grant"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.RequestedBy == actor || cur.GranteeUserId == actor)
                throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "IAM-09 requester/grantee cannot self-approve break-glass."));
            var next = cur with { Status = "active", ApprovedBy = actor };
            await store.UpdateBreakGlassAsync(next, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("iam.break_glass.approved", "ent.break_glass", id, "IAM-09", cur.PermissionKey), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "ent.break_glass", id, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    public Task<IReadOnlyList<EnterpriseLedgerItemDto>> ListLedgerItemsAsync(int limit, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(EnterpriseExtPermissions.EnterpriseLedgerManage, ct).ConfigureAwait(false); return await store.ListLedgerItemsAsync(Math.Clamp(limit, 1, 200), ct).ConfigureAwait(false); }, ct0);

    public Task<EnterpriseLedgerItemDto> CreateLedgerItemAsync(string capabilityId, string domainKind, string referenceNo, string currencyCode, string principalAmount, string adjustmentAmount, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(EnterpriseExtPermissions.EnterpriseLedgerManage, ct).ConfigureAwait(false);
            var p = NonNeg(principalAmount, "principalAmount");
            var a = Dec(adjustmentAmount, "adjustmentAmount");
            // TAX-13 ND255/2026 stays fail-closed pending legal binding sign-off
            var status = domainKind == "transfer_pricing" ? "pending_legal_binding" : "draft";
            var dto = new EnterpriseLedgerItemDto(ids.NewId(), Text(capabilityId, "capabilityId", 16), Text(domainKind, "domainKind", 32), Text(referenceNo, "referenceNo", 64), Currency(currencyCode), DecimalText.Format(p), DecimalText.Format(a), status, scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertLedgerItemAsync(dto, p, a, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "ent.ledger_item", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("ent.company_scope")); _ = scopes.Current.RequiredTenant; }
    private void RequireTenant() { _ = scopes.Current.RequiredTenant; _ = scopes.Current.RequiredUser; }
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static string Currency(string? v) => v is not null && v.Trim().Length == 3 ? v.Trim().ToUpperInvariant() : throw Invalid("currencyCode", "ISO 3.");
    private static decimal NonNeg(string v, string f) => DecimalText.TryParse(v, 8, 20, out var d) && d >= 0m ? d : throw Invalid(f, ">= 0.");
    private static decimal Dec(string v, string f) => DecimalText.TryParse(v, 8, 20, out var d) ? d : throw Invalid(f, "Invalid decimal.");
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "ent.input.invalid", m));
}
