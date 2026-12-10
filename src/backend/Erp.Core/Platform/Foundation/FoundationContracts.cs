using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Erp.Core.Platform.Foundation;

public sealed record TenantInfo(Guid Id, string Code, string Name, string State, string OnboardingState, string PlanId,
    string HomeRegion, string CellId, long RoutingVersion, Guid? OwnerUserId, DateTimeOffset CreatedAt, long Version);

public sealed record ProvisionTenantCommand(string ProvisioningKey, string Code, string Name, string PlanId,
    string HomeRegion, string OwnerEmail, string? OwnerDisplayName);

public sealed record ProvisionedTenantResult(TenantInfo Tenant, bool CreatedNew, string? OwnerBootstrapToken, string? OwnerAcceptPath);

public sealed record TenantEntitlement(Guid TenantId, string PlanCode, int MaxUsers, int MaxCompanies, int MaxStorageGb,
    int ApiRpmLimit, IReadOnlyList<string> EnabledModules, int GraceDays, DateTimeOffset? GraceUntil, string State,
    long Version, int ActiveUsers = 0, int ActiveCompanies = 0);

public sealed record ConfigureEntitlementCommand(long Version, string PlanCode, int MaxUsers, int MaxCompanies,
    int MaxStorageGb, int ApiRpmLimit, IReadOnlyList<string> EnabledModules, int GraceDays, DateTimeOffset? GraceUntil, string State, string Reason);

public sealed record EntityGroup(Guid Id, string Code, string Name, string ReportingCurrency, string State, long Version);
public sealed record CreateEntityGroupCommand(string Code, string Name, string ReportingCurrency);

public sealed record LegalEntity(Guid Id, Guid? GroupId, string Code, string LegalName, string? TaxRegistration,
    string CountryCode, string FunctionalCurrency, string Timezone, int FiscalYearStartMonth, string AccountingRegime,
    string State, long Version, bool HasPostedJournals = false);

public sealed record CreateLegalEntityCommand(Guid? GroupId, string Code, string LegalName, string? TaxRegistration,
    string CountryCode, string FunctionalCurrency, string Timezone, int FiscalYearStartMonth, string AccountingRegime);

public sealed record ProposeLegalEntityChangeCommand(Guid CompanyId, long Version, string LegalName, string? TaxRegistration,
    string FunctionalCurrency, string AccountingRegime, string Reason);

public sealed record LegalEntityChange(Guid Id, Guid CompanyId, long BaseVersion, string LegalName, string? TaxRegistration,
    string FunctionalCurrency, string AccountingRegime, string Status, Guid ProposedBy, Guid? ApprovedBy, string Checksum, string Reason);

public sealed record OrgUnit(Guid Id, string Code, string Name, string UnitType, Guid? ParentId, string? ParentCode,
    string? TaxRegistration, string State, DateOnly EffectiveFrom, DateOnly? EffectiveTo, long Version);

public sealed record SaveOrgUnitCommand(Guid? Id, long? Version, string Code, string Name, string UnitType,
    Guid? ParentId, string? TaxRegistration, string State, DateOnly EffectiveFrom, DateOnly? EffectiveTo);

public sealed record Warehouse(Guid Id, string Code, string Name, Guid? OrgUnitId, string? OrgUnitCode,
    string WarehouseType, bool AllowNegativeStock, string State, long Version);

public sealed record SaveWarehouseCommand(Guid? Id, long? Version, string Code, string Name, Guid? OrgUnitId,
    string WarehouseType, bool AllowNegativeStock, string State);

public sealed record WarehouseLocation(Guid Id, Guid WarehouseId, string Code, string Name, string LocationType, string State, long Version);
public sealed record CreateWarehouseLocationCommand(Guid WarehouseId, string Code, string Name, string LocationType);

public sealed record CompanyMemberView(Guid MembershipId, Guid UserId, string DisplayName, string State, IReadOnlyList<string> RoleCodes);

public static class FoundationIntegrity
{
    public static string LegalEntityChangeHash(Guid tenant, LegalEntityChange c) => Convert.ToHexStringLower(SHA256.HashData(
        Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new object?[]
        {
            tenant, c.Id, c.CompanyId, c.BaseVersion, c.LegalName, c.TaxRegistration,
            c.FunctionalCurrency, c.AccountingRegime, c.ProposedBy, c.Reason,
        }))));
}
