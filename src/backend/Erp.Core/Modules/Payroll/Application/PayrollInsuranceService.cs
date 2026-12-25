using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Payroll.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Identity;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Payroll.Application;

public interface IPayrollStore
{
    Task<IReadOnlyList<InsurancePolicyParamDto>> ListPoliciesAsync(int limit, CancellationToken ct);
    Task<InsurancePolicyParamDto?> GetPolicyAsync(Guid id, CancellationToken ct);
    Task InsertPolicyAsync(InsurancePolicyParamDto p, decimal baseCap, decimal regionCap, decimal bhxhEmp, decimal bhxhEr, decimal bhytEmp, decimal bhytEr, decimal bhtnEmp, decimal bhtnEr, decimal kpcd, CancellationToken ct);
    Task UpdatePolicyAsync(InsurancePolicyParamDto p, CancellationToken ct);
    Task<IReadOnlyList<InsuranceDeclarationDto>> ListDeclarationsAsync(string? periodYm, int limit, CancellationToken ct);
    Task<InsuranceDeclarationDto?> GetDeclarationAsync(Guid id, CancellationToken ct);
    Task InsertDeclarationAsync(InsuranceDeclarationDto d, decimal salary, decimal bhxh, decimal bhyt, decimal bhtn, decimal kpcd, CancellationToken ct);
    Task UpdateDeclarationAsync(InsuranceDeclarationDto d, CancellationToken ct);
}

/// <summary>PAY-09 (D13): BHXH/BHYT/BHTN/KPCĐ theo tham số hiệu lực; không phụ thuộc payroll engine M; SOD-08 duyệt độc lập; xuất file cần step-up MFA.</summary>
[Capability("PAY-09")]
public sealed class PayrollInsuranceService(ITransactionRunner transactions, IPayrollStore store, IPermissionService permissions,
    IStepUpVerifier stepUp, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<InsurancePolicyParamDto>> ListPoliciesAsync(int limit, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(PayrollPermissions.InsuranceView, c).ConfigureAwait(false); return await store.ListPoliciesAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<InsurancePolicyParamDto> CreatePolicyAsync(string regimeCode, DateOnly effectiveFrom, DateOnly? effectiveTo,
        string baseCapT, string regionCapT, string bhxhEmpT, string bhxhErT, string bhytEmpT, string bhytErT, string bhtnEmpT, string bhtnErT, string kpcdT, string ruleVersion, CancellationToken ct0)
    {
        if (regimeCode is not ("TT99" or "TT133" or "TT58")) throw Invalid("regimeCode", "Invalid regime.");
        if (effectiveTo is not null && effectiveTo < effectiveFrom) throw Invalid("effectiveTo", "Must be >= effectiveFrom.");
        var baseCap = PosDec(baseCapT, "baseSalaryCap"); var regionCap = PosDec(regionCapT, "regionMinWageCap");
        var bhxhEmp = Rate(bhxhEmpT, "bhxhEmpRate"); var bhxhEr = Rate(bhxhErT, "bhxhErRate");
        var bhytEmp = Rate(bhytEmpT, "bhytEmpRate"); var bhytEr = Rate(bhytErT, "bhytErRate");
        var bhtnEmp = Rate(bhtnEmpT, "bhtnEmpRate"); var bhtnEr = Rate(bhtnErT, "bhtnErRate");
        var kpcd = Rate(kpcdT, "kpcdRate");
        var rv = Text(ruleVersion, "ruleVersion", 64);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(PayrollPermissions.InsuranceConfigure, ct).ConfigureAwait(false);
            var dto = new InsurancePolicyParamDto(ids.NewId(), regimeCode, effectiveFrom, effectiveTo,
                DecimalText.Format(baseCap), DecimalText.Format(regionCap), DecimalText.Format(bhxhEmp), DecimalText.Format(bhxhEr),
                DecimalText.Format(bhytEmp), DecimalText.Format(bhytEr), DecimalText.Format(bhtnEmp), DecimalText.Format(bhtnEr),
                DecimalText.Format(kpcd), rv, "draft", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertPolicyAsync(dto, baseCap, regionCap, bhxhEmp, bhxhEr, bhytEmp, bhytEr, bhtnEmp, bhtnEr, kpcd, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("pay.insurance_policy.created", "pay.insurance_policy", dto.Id, "PAY-09", rv), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "pay.insurance_policy", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    public Task<InsurancePolicyParamDto> ApprovePolicyAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(PayrollPermissions.InsuranceApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetPolicyAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("insurance policy"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Policy creator cannot self-approve (PAY-09)."));
            var next = cur with { Status = "approved", ApprovedBy = actor };
            await store.UpdatePolicyAsync(next, ct).ConfigureAwait(false);
            var saved = await store.GetPolicyAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("pay.insurance_policy.approved", "pay.insurance_policy", id, "PAY-09", cur.RuleVersion), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "pay.insurance_policy", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, ct0);

    public Task<IReadOnlyList<InsuranceDeclarationDto>> ListDeclarationsAsync(string? periodYm, int limit, CancellationToken ct)
        => transactions.ReadAsync(async c =>
        {
            RequireCompany();
            await permissions.RequireAsync(PayrollPermissions.InsuranceView, c).ConfigureAwait(false);
            var canSensitive = await permissions.HasAsync(PayrollPermissions.InsuranceSensitiveView, c).ConfigureAwait(false);
            var items = await store.ListDeclarationsAsync(periodYm, Math.Clamp(limit, 1, 100), c).ConfigureAwait(false);
            return canSensitive ? items : items.Select(d => d with { SalaryBasis = "***", MaskedNationalId = "***" }).ToArray();
        }, ct);

    public Task<InsuranceDeclarationDto> DeclareAsync(string periodYm, string declarationType, string employeeExternalRef, string maskedNationalId,
        string salaryBasisT, Guid policyParamId, string sourceBatchHash, CancellationToken ct0)
    {
        if (string.IsNullOrWhiteSpace(periodYm) || periodYm.Length != 7 || periodYm[4] != '-') throw Invalid("periodYm", "YYYY-MM.");
        if (declarationType is not ("increase" or "decrease" or "monthly")) throw Invalid("declarationType", "Invalid.");
        var empRef = Text(employeeExternalRef, "employeeExternalRef", 64);
        var natId = Text(maskedNationalId, "maskedNationalId", 32);
        var hash = Text(sourceBatchHash, "sourceBatchHash", 128);
        if (hash.Length < 16) throw Invalid("sourceBatchHash", "SHA-256 source batch hash required (D13).");
        if (!DecimalText.TryParse(salaryBasisT, 8, 20, out var salary) || salary < 0m) throw Invalid("salaryBasis", ">= 0.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(PayrollPermissions.InsuranceDeclare, ct).ConfigureAwait(false);
            var pol = await store.GetPolicyAsync(policyParamId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("insurance policy"));
            if (pol.Status != "approved") throw new ErpException(new ErpError("pay.policy.not_approved", ErrorKind.Conflict, "Approved effective policy is required (PAY-09)."));
            var (bhxh, bhyt, bhtn, kpcd) = InsuranceMath.ComputeContributions(
                salary, Dec(pol.BaseSalaryCap), Dec(pol.RegionMinWageCap),
                Dec(pol.BhxhEmpRate) + Dec(pol.BhxhErRate),
                Dec(pol.BhytEmpRate) + Dec(pol.BhytErRate),
                Dec(pol.BhtnEmpRate) + Dec(pol.BhtnErRate),
                Dec(pol.KpcdRate), 0);
            var dto = new InsuranceDeclarationDto(ids.NewId(), periodYm, declarationType, empRef, natId,
                DecimalText.Format(salary), DecimalText.Format(bhxh), DecimalText.Format(bhyt), DecimalText.Format(bhtn), DecimalText.Format(kpcd),
                "VND", pol.RuleVersion, hash, "draft", scopes.Current.RequiredUser.Value, null, null, null, 1);
            await store.InsertDeclarationAsync(dto, salary, bhxh, bhyt, bhtn, kpcd, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("pay.insurance.declared", "pay.insurance", dto.Id, "PAY-09", $"{periodYm}/{declarationType}"), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "pay.insurance", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    public Task<InsuranceDeclarationDto> ApproveDeclarationAsync(Guid id, long expectedVersion, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(PayrollPermissions.InsuranceApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetDeclarationAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("insurance declaration"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Declaration creator cannot self-approve (SOD-08)."));
            var next = cur with { Status = "approved", ApprovedBy = actor };
            await store.UpdateDeclarationAsync(next, ct).ConfigureAwait(false);
            var saved = await store.GetDeclarationAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("pay.insurance.approved", "pay.insurance", id, "PAY-09", cur.PeriodYm), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "pay.insurance", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, ct0);

    public Task<InsuranceDeclarationDto> ExportDeclarationAsync(Guid id, long expectedVersion, Guid sessionId, CancellationToken ct0)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(PayrollPermissions.InsuranceExport, ct).ConfigureAwait(false);
            await stepUp.RequireStepUpAsync(sessionId, PayrollPermissions.InsuranceExport.Value, ct).ConfigureAwait(false);
            var cur = await store.GetDeclarationAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("insurance declaration"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status != "approved") throw new ErpException(new ErpError("pay.declaration.not_approved", ErrorKind.Conflict, "Only approved declaration can be exported."));
            var next = cur with { Status = "exported", ExportedBy = scopes.Current.RequiredUser.Value };
            await store.UpdateDeclarationAsync(next, ct).ConfigureAwait(false);
            var saved = await store.GetDeclarationAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("pay.insurance.exported", "pay.insurance", id, "PAY-09", cur.PeriodYm), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "pay.insurance", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, ct0);

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("pay.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static decimal PosDec(string v, string f) => DecimalText.TryParse(v, 8, 20, out var d) && d > 0m ? d : throw Invalid(f, "> 0.");
    private static decimal Rate(string v, string f) => DecimalText.TryParse(v, 6, 2, out var d) && d is >= 0m and <= 1m ? d : throw Invalid(f, "0..1.");
    private static decimal Dec(string v) => DecimalText.TryParse(v, 8, 20, out var d) ? d : 0m;
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "pay.input.invalid", m));
}
