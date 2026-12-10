using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;

namespace Erp.Core.Modules.Inventory.Application;

internal static class InvUtil
{
    public static void RequireCompany(IExecutionScopeAccessor scopes)
    {
        if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null)
            throw new ErpException(PlatformErrors.Forbidden("inv.company_scope"));
        _ = scopes.Current.RequiredTenant;
    }

    public static decimal Dec(string? v) => DecimalText.TryParse(v, 8, 20, out var d) ? d : 0m;
    public static string Txt(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Bad(f, $"1..{max}.") : v.Trim();
    public static ErpException Bad(string f, string m) => new(PlatformErrors.InvalidField(f, "inv.input.invalid", m));
    public static ErpException Sod(string m) => new(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, m));
}
