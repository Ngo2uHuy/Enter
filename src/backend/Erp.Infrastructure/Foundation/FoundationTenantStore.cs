using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Platform.Foundation;
using Erp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using NpgsqlTypes;

namespace Erp.Infrastructure.Foundation;

public sealed class FoundationTenantStore(ErpDbContext db, ErpInfrastructureOptions options, IExecutionScopeAccessor scopes, IIdGenerator ids) : IFoundationTenantStore
{
    public Task<TenantInfo?> GetCurrentTenantAsync(CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(
            "SELECT t.id, t.code, t.name, t.state, t.onboarding_state, t.plan_id, t.home_region, p.cell_id, p.routing_version, t.owner_user_id, t.created_at, t.row_version "
            + "FROM platform.tenant t JOIN platform.tenant_placement p ON p.tenant_id = t.id WHERE t.id = @tenant",
            ReadTenant, ct, new SqlParam("tenant", scopes.Current.RequiredTenant.Value));

    public async Task<TenantEntitlement> GetEntitlementAsync(CancellationToken ct)
    {
        var tenantId = scopes.Current.RequiredTenant.Value;
        var row = await db.QuerySingleOrDefaultAsync(
            "SELECT e.tenant_id, e.plan_code, e.max_users, e.max_companies, e.max_storage_gb, e.api_rpm_limit, e.enabled_modules, e.grace_days, e.grace_until, e.state, e.row_version, "
            + "(SELECT count(*) FROM identity.membership m WHERE m.tenant_id = @tenant AND m.state = 'active'), "
            + "(SELECT count(*) FROM platform.company c WHERE c.tenant_id = @tenant AND c.state <> 'closed') "
            + "FROM platform.tenant_entitlement e WHERE e.tenant_id = @tenant",
            ReadEntitlement, ct, new SqlParam("tenant", tenantId)).ConfigureAwait(false);
        if (row is not null) return row;
        var counts = await db.QuerySingleOrDefaultAsync(
            "SELECT (SELECT count(*) FROM identity.membership m WHERE m.tenant_id = @tenant AND m.state = 'active'), "
            + "(SELECT count(*) FROM platform.company c WHERE c.tenant_id = @tenant AND c.state <> 'closed')",
            r => (Users: (int)r.GetInt64(0), Companies: (int)r.GetInt64(1)), ct, new SqlParam("tenant", tenantId)).ConfigureAwait(false);
        return new TenantEntitlement(tenantId, "S1-STD", 25, 3, 50, 600,
            ["FND", "IAM", "MDM", "WFL", "DOC", "SAL", "PUR", "INV", "FIN", "AR", "AP", "CAS", "TAX", "AST", "GRC", "INT", "OPS", "UXD", "CFG"],
            14, null, "active", 1, counts.Users, counts.Companies);
    }

    public async Task<ProvisionedTenantResult> ProvisionTenantAsync(ProvisionTenantCommand cmd, string correlationId, CancellationToken ct)
    {
        using var bootstrap = db.UseBootstrapScope(ExecutionScope.ForCell(options.CellId, "platform", correlationId));
        await using var tx = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        var existingId = await db.QuerySingleOrDefaultAsync("SELECT tenant_id FROM platform.tenant_provisioning_log WHERE provisioning_key = @key",
            r => r.GetGuid(0), ct, new SqlParam("key", cmd.ProvisioningKey)).ConfigureAwait(false);
        if (existingId != Guid.Empty)
        {
            var existing = await GetTenantByIdAsync(existingId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("tenant"));
            await tx.CommitAsync(ct).ConfigureAwait(false);
            return new ProvisionedTenantResult(existing, false, null, null);
        }
        var tenantId = ids.NewId();
        await db.ExecuteAsync("INSERT INTO platform.tenant (id, code, name, state, onboarding_state, plan_id, home_region, provisioning_key) VALUES (@id, @code, @name, 'active', 'pending_owner', @plan, @region, @key)",
            ct, new SqlParam("id", tenantId), new SqlParam("code", cmd.Code), new SqlParam("name", cmd.Name), new SqlParam("plan", cmd.PlanId), new SqlParam("region", cmd.HomeRegion), new SqlParam("key", cmd.ProvisioningKey)).ConfigureAwait(false);
        await db.ExecuteAsync("INSERT INTO platform.tenant_placement (tenant_id, cell_id, home_region, routing_version, schema_version, state) VALUES (@id, @cell, @region, 1, 'V0013', 'active')",
            ct, new SqlParam("id", tenantId), new SqlParam("cell", options.CellId), new SqlParam("region", cmd.HomeRegion)).ConfigureAwait(false);
        await db.ExecuteAsync("INSERT INTO platform.tenant_entitlement (tenant_id, plan_code) VALUES (@id, @plan)", ct, new SqlParam("id", tenantId), new SqlParam("plan", cmd.PlanId)).ConfigureAwait(false);
        await db.ExecuteAsync("INSERT INTO platform.tenant_provisioning_log (provisioning_key, tenant_id, cell_id, home_region, plan_id, owner_email, status) VALUES (@key, @id, @cell, @region, @plan, @email, 'completed')",
            ct, new SqlParam("key", cmd.ProvisioningKey), new SqlParam("id", tenantId), new SqlParam("cell", options.CellId), new SqlParam("region", cmd.HomeRegion), new SqlParam("plan", cmd.PlanId), new SqlParam("email", cmd.OwnerEmail)).ConfigureAwait(false);
        var created = await GetTenantByIdAsync(tenantId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("tenant"));
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return new ProvisionedTenantResult(created, true, null, null);
    }

    public async Task<TenantInfo> SuspendTenantAsync(Guid tenantId, long version, string reason, string correlationId, CancellationToken ct)
    {
        using var bootstrap = db.UseBootstrapScope(ExecutionScope.ForCell(options.CellId, "platform", correlationId));
        await using var tx = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        var updated = await db.ExecuteAsync("UPDATE platform.tenant SET state = 'suspended', row_version = row_version + 1, updated_at = clock_timestamp() WHERE id = @id AND row_version = @ver AND state = 'active'",
            ct, new SqlParam("id", tenantId), new SqlParam("ver", version)).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
        var current = await GetTenantByIdAsync(tenantId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("tenant"));
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return current;
    }

    public async Task<TenantEntitlement> ConfigureEntitlementAsync(Guid tenantId, ConfigureEntitlementCommand cmd, string correlationId, CancellationToken ct)
    {
        using var bootstrap = db.UseBootstrapScope(ExecutionScope.ForCell(options.CellId, "platform", correlationId));
        await using var tx = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
        await db.ExecuteAsync("INSERT INTO platform.tenant_entitlement (tenant_id) VALUES (@id) ON CONFLICT (tenant_id) DO NOTHING", ct, new SqlParam("id", tenantId)).ConfigureAwait(false);
        var updated = await db.ExecuteAsync(
            "UPDATE platform.tenant_entitlement SET plan_code = @plan, max_users = @u, max_companies = @c, max_storage_gb = @s, api_rpm_limit = @rpm, enabled_modules = @mods, grace_days = @gd, grace_until = @gu, state = @st, row_version = row_version + 1, updated_at = clock_timestamp() WHERE tenant_id = @id AND row_version = @ver",
            ct, new SqlParam("id", tenantId), new SqlParam("ver", cmd.Version), new SqlParam("plan", cmd.PlanCode), new SqlParam("u", (long)cmd.MaxUsers), new SqlParam("c", (long)cmd.MaxCompanies), new SqlParam("s", (long)cmd.MaxStorageGb),
            new SqlParam("rpm", (long)cmd.ApiRpmLimit), new SqlParam("mods", cmd.EnabledModules.ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Text), new SqlParam("gd", (long)cmd.GraceDays), SqlParam.Timestamp("gu", cmd.GraceUntil), new SqlParam("st", cmd.State)).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
        var result = await db.QuerySingleOrDefaultAsync("SELECT tenant_id, plan_code, max_users, max_companies, max_storage_gb, api_rpm_limit, enabled_modules, grace_days, grace_until, state, row_version, 0::bigint, 0::bigint FROM platform.tenant_entitlement WHERE tenant_id = @id",
            ReadEntitlement, ct, new SqlParam("id", tenantId)).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("entitlement"));
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return result;
    }

    private Task<TenantInfo?> GetTenantByIdAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(
            "SELECT t.id, t.code, t.name, t.state, t.onboarding_state, t.plan_id, t.home_region, p.cell_id, p.routing_version, t.owner_user_id, t.created_at, t.row_version "
            + "FROM platform.tenant t JOIN platform.tenant_placement p ON p.tenant_id = t.id WHERE t.id = @id",
            ReadTenant, ct, new SqlParam("id", id));

    private static TenantInfo ReadTenant(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetString(6), r.GetString(7), r.GetInt64(8), r.GetNullableGuid(9), r.GetFieldValue<DateTimeOffset>(10), r.GetInt64(11));
    private static TenantEntitlement ReadEntitlement(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), (int)r.GetInt64(2), (int)r.GetInt64(3), (int)r.GetInt64(4), (int)r.GetInt64(5), r.GetFieldValue<string[]>(6), (int)r.GetInt64(7), r.GetNullableTimestamp(8), r.GetString(9), r.GetInt64(10), (int)r.GetInt64(11), (int)r.GetInt64(12));
}
