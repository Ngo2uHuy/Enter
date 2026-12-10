using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;

namespace Erp.Core.Modules.Workflow.Contracts;

public sealed record ApprovalPolicyDto(Guid Id, string DocumentType, long Revision, string CurrencyCode,
    string N0Amount, string N1Amount, string N2Amount, string Level1RoleCode, string Level2RoleCode, string Level3RoleCode,
    bool RequireStepUpAboveN1, string Status, Guid ProposedBy, Guid? ApprovedBy, string Checksum, string Reason, long Version);

public sealed record ApprovalDelegationDto(Guid Id, Guid DelegatorUserId, Guid DelegateUserId, IReadOnlyList<string> DocumentTypes,
    string MaxAmount, string CurrencyCode, DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Status,
    string Reason, Guid? RevokedBy, DateTimeOffset? RevokedAt, long Version);

public sealed record ApprovalStepDto(Guid Id, Guid InstanceId, int LevelNo, string RequiredRoleCode, string State,
    Guid? ActorUserId, Guid? DelegatorUserId, Guid? DelegationId, string? DecisionReason, DateTimeOffset? DecidedAt);

public sealed record ApprovalInstanceDto(Guid Id, string DocumentType, Guid DocumentId, long DocumentVersion, string DocumentChecksum,
    string GrossAmount, string CurrencyCode, string ApprovalRate, string GrossAmountVnd, Guid? PolicyId, int RequiredLevels,
    int CurrentLevel, string State, Guid SubmittedBy, DateTimeOffset SubmittedAt, DateTimeOffset? CompletedAt, string? Reason,
    long Version, IReadOnlyList<ApprovalStepDto> Steps);

public static class WorkflowMath
{
    public const decimal DefaultN1Vnd = 50_000_000m;
    public const decimal DefaultN2Vnd = 500_000_000m;
    public const int DefaultDelegationDays = 7;
    public const int MaxDelegationDays = 30;

    /// <summary>Chuẩn hóa gross về VND theo approval-rate snapshot và xác định số cấp duyệt N0/N1/N2 (WFL-02, D1/D2).</summary>
    public static (decimal GrossVnd, int RequiredLevels) EvaluateThresholds(decimal grossAmount, decimal approvalRate, decimal n0, decimal n1, decimal n2)
    {
        if (n0 != 0m) throw new ErpException(PlatformErrors.InvalidField("n0Amount", "wfl.policy.n0_must_be_zero", "Ngưỡng tự duyệt N0 mặc định phải bằng 0 (D1)."));
        if (n1 <= 0m || n2 < n1) throw new ErpException(PlatformErrors.InvalidField("n1Amount", "wfl.policy.invalid_thresholds", "Phải thỏa 0 < N1 <= N2."));
        if (approvalRate <= 0m) throw new ErpException(PlatformErrors.InvalidField("approvalRate", "wfl.input.invalid", "Tỷ giá phê duyệt phải dương."));
        var absGross = Math.Abs(grossAmount);
        var vnd = RoundingPolicy.Default.Round(RoundingPolicy.Multiply(absGross, approvalRate, "grossAmount"), 0);
        var levels = vnd <= n1 ? 1 : (vnd <= n2 ? 2 : 3);
        return (vnd, levels);
    }

    public static string ComputePolicyChecksum(Guid tenantId, Guid companyId, string docType, long rev, string currency,
        decimal n0, decimal n1, decimal n2, string l1, string l2, string l3, bool stepUp)
        => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new object[]
        {
            tenantId, companyId, docType, rev, currency,
            DecimalText.Format(n0), DecimalText.Format(n1), DecimalText.Format(n2), l1, l2, l3, stepUp,
        }))));
}
