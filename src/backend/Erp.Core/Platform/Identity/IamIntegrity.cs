using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.Core.Platform.Authorization;

namespace Erp.Core.Platform.Identity;

public static class IamIntegrity
{
    public static bool IsSensitive(PermissionDefinition definition)
    {
        var action = definition.Key.Value.Split('.')[^1];
        return definition.Sensitive || action is "post" or "approve" or "release" or "pay" or "reveal" or "unlock" or "reopen";
    }

    public static DateTimeOffset Normalize(DateTimeOffset value) => new(value.UtcTicks - value.UtcTicks % 10, TimeSpan.Zero);

    public static string RoleHash(Guid tenant, IamRoleChange change) => Hash([
        tenant, change.Id, change.RoleId, change.Revision, change.BasePolicyVersion, change.Name,
        change.Permissions.Order(StringComparer.Ordinal).ToArray(), change.RequiresApproval, change.ProposedBy, change.Reason,
    ]);
    public static string GrantHash(Guid tenant, IamGrant grant) => Hash([
        tenant, grant.Id, grant.MembershipId, grant.UserId, grant.RoleId, grant.RolePolicyVersion, grant.CompanyId,
        grant.EffectiveFrom.ToUniversalTime(), grant.EffectiveTo?.ToUniversalTime(), grant.RequiresApproval, grant.ProposedBy, grant.Reason,
    ]);
    public static void Verify(string actual, string expected)
    {
        if (!string.Equals(actual, expected, StringComparison.Ordinal))
            throw new ErpException(new ErpError("iam.change.integrity_invalid", ErrorKind.Conflict, "Nội dung yêu cầu đã thay đổi so với checksum."));
    }
    private static string Hash(object?[] value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))));
}
