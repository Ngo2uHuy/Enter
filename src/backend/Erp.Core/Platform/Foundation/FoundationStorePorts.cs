namespace Erp.Core.Platform.Foundation;

public interface IFoundationTenantStore
{
    Task<TenantInfo?> GetCurrentTenantAsync(CancellationToken cancellationToken);
    Task<TenantEntitlement> GetEntitlementAsync(CancellationToken cancellationToken);
    Task<ProvisionedTenantResult> ProvisionTenantAsync(ProvisionTenantCommand command, string correlationId, CancellationToken cancellationToken);
    Task<TenantInfo> SuspendTenantAsync(Guid tenantId, long version, string reason, string correlationId, CancellationToken cancellationToken);
    Task<TenantEntitlement> ConfigureEntitlementAsync(Guid tenantId, ConfigureEntitlementCommand command, string correlationId, CancellationToken cancellationToken);
}

public interface ILegalEntityStore
{
    Task<IReadOnlyList<EntityGroup>> ListGroupsAsync(string? afterCode, int limit, CancellationToken cancellationToken);
    Task<bool> GroupExistsAsync(Guid groupId, CancellationToken cancellationToken);
    Task InsertGroupAsync(EntityGroup group, CancellationToken cancellationToken);
    Task<IReadOnlyList<LegalEntity>> ListLegalEntitiesAsync(string? afterCode, int limit, CancellationToken cancellationToken);
    Task<LegalEntity?> GetLegalEntityAsync(Guid companyId, CancellationToken cancellationToken);
    Task<int> CountActiveCompaniesAsync(CancellationToken cancellationToken);
    Task InsertLegalEntityAsync(LegalEntity entity, CancellationToken cancellationToken);
    Task<IReadOnlyList<LegalEntityChange>> ListChangesAsync(Guid companyId, int limit, CancellationToken cancellationToken);
    Task<LegalEntityChange?> GetChangeAsync(Guid changeId, CancellationToken cancellationToken);
    Task InsertChangeAsync(LegalEntityChange change, CancellationToken cancellationToken);
    Task ApplyChangeAsync(LegalEntity current, LegalEntityChange change, CancellationToken cancellationToken);
}

public interface IOrgStructureStore
{
    Task<IReadOnlyList<OrgUnit>> ListOrgUnitsAsync(DateOnly? asOf, string? afterCode, int limit, CancellationToken cancellationToken);
    Task<OrgUnit?> GetOrgUnitAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> WouldCreateOrgCycleAsync(Guid unitId, Guid? parentId, CancellationToken cancellationToken);
    Task InsertOrgUnitAsync(OrgUnit unit, CancellationToken cancellationToken);
    Task UpdateOrgUnitAsync(OrgUnit unit, CancellationToken cancellationToken);
    Task<IReadOnlyList<Warehouse>> ListWarehousesAsync(string? afterCode, int limit, CancellationToken cancellationToken);
    Task<Warehouse?> GetWarehouseAsync(Guid id, CancellationToken cancellationToken);
    Task InsertWarehouseAsync(Warehouse warehouse, CancellationToken cancellationToken);
    Task UpdateWarehouseAsync(Warehouse warehouse, CancellationToken cancellationToken);
    Task<IReadOnlyList<WarehouseLocation>> ListLocationsAsync(Guid warehouseId, string? afterCode, int limit, CancellationToken cancellationToken);
    Task InsertLocationAsync(WarehouseLocation location, CancellationToken cancellationToken);
    Task<IReadOnlyList<CompanyMemberView>> ListCompanyMembersAsync(Guid? afterMembershipId, int limit, CancellationToken cancellationToken);
}
