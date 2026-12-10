using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Erp.BuildingBlocks.Errors;

namespace Erp.Core.Platform.Identity;

public static class InvitationIntegrity
{
    public const int DefaultExpiryHours = 72;
    public const int MinExpiryHours = 1;
    public const int MaxExpiryHours = 168;

    public static string NormalizeEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new ErpException(PlatformErrors.InvalidField("recipientEmail", "iam.input.invalid", "Email người nhận bắt buộc."));
        var value = email.Trim().ToLowerInvariant();
        var at = value.IndexOf('@');
        if (value.Length is < 3 or > 254 || at <= 0 || at != value.LastIndexOf('@') || at >= value.Length - 1
            || value.Any(char.IsWhiteSpace) || !value[(at + 1)..].Contains('.', StringComparison.Ordinal)
            || value.StartsWith('.') || value.EndsWith('.') || value.Contains("..", StringComparison.Ordinal))
            throw new ErpException(PlatformErrors.InvalidField("recipientEmail", "iam.input.invalid", "Định dạng email không hợp lệ."));
        return value;
    }

    public static string NormalizeToken(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
            throw new ErpException(PlatformErrors.InvalidField("token", "iam.invitation.token_invalid", "Mã lời mời không hợp lệ."));
        var trimmed = token.Trim();
        if (trimmed.Length != 64 || !trimmed.All(char.IsAsciiHexDigit))
            throw new ErpException(PlatformErrors.InvalidField("token", "iam.invitation.token_invalid", "Mã lời mời không hợp lệ."));
        return trimmed.ToLowerInvariant();
    }

    public static string GenerateToken() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

    public static string HashToken(string normalizedToken)
        => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(normalizedToken)));

    public static string InvitationHash(Guid tenant, IamInvitation invitation) => Convert.ToHexStringLower(SHA256.HashData(
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new object?[]
        {
            tenant, invitation.Id, invitation.RecipientEmail, invitation.RecipientDisplayName, invitation.TargetUserId,
            invitation.InitialRoleId, invitation.InitialRolePolicyVersion, invitation.InitialCompanyId, invitation.InitialRequiresApproval,
            invitation.EffectiveFrom.ToUniversalTime(), invitation.EffectiveTo?.ToUniversalTime(), invitation.ExpiresAt.ToUniversalTime(),
            invitation.InvitedBy, invitation.Reason,
        }))));
}
