using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Erp.BuildingBlocks.Errors;

namespace Erp.Core.Platform.Identity;

public sealed record AuthPolicy(bool RequireMfaAdminFinance, bool RequireMfaAllUsers, int StepUpMaxAgeMinutes,
    int SessionIdleMinutes, int SessionAbsoluteHours, long PolicyVersion, long LastRevision, long Version)
{
    public static readonly AuthPolicy Default = new(true, false, 15, 30, 10, 0, 0, 1);
}

public sealed record AuthPolicyChange(Guid Id, long Revision, long BasePolicyVersion, bool RequireMfaAdminFinance,
    bool RequireMfaAllUsers, int StepUpMaxAgeMinutes, int SessionIdleMinutes, int SessionAbsoluteHours,
    bool RequiresApproval, string Status, Guid ProposedBy, Guid? ApprovedBy, string Checksum, string Reason);

public sealed record SaveAuthPolicy(long Version, bool RequireMfaAdminFinance, bool RequireMfaAllUsers,
    int StepUpMaxAgeMinutes, int SessionIdleMinutes, int SessionAbsoluteHours, string Reason);

public sealed record AuthPolicyResult(AuthPolicy Policy, AuthPolicyChange Change);

public interface IAuthPolicyStore
{
    Task<AuthPolicy> GetPolicyAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<AuthPolicyChange>> ListChangesAsync(long? beforeRevision, int limit, CancellationToken cancellationToken);
    Task<AuthPolicyChange?> GetChangeAsync(Guid id, CancellationToken cancellationToken);
    Task InsertChangeAsync(AuthPolicy current, AuthPolicyChange change, CancellationToken cancellationToken);
    Task ApplyChangeAsync(AuthPolicy current, AuthPolicyChange change, CancellationToken cancellationToken);
}

/// <summary>Kiểm tra chính sách MFA và step-up gần nhất trên phiên DB hiện hành (không tin claim cookie cũ).</summary>
public interface IStepUpVerifier
{
    Task<AuthPolicy> GetEffectivePolicyAsync(CancellationToken cancellationToken);
    Task RequireMfaAsync(Guid currentSessionId, CancellationToken cancellationToken);
    Task RequireStepUpAsync(Guid currentSessionId, string action, CancellationToken cancellationToken);
}

public static class AuthPolicyIntegrity
{
    public const int MinStepUpMinutes = 1;
    public const int MaxStepUpMinutes = 30;

    public static void Validate(SaveAuthPolicy command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (!command.RequireMfaAdminFinance)
            throw new ErpException(PlatformErrors.InvalidField("requireMfaAdminFinance", "iam.auth_policy.mfa_admin_required", "MFA bắt buộc cho vai trò quản trị và tài chính theo guardrail nền tảng."));
        if (command.StepUpMaxAgeMinutes is < MinStepUpMinutes or > MaxStepUpMinutes)
            throw new ErpException(PlatformErrors.InvalidField("stepUpMaxAgeMinutes", "iam.input.invalid", $"Thời hạn step-up từ {MinStepUpMinutes}..{MaxStepUpMinutes} phút."));
        try
        {
            new SessionLifetime(command.SessionIdleMinutes, command.SessionAbsoluteHours).Validate();
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new ErpException(PlatformErrors.InvalidField("sessionIdleMinutes", "iam.input.invalid", "Idle 5..240 phút, absolute 1..24 giờ và idle <= absolute."));
        }
        if (string.IsNullOrWhiteSpace(command.Reason) || command.Reason.Trim().Length > 500)
            throw new ErpException(PlatformErrors.InvalidField("reason", "iam.input.invalid", "Lý do bắt buộc, tối đa 500 ký tự."));
    }

    public static bool IsRelaxation(AuthPolicy current, SaveAuthPolicy next)
        => (current.RequireMfaAllUsers && !next.RequireMfaAllUsers)
            || next.StepUpMaxAgeMinutes > current.StepUpMaxAgeMinutes
            || next.SessionIdleMinutes > current.SessionIdleMinutes
            || next.SessionAbsoluteHours > current.SessionAbsoluteHours;

    public static string ChangeHash(Guid tenant, AuthPolicyChange change) => Convert.ToHexStringLower(SHA256.HashData(
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new object?[]
        {
            tenant, change.Id, change.Revision, change.BasePolicyVersion, change.RequireMfaAdminFinance,
            change.RequireMfaAllUsers, change.StepUpMaxAgeMinutes, change.SessionIdleMinutes,
            change.SessionAbsoluteHours, change.RequiresApproval, change.ProposedBy, change.Reason,
        }))));
}
