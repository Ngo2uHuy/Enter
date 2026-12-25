using Erp.Api.Http;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Payroll.Application;

namespace Erp.Api.Modules.Payroll;

public sealed record CreateInsurancePolicyRequest(string RegimeCode, DateOnly EffectiveFrom, DateOnly? EffectiveTo,
    string BaseSalaryCap, string RegionMinWageCap, string BhxhEmpRate, string BhxhErRate, string BhytEmpRate, string BhytErRate,
    string BhtnEmpRate, string BhtnErRate, string KpcdRate, string RuleVersion);
public sealed record DeclareInsuranceRequest(string PeriodYm, string DeclarationType, string EmployeeExternalRef, string MaskedNationalId,
    string SalaryBasis, Guid PolicyParamId, string SourceBatchHash);
public sealed record ExportInsuranceRequest(Guid SessionId);

[Capability("PAY-09")]
public static class PayrollEndpoints
{
    public static RouteGroupBuilder MapCompanyPayroll(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/payroll/insurance").WithTags("Payroll");
        g.MapGet("/policies", async (PayrollInsuranceService h, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListPoliciesAsync(limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListInsurancePolicies");
        g.MapPost("/policies", async (HttpContext http, PayrollInsuranceService h, CreateInsurancePolicyRequest b, CancellationToken ct) =>
        {
            var r = await h.CreatePolicyAsync(b.RegimeCode, b.EffectiveFrom, b.EffectiveTo, b.BaseSalaryCap, b.RegionMinWageCap,
                b.BhxhEmpRate, b.BhxhErRate, b.BhytEmpRate, b.BhytErRate, b.BhtnEmpRate, b.BhtnErRate, b.KpcdRate, b.RuleVersion, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("CreateInsurancePolicy").RequireIdempotency("pay.insurance.policy.create").WithEntityVersion();
        g.MapPost("/policies/{id:guid}/approve", async (HttpContext http, PayrollInsuranceService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApprovePolicyAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ApproveInsurancePolicy").RequireIdempotency("pay.insurance.policy.approve").WithEntityVersion(true);

        g.MapGet("/declarations", async (PayrollInsuranceService h, string? periodYm, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await h.ListDeclarationsAsync(periodYm, limit ?? 50, ct).ConfigureAwait(false) })).WithName("ListInsuranceDeclarations");
        g.MapPost("/declarations", async (HttpContext http, PayrollInsuranceService h, DeclareInsuranceRequest b, CancellationToken ct) =>
        {
            var r = await h.DeclareAsync(b.PeriodYm, b.DeclarationType, b.EmployeeExternalRef, b.MaskedNationalId, b.SalaryBasis, b.PolicyParamId, b.SourceBatchHash, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Created($"{http.Request.Path}/{r.Id:D}", r);
        }).WithName("DeclareInsurance").RequireIdempotency("pay.insurance.declare").WithEntityVersion();
        g.MapPost("/declarations/{id:guid}/approve", async (HttpContext http, PayrollInsuranceService h, Guid id, CancellationToken ct) =>
        {
            var r = await h.ApproveDeclarationAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ApproveInsuranceDeclaration").RequireIdempotency("pay.insurance.approve").WithEntityVersion(true);
        g.MapPost("/declarations/{id:guid}/export", async (HttpContext http, PayrollInsuranceService h, Guid id, ExportInsuranceRequest b, CancellationToken ct) =>
        {
            var r = await h.ExportDeclarationAsync(id, http.Request.RequireIfMatch(), b.SessionId, ct).ConfigureAwait(false);
            http.Response.SetETag(r.Version); return TypedResults.Ok(r);
        }).WithName("ExportInsuranceDeclaration").RequireIdempotency("pay.insurance.export").WithEntityVersion(true);
        return company;
    }
}
