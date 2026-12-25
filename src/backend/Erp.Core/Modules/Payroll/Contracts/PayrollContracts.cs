using Erp.BuildingBlocks.Numerics;
using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.Payroll.Contracts;

public sealed record InsurancePolicyParamDto(Guid Id, string RegimeCode, DateOnly EffectiveFrom, DateOnly? EffectiveTo,
    string BaseSalaryCap, string RegionMinWageCap, string BhxhEmpRate, string BhxhErRate, string BhytEmpRate, string BhytErRate,
    string BhtnEmpRate, string BhtnErRate, string KpcdRate, string RuleVersion, string Status, Guid CreatedBy, Guid? ApprovedBy, long Version);

public sealed record InsuranceDeclarationDto(Guid Id, string PeriodYm, string DeclarationType, string EmployeeExternalRef,
    string MaskedNationalId, string SalaryBasis, string BhxhAmount, string BhytAmount, string BhtnAmount, string KpcdAmount,
    string CurrencyCode, string PolicyRevision, string SourceBatchHash, string Status, Guid CreatedBy, Guid? ApprovedBy, Guid? ExportedBy, Guid? JournalId, long Version);

public static class PayrollPermissions
{
    public static readonly PermissionKey InsuranceView = new("pay.insurance.view");
    public static readonly PermissionKey InsuranceSensitiveView = new("pay.insurance.sensitive.view");
    public static readonly PermissionKey InsuranceDeclare = new("pay.insurance.declare");
    public static readonly PermissionKey InsuranceApprove = new("pay.insurance.approve");
    public static readonly PermissionKey InsuranceExport = new("pay.insurance.export");
    public static readonly PermissionKey InsuranceConfigure = new("pay.insurance.configure");
}

public sealed class PayrollPermissionModule : IPermissionModule
{
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(PayrollPermissions.InsuranceView, "PAY-09", "Xem hồ sơ bảo hiểm xã hội/y tế/thất nghiệp (che PII)", false),
        new(PayrollPermissions.InsuranceSensitiveView, "PAY-09", "Xem chi tiết lương đóng BHXH và PII", true),
        new(PayrollPermissions.InsuranceDeclare, "PAY-09", "Khai báo tăng/giảm/tháng BHXH từ nguồn đã duyệt (D13)", false),
        new(PayrollPermissions.InsuranceApprove, "PAY-09", "Duyệt độc lập hồ sơ BHXH (SOD-08)", true),
        new(PayrollPermissions.InsuranceExport, "PAY-09", "Xuất file BHXH (yêu cầu step-up MFA)", true),
        new(PayrollPermissions.InsuranceConfigure, "PAY-09", "Cấu hình tham số trần/tỷ lệ BHXH theo hiệu lực", true),
    ];
    public IEnumerable<SodRule> SodRules => [];
}

/// <summary>PAY-09: tính mức đóng theo tham số hiệu lực (không hardcode mức trần hoặc tỷ lệ).</summary>
public static class InsuranceMath
{
    public static (decimal Bhxh, decimal Bhyt, decimal Bhtn, decimal Kpcd) ComputeContributions(
        decimal salaryBasis, decimal baseSalaryCap, decimal regionMinWageCap,
        decimal bhxhTotalRate, decimal bhytTotalRate, decimal bhtnTotalRate, decimal kpcdRate, int minorScale = 0)
    {
        var bhxhBase = Math.Min(salaryBasis, baseSalaryCap);
        var bhtnBase = Math.Min(salaryBasis, regionMinWageCap);
        var bhxh = RoundingPolicy.Default.Round(RoundingPolicy.Multiply(bhxhBase, bhxhTotalRate, "bhxhRate"), minorScale);
        var bhyt = RoundingPolicy.Default.Round(RoundingPolicy.Multiply(bhxhBase, bhytTotalRate, "bhytRate"), minorScale);
        var bhtn = RoundingPolicy.Default.Round(RoundingPolicy.Multiply(bhtnBase, bhtnTotalRate, "bhtnRate"), minorScale);
        var kpcd = RoundingPolicy.Default.Round(RoundingPolicy.Multiply(bhxhBase, kpcdRate, "kpcdRate"), minorScale);
        return (bhxh, bhyt, bhtn, kpcd);
    }
}
