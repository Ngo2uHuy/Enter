using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Platform.Idempotency;

namespace Erp.Core.Modules.Purchasing.Application;

internal static class PurUtil
{
    public static Guid ReplayResourceId(IdempotencyResult result, string resourceType)
    {
        if (result.ErrorCode is not null)
            throw new ErpException(new ErpError(result.ErrorCode,
                Enum.TryParse<ErrorKind>(result.ErrorKind, true, out var kind) ? kind : ErrorKind.Conflict,
                result.ErrorMessage ?? "The previous request failed."));
        return result.ResourceType == resourceType && result.ResourceId is { } id
            ? id : throw new ErpException(PlatformErrors.NotFound(resourceType));
    }
    public static void RequireCompany(IExecutionScopeAccessor scopes)
    {
        if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null)
            throw new ErpException(PlatformErrors.Forbidden("pur.company_scope"));
        _ = scopes.Current.RequiredTenant;
    }

    public static decimal Dec(string? v) => DecimalText.TryParse(v, 8, 20, out var d) ? d : 0m;
    public static string Txt(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Bad(f, $"1..{max}.") : v.Trim();
    public static ErpException Bad(string f, string m) => new(PlatformErrors.InvalidField(f, "pur.input.invalid", m));
    public static ErpException Sod(string m) => new(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, m));
}
