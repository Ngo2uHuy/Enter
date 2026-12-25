using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.EnterpriseGroup.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.EnterpriseGroup.Application;

public interface IEnterpriseGroupStore
{
    Task<IReadOnlyList<IcTransactionDto>> ListIcAsync(int limit, CancellationToken ct);
    Task<IcTransactionDto?> GetIcAsync(Guid id, CancellationToken ct);
    Task InsertIcAsync(IcTransactionDto dto, decimal dueTo, decimal dueFrom, CancellationToken ct);
    Task UpdateIcAsync(IcTransactionDto dto, CancellationToken ct);
    Task<IReadOnlyList<ConPackageDto>> ListPackagesAsync(int limit, CancellationToken ct);
    Task<ConPackageDto?> GetPackageAsync(Guid id, CancellationToken ct);
    Task InsertPackageAsync(ConPackageDto dto, decimal own, decimal cta, decimal dr, decimal cr, decimal nci, CancellationToken ct);
    Task UpdatePackageAsync(ConPackageDto dto, CancellationToken ct);
    Task<IReadOnlyList<EpmScenarioDto>> ListScenariosAsync(int limit, CancellationToken ct);
    Task<EpmScenarioDto?> GetScenarioAsync(Guid id, CancellationToken ct);
    Task InsertScenarioAsync(EpmScenarioDto dto, decimal rev, decimal ebitda, decimal capex, CancellationToken ct);
    Task UpdateScenarioAsync(EpmScenarioDto dto, CancellationToken ct);
    Task<IReadOnlyList<GrcRiskControlDto>> ListRiskControlsAsync(int limit, CancellationToken ct);
    Task<GrcRiskControlDto?> GetRiskControlAsync(Guid id, CancellationToken ct);
    Task InsertRiskControlAsync(GrcRiskControlDto dto, CancellationToken ct);
    Task UpdateRiskControlAsync(GrcRiskControlDto dto, CancellationToken ct);
}

[Capability("ICO-01"), Capability("ICO-02"), Capability("ICO-03"), Capability("ICO-04"), Capability("ICO-05"), Capability("ICO-06"), Capability("ICO-07")]
[Capability("CON-01"), Capability("CON-02"), Capability("CON-03"), Capability("CON-04"), Capability("CON-05"), Capability("CON-06"), Capability("CON-07"), Capability("CON-08")]
[Capability("EPM-01"), Capability("EPM-02"), Capability("EPM-03"), Capability("EPM-04"), Capability("EPM-05"), Capability("EPM-06"), Capability("EPM-07")]
[Capability("GRC-01"), Capability("GRC-02"), Capability("GRC-03"), Capability("GRC-04"), Capability("GRC-05"), Capability("GRC-06")]
public sealed class EnterpriseGroupService(
    ITransactionRunner transactions, IEnterpriseGroupStore store, IPermissionService permissions,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<IcTransactionDto>> ListIcAsync(int limit, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(EnterpriseGroupPermissions.IcoManage, ct).ConfigureAwait(false); return await store.ListIcAsync(Math.Clamp(limit, 1, 200), ct).ConfigureAwait(false); }, ct0);

    public Task<IcTransactionDto> CreateIcTransactionAsync(string icRefNo, string txKind, Guid counterpartyCompanyId, string currencyCode, string dueToAmount, string dueFromAmount, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(EnterpriseGroupPermissions.IcoManage, ct).ConfigureAwait(false);
            if (counterpartyCompanyId == scopes.Current.RequiredCompany.Value)
                throw new ErpException(new ErpError("ico.same_company", ErrorKind.Validation, "ICO-01 counterparty legal entity must differ from source company."));
            if (txKind is not ("mirrored_order" or "stock_transfer" or "service_recharge" or "netting_settlement")) throw Invalid("txKind", "Invalid kind.");
            var dt = NonNeg(dueToAmount, "dueToAmount");
            var df = NonNeg(dueFromAmount, "dueFromAmount");
            var dto = new IcTransactionDto(ids.NewId(), Text(icRefNo, "icRefNo", 64), txKind, counterpartyCompanyId, Currency(currencyCode), DecimalText.Format(dt), DecimalText.Format(df), "draft", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertIcAsync(dto, dt, df, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "ico.tx", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<IcTransactionDto> ApproveIcSettlementAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(EnterpriseGroupPermissions.IcoApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetIcAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("ic transaction"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "ICO-07 creator cannot self-approve netting settlement."));
            var next = cur with { Status = "settled", ApprovedBy = actor };
            await store.UpdateIcAsync(next, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "ico.tx", id, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    public Task<IReadOnlyList<ConPackageDto>> ListPackagesAsync(int limit, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireTenant(); await permissions.RequireAsync(EnterpriseGroupPermissions.ConManage, ct).ConfigureAwait(false); return await store.ListPackagesAsync(Math.Clamp(limit, 1, 200), ct).ConfigureAwait(false); }, ct0);

    public Task<ConPackageDto> SubmitConsolidationPackageAsync(string groupCode, string periodYm, Guid entityCompanyId, string ownershipPct, string localCurrency, string groupCurrency, string ctaAdjustment, string icElimDr, string icElimCr, string nciAmount, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireTenant();
            await permissions.RequireAsync(EnterpriseGroupPermissions.ConManage, ct).ConfigureAwait(false);
            var own = NonNeg(ownershipPct, "ownershipPct");
            if (own > 100m) throw Invalid("ownershipPct", "0..100.");
            var dr = NonNeg(icElimDr, "icElimDr");
            var cr = NonNeg(icElimCr, "icElimCr");
            if (dr != cr) throw new ErpException(new ErpError("con.elimination.unbalanced", ErrorKind.Validation, "CON-05/07 consolidation elimination journal must balance (Dr == Cr)."));
            var cta = Dec(ctaAdjustment, "ctaAdjustment");
            var nci = Dec(nciAmount, "nciAmount");
            var dto = new ConPackageDto(ids.NewId(), Text(groupCode, "groupCode", 64), Text(periodYm, "periodYm", 7), entityCompanyId, DecimalText.Format(own), Currency(localCurrency), Currency(groupCurrency), DecimalText.Format(cta), DecimalText.Format(dr), DecimalText.Format(cr), DecimalText.Format(nci), "eliminated", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertPackageAsync(dto, own, cta, dr, cr, nci, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "con.package", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<ConPackageDto> ApproveConsolidationPackageAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireTenant();
            await permissions.RequireAsync(EnterpriseGroupPermissions.ConApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetPackageAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("consolidation package"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "CON-07 preparer cannot self-approve consolidation package."));
            var next = cur with { Status = "approved", ApprovedBy = actor };
            await store.UpdatePackageAsync(next, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("con.package.approved", "con.package", id, "CON-07", cur.GroupCode), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "con.package", id, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    public Task<IReadOnlyList<EpmScenarioDto>> ListScenariosAsync(int limit, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(EnterpriseGroupPermissions.EpmManage, ct).ConfigureAwait(false); return await store.ListScenariosAsync(Math.Clamp(limit, 1, 200), ct).ConfigureAwait(false); }, ct0);

    public Task<EpmScenarioDto> CreateScenarioAsync(string scenarioCode, string planKind, int fiscalYear, string revenueTarget, string ebitdaTarget, string capexLimit, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(EnterpriseGroupPermissions.EpmManage, ct).ConfigureAwait(false);
            var rev = NonNeg(revenueTarget, "revenueTarget");
            var ebitda = Dec(ebitdaTarget, "ebitdaTarget");
            var capex = NonNeg(capexLimit, "capexLimit");
            var dto = new EpmScenarioDto(ids.NewId(), Text(scenarioCode, "scenarioCode", 64), Text(planKind, "planKind", 32), fiscalYear, DecimalText.Format(rev), DecimalText.Format(ebitda), DecimalText.Format(capex), "submitted", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertScenarioAsync(dto, rev, ebitda, capex, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "epm.scenario", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);

    public Task<EpmScenarioDto> LockScenarioAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(EnterpriseGroupPermissions.EpmLock, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetScenarioAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("epm scenario"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "EPM-05 submitter cannot self-lock scenario."));
            var next = cur with { Status = "locked", ApprovedBy = actor };
            await store.UpdateScenarioAsync(next, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "epm.scenario", id, cur.Version + 1, null, null, null, null), ct).ConfigureAwait(false);
            return next with { Version = cur.Version + 1 };
        }, ct0);

    public Task<IReadOnlyList<GrcRiskControlDto>> ListRiskControlsAsync(int limit, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct => { RequireCompany(); await permissions.RequireAsync(EnterpriseGroupPermissions.GrcManage, ct).ConfigureAwait(false); return await store.ListRiskControlsAsync(Math.Clamp(limit, 1, 200), ct).ConfigureAwait(false); }, ct0);

    public Task<GrcRiskControlDto> CreateRiskControlAsync(string recordKind, string code, string title, string severity, bool legalHoldActive, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(EnterpriseGroupPermissions.GrcManage, ct).ConfigureAwait(false);
            var dto = new GrcRiskControlDto(ids.NewId(), Text(recordKind, "recordKind", 32), Text(code, "code", 64), Text(title, "title", 200), Text(severity, "severity", 16), legalHoldActive, "open", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertRiskControlAsync(dto, ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "grc.risk_control", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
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
