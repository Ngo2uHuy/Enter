using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Erp.BuildingBlocks.Errors;

namespace Erp.Core.Platform.Configuration;

public static class ConfigIntegrity
{
    public static string Compute(Guid tenantId, ConfigDefinition definition, ConfigChange change)
    {
        var value = definition.Validate(change.Value);
        var json = JsonSerializer.Serialize(new object?[]
        {
            tenantId, change.Id, change.Key, change.ScopeType.ToString(), change.ScopeRef, change.Revision,
            change.SchemaVersion, value, change.RequiresApproval, change.EffectiveFrom.ToUniversalTime(), change.CreatedBy, change.Reason,
        }, ConfigJson.Options);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    public static void Verify(Guid tenantId, ConfigDefinition definition, ConfigChange change)
    {
        if (change.SchemaVersion != definition.SchemaVersion || change.RequiresApproval != definition.Sensitive
            || !definition.AllowedScopes.Contains(change.ScopeType)
            || !string.Equals(change.Checksum, Compute(tenantId, definition, change), StringComparison.Ordinal))
        {
            throw new ErpException(new ErpError("configuration.integrity_invalid", ErrorKind.BusinessRule, "Revision không còn khớp schema/guardrail/checksum."));
        }
    }
}
