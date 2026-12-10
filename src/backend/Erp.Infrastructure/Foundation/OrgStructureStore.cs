using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Platform.Foundation;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Foundation;

public sealed class OrgStructureStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IOrgStructureStore
{
    private const string OrgSelect =
        "SELECT o.id, o.code, o.name, o.unit_type, o.parent_id, p.code, o.tax_registration, o.state, o.effective_from, o.effective_to, o.row_version "
        + "FROM platform.org_unit o LEFT JOIN platform.org_unit p ON p.tenant_id = o.tenant_id AND p.company_id = o.company_id AND p.id = o.parent_id "
        + "WHERE o.tenant_id = @tenant AND o.company_id = @company ";

    public async Task<IReadOnlyList<OrgUnit>> ListOrgUnitsAsync(DateOnly? asOf, string? afterCode, int limit, CancellationToken ct)
        => await db.QueryAsync(OrgSelect
            + "AND (@asOf::date IS NULL OR (o.effective_from <= @asOf AND (o.effective_to IS NULL OR o.effective_to >= @asOf))) "
            + "AND (@after::text IS NULL OR o.code COLLATE \"C\" > @after COLLATE \"C\") ORDER BY o.code COLLATE \"C\" LIMIT @limit",
            ReadOrgUnit, ct, C(new SqlParam("asOf", asOf, NpgsqlDbType.Date), SqlParam.Text("after", afterCode), new SqlParam("limit", limit))).ConfigureAwait(false);

    public Task<OrgUnit?> GetOrgUnitAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(OrgSelect + "AND o.id = @id", ReadOrgUnit, ct, C(new SqlParam("id", id)));

    public async Task<bool> WouldCreateOrgCycleAsync(Guid unitId, Guid? parentId, CancellationToken ct)
    {
        if (parentId is null) return false;
        return await db.QuerySingleOrDefaultAsync(
            "WITH RECURSIVE anc(id, parent_id, depth) AS ("
            + "SELECT id, parent_id, 1 FROM platform.org_unit WHERE tenant_id = @tenant AND company_id = @company AND id = @parent "
            + "UNION ALL SELECT o.id, o.parent_id, a.depth + 1 FROM platform.org_unit o "
            + "JOIN anc a ON o.tenant_id = @tenant AND o.company_id = @company AND o.id = a.parent_id WHERE a.depth < 32) "
            + "SELECT EXISTS (SELECT 1 FROM anc WHERE id = @unit OR depth >= 32)",
            r => r.GetBoolean(0), ct, C(new SqlParam("unit", unitId), new SqlParam("parent", parentId.Value))).ConfigureAwait(false);
    }

    public Task InsertOrgUnitAsync(OrgUnit u, CancellationToken ct)
        => db.ExecuteAsync(
            "INSERT INTO platform.org_unit (tenant_id, company_id, id, code, name, unit_type, parent_id, tax_registration, state, effective_from, effective_to) "
            + "VALUES (@tenant, @company, @id, @code, @name, @type, @parent, @tax, @state, @from, @to)",
            ct, C(new SqlParam("id", u.Id), new SqlParam("code", u.Code), new SqlParam("name", u.Name), new SqlParam("type", u.UnitType),
                SqlParam.Uuid("parent", u.ParentId), SqlParam.Text("tax", u.TaxRegistration), new SqlParam("state", u.State),
                new SqlParam("from", u.EffectiveFrom, NpgsqlDbType.Date), new SqlParam("to", u.EffectiveTo, NpgsqlDbType.Date)));

    public async Task UpdateOrgUnitAsync(OrgUnit u, CancellationToken ct)
    {
        var updated = await db.ExecuteAsync(
            "UPDATE platform.org_unit SET code = @code, name = @name, unit_type = @type, parent_id = @parent, tax_registration = @tax, "
            + "state = @state, effective_from = @from, effective_to = @to, row_version = row_version + 1 "
            + "WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", u.Id), new SqlParam("ver", u.Version), new SqlParam("code", u.Code), new SqlParam("name", u.Name),
                new SqlParam("type", u.UnitType), SqlParam.Uuid("parent", u.ParentId), SqlParam.Text("tax", u.TaxRegistration),
                new SqlParam("state", u.State), new SqlParam("from", u.EffectiveFrom, NpgsqlDbType.Date), new SqlParam("to", u.EffectiveTo, NpgsqlDbType.Date))).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<Warehouse>> ListWarehousesAsync(string? afterCode, int limit, CancellationToken ct)
        => await db.QueryAsync(
            "SELECT w.id, w.code, w.name, w.org_unit_id, o.code, w.warehouse_type, w.allow_negative_stock, w.state, w.row_version "
            + "FROM platform.warehouse w LEFT JOIN platform.org_unit o ON o.tenant_id = w.tenant_id AND o.company_id = w.company_id AND o.id = w.org_unit_id "
            + "WHERE w.tenant_id = @tenant AND w.company_id = @company AND (@after::text IS NULL OR w.code COLLATE \"C\" > @after COLLATE \"C\") ORDER BY w.code COLLATE \"C\" LIMIT @limit",
            ReadWarehouse, ct, C(SqlParam.Text("after", afterCode), new SqlParam("limit", limit))).ConfigureAwait(false);

    public Task<Warehouse?> GetWarehouseAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(
            "SELECT w.id, w.code, w.name, w.org_unit_id, o.code, w.warehouse_type, w.allow_negative_stock, w.state, w.row_version "
            + "FROM platform.warehouse w LEFT JOIN platform.org_unit o ON o.tenant_id = w.tenant_id AND o.company_id = w.company_id AND o.id = w.org_unit_id "
            + "WHERE w.tenant_id = @tenant AND w.company_id = @company AND w.id = @id", ReadWarehouse, ct, C(new SqlParam("id", id)));

    public Task InsertWarehouseAsync(Warehouse w, CancellationToken ct)
        => db.ExecuteAsync(
            "INSERT INTO platform.warehouse (tenant_id, company_id, id, code, name, org_unit_id, warehouse_type, allow_negative_stock, state) "
            + "VALUES (@tenant, @company, @id, @code, @name, @unit, @type, @neg, @state)",
            ct, C(new SqlParam("id", w.Id), new SqlParam("code", w.Code), new SqlParam("name", w.Name), SqlParam.Uuid("unit", w.OrgUnitId),
                new SqlParam("type", w.WarehouseType), new SqlParam("neg", w.AllowNegativeStock), new SqlParam("state", w.State)));

    public async Task UpdateWarehouseAsync(Warehouse w, CancellationToken ct)
    {
        var updated = await db.ExecuteAsync(
            "UPDATE platform.warehouse SET code = @code, name = @name, org_unit_id = @unit, warehouse_type = @type, allow_negative_stock = @neg, state = @state, row_version = row_version + 1 "
            + "WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", w.Id), new SqlParam("ver", w.Version), new SqlParam("code", w.Code), new SqlParam("name", w.Name),
                SqlParam.Uuid("unit", w.OrgUnitId), new SqlParam("type", w.WarehouseType), new SqlParam("neg", w.AllowNegativeStock), new SqlParam("state", w.State))).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<WarehouseLocation>> ListLocationsAsync(Guid warehouseId, string? afterCode, int limit, CancellationToken ct)
        => await db.QueryAsync(
            "SELECT id, warehouse_id, code, name, location_type, state, row_version FROM platform.warehouse_location "
            + "WHERE tenant_id = @tenant AND company_id = @company AND warehouse_id = @wh AND (@after::text IS NULL OR code COLLATE \"C\" > @after COLLATE \"C\") ORDER BY code COLLATE \"C\" LIMIT @limit",
            r => new WarehouseLocation(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetInt64(6)),
            ct, C(new SqlParam("wh", warehouseId), SqlParam.Text("after", afterCode), new SqlParam("limit", limit))).ConfigureAwait(false);

    public Task InsertLocationAsync(WarehouseLocation l, CancellationToken ct)
        => db.ExecuteAsync(
            "INSERT INTO platform.warehouse_location (tenant_id, company_id, id, warehouse_id, code, name, location_type, state) "
            + "VALUES (@tenant, @company, @id, @wh, @code, @name, @type, @state)",
            ct, C(new SqlParam("id", l.Id), new SqlParam("wh", l.WarehouseId), new SqlParam("code", l.Code), new SqlParam("name", l.Name), new SqlParam("type", l.LocationType), new SqlParam("state", l.State)));

    public async Task<IReadOnlyList<CompanyMemberView>> ListCompanyMembersAsync(Guid? afterMembershipId, int limit, CancellationToken ct)
        => await db.QueryAsync(
            "SELECT m.id, m.user_id, u.display_name, m.state, "
            + "ARRAY(SELECT DISTINCT r.code FROM identity.role_assignment a JOIN identity.role r ON r.tenant_id = a.tenant_id AND r.id = a.role_id AND r.state = 'active' "
            + "WHERE a.tenant_id = m.tenant_id AND a.membership_id = m.id AND a.state = 'active' AND (a.scope_type = 'tenant' OR a.scope_company_id = @company) ORDER BY r.code) "
            + "FROM identity.membership m JOIN identity.user_account u ON u.id = m.user_id "
            + "WHERE m.tenant_id = @tenant AND m.state = 'active' AND (@after::uuid IS NULL OR m.id > @after) "
            + "AND EXISTS (SELECT 1 FROM identity.role_assignment a WHERE a.tenant_id = m.tenant_id AND a.membership_id = m.id AND a.state = 'active' AND (a.scope_type = 'tenant' OR a.scope_company_id = @company)) "
            + "ORDER BY m.id LIMIT @limit",
            r => new CompanyMemberView(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.GetString(3), r.GetFieldValue<string[]>(4)),
            ct, C(SqlParam.Uuid("after", afterMembershipId), new SqlParam("limit", limit))).ConfigureAwait(false);

    private SqlParam[] C(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), new SqlParam("company", scopes.Current.RequiredCompany.Value), .. extra];
    private static OrgUnit ReadOrgUnit(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetNullableGuid(4), r.GetNullableString(5), r.GetNullableString(6), r.GetString(7), r.GetFieldValue<DateOnly>(8), r.IsDBNull(9) ? null : r.GetFieldValue<DateOnly>(9), r.GetInt64(10));
    private static Warehouse ReadWarehouse(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetNullableGuid(3), r.GetNullableString(4), r.GetString(5), r.GetBoolean(6), r.GetString(7), r.GetInt64(8));
}
