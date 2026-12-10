using System.Data.Common;
using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Platform.Configuration;
using Erp.Infrastructure.Persistence;

namespace Erp.Infrastructure.Configuration;

public sealed class ConfigChangeStore(ErpDbContext db, IExecutionScopeAccessor scopes, IIdGenerator ids) : IConfigChangeStore
{
    private const string Columns = "id, config_key, scope_type, scope_ref, revision, row_version, status, checksum, value::text, schema_version, requires_approval, effective_from, created_by, approved_by, reason";
    private const string Key = "tenant_id = @tenant AND config_key = @key AND scope_type = @scopeType AND scope_ref = @scopeRef";

    public async Task<ConfigHead> LockHeadAsync(string key, ConfigTarget target, CancellationToken cancellationToken)
    {
        await db.ExecuteAsync(
            "INSERT INTO configuration.config_head (tenant_id, id, config_key, scope_type, scope_ref, last_revision) "
            + "SELECT @tenant, @id, @key, @scopeType, @scopeRef, coalesce(max(revision), 0) FROM configuration.config_revision WHERE " + Key
            + " ON CONFLICT (tenant_id, config_key, scope_type, scope_ref) DO NOTHING",
            cancellationToken, Params(key, target, new SqlParam("id", ids.NewId()))).ConfigureAwait(false);
        return await db.QuerySingleOrDefaultAsync(
            "SELECT id, last_revision FROM configuration.config_head WHERE " + Key + " FOR UPDATE",
            r => new ConfigHead(r.GetGuid(0), r.GetInt64(1)), cancellationToken, Params(key, target)).ConfigureAwait(false)
            ?? throw new ErpException(PlatformErrors.NotFound("configuration"));
    }

    public async Task<long> GetLatestRevisionAsync(string key, ConfigTarget target, CancellationToken cancellationToken)
        => await db.QuerySingleOrDefaultAsync("SELECT coalesce(max(revision), 0) FROM configuration.config_revision WHERE " + Key,
            r => r.GetInt64(0), cancellationToken, Params(key, target)).ConfigureAwait(false);

    public Task<ConfigChange?> GetAsync(string key, Guid id, ConfigTarget target, bool forUpdate, CancellationToken cancellationToken)
        => db.QuerySingleOrDefaultAsync(
            forUpdate ? "SELECT " + Columns + " FROM configuration.config_revision WHERE " + Key + " AND id = @id FOR UPDATE"
                : "SELECT " + Columns + " FROM configuration.config_revision WHERE " + Key + " AND id = @id",
            Map, cancellationToken, Params(key, target, new SqlParam("id", id)));

    public async Task<IReadOnlyList<ConfigChange>> ListAsync(string key, ConfigTarget target, long? beforeRevision, int limit, CancellationToken cancellationToken)
        => await db.QueryAsync("SELECT " + Columns + " FROM configuration.config_revision WHERE " + Key
            + " AND (@before::bigint IS NULL OR revision < @before) ORDER BY revision DESC LIMIT @limit",
            Map, cancellationToken, Params(key, target, new SqlParam("before", beforeRevision, NpgsqlTypes.NpgsqlDbType.Bigint), new SqlParam("limit", limit))).ConfigureAwait(false);

    public async Task<ConfigResolved> ResolveAsync(ConfigDefinition definition, CancellationToken cancellationToken)
    {
        var scope = scopes.Current;
        if (scope.Company is { } company && definition.AllowedScopes.Contains(ConfigScopeType.Company))
        {
            var companyValue = await ReadActiveAsync(definition, new ConfigTarget(ConfigScopeType.Company, company.Value), cancellationToken).ConfigureAwait(false);
            if (companyValue is not null) return companyValue;
        }

        if (definition.AllowedScopes.Contains(ConfigScopeType.Tenant))
        {
            var tenantValue = await ReadActiveAsync(definition, new ConfigTarget(ConfigScopeType.Tenant, scope.RequiredTenant.Value), cancellationToken).ConfigureAwait(false);
            if (tenantValue is not null) return tenantValue;
        }

        return new ConfigResolved(definition.Key, definition.Validate(definition.DefaultValue), "default", 0, null);
    }

    private async Task<ConfigResolved?> ReadActiveAsync(ConfigDefinition definition, ConfigTarget target, CancellationToken cancellationToken)
    {
        var row = await db.QuerySingleOrDefaultAsync("SELECT " + Columns + " FROM configuration.config_revision WHERE " + Key
            + " AND status = 'active' AND effective_from <= clock_timestamp() ORDER BY revision DESC LIMIT 1",
            Map, cancellationToken, Params(definition.Key, target)).ConfigureAwait(false);
        if (row is null) return null;
        ConfigIntegrity.Verify(scopes.Current.RequiredTenant.Value, definition, row);
        if (row.SchemaVersion != definition.SchemaVersion || row.RequiresApproval != definition.Sensitive
            || (definition.Sensitive && (row.ApprovedBy is null || row.ApprovedBy == row.CreatedBy)))
        {
            throw new ErpException(new ErpError("configuration.active_invalid", ErrorKind.BusinessRule, "Cấu hình hiệu lực thiếu schema/approval hợp lệ."));
        }

        return new ConfigResolved(row.Key, definition.Validate(row.Value), target.ScopeType == ConfigScopeType.Company ? "company" : "tenant", row.Revision, row.Checksum);
    }

    public async Task InsertAsync(ConfigChange change, ConfigHead head, CancellationToken cancellationToken)
    {
        var target = new ConfigTarget(change.ScopeType, change.ScopeRef);
        await db.ExecuteAsync("UPDATE configuration.config_revision SET status = 'superseded' WHERE " + Key
            + " AND status IN ('pending_approval', 'approved', 'scheduled')",
            cancellationToken, Params(change.Key, target)).ConfigureAwait(false);
        await db.ExecuteAsync(
            "INSERT INTO configuration.config_revision (tenant_id, id, config_key, scope_type, scope_ref, revision, base_revision, schema_version, value, status, effective_from, checksum, created_by, requires_approval, reason) "
            + "VALUES (@tenant, @id, @key, @scopeType, @scopeRef, @revision, @base, @schema, @value, @status, @effective, @checksum, @user, @sensitive, @reason)",
            cancellationToken, Params(change.Key, target, new SqlParam("id", change.Id), new SqlParam("revision", change.Revision),
                new SqlParam("base", head.LastRevision), new SqlParam("schema", (long)change.SchemaVersion), SqlParam.Json("value", change.Value.GetRawText()),
                new SqlParam("status", change.Status), SqlParam.Timestamp("effective", change.EffectiveFrom), new SqlParam("checksum", change.Checksum),
                new SqlParam("user", change.CreatedBy), new SqlParam("sensitive", change.RequiresApproval), new SqlParam("reason", change.Reason))).ConfigureAwait(false);
        var updated = await db.ExecuteAsync("UPDATE configuration.config_head SET last_revision = @revision WHERE " + Key + " AND id = @id AND last_revision = @base",
            cancellationToken, Params(change.Key, target, new SqlParam("revision", change.Revision), new SqlParam("id", head.Id), new SqlParam("base", head.LastRevision))).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task SetStatusAsync(ConfigChange change, string status, Guid? approvedBy, CancellationToken cancellationToken)
    {
        var updated = await db.ExecuteAsync("UPDATE configuration.config_revision SET status = @status, "
            + "approved_by = coalesce(@approver, approved_by), approved_at = CASE WHEN @approver::uuid IS NOT NULL THEN now() ELSE approved_at END "
            + "WHERE " + Key + " AND id = @id AND row_version = @version",
            cancellationToken, Params(change.Key, new ConfigTarget(change.ScopeType, change.ScopeRef), new SqlParam("id", change.Id),
                new SqlParam("version", change.Version), new SqlParam("status", status), SqlParam.Uuid("approver", approvedBy))).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task ActivateAsync(ConfigChange change, CancellationToken cancellationToken)
    {
        var target = new ConfigTarget(change.ScopeType, change.ScopeRef);
        await db.ExecuteAsync("UPDATE configuration.config_revision SET status = 'superseded' WHERE " + Key + " AND status = 'active' AND id <> @id",
            cancellationToken, Params(change.Key, target, new SqlParam("id", change.Id))).ConfigureAwait(false);
        await SetStatusAsync(change, "active", null, cancellationToken).ConfigureAwait(false);
    }

    private SqlParam[] Params(string key, ConfigTarget target, params SqlParam[] extra)
        => [new("tenant", scopes.Current.RequiredTenant.Value), new("key", key), new("scopeType", target.ScopeType == ConfigScopeType.Company ? "company" : "tenant"), new("scopeRef", target.ScopeRef), .. extra];

    private static ConfigChange Map(DbDataReader reader)
    {
        using var value = JsonDocument.Parse(reader.GetString(8));
        return new ConfigChange(reader.GetGuid(0), reader.GetString(1), reader.GetString(2) == "company" ? ConfigScopeType.Company : ConfigScopeType.Tenant,
            reader.GetGuid(3), reader.GetInt64(4), reader.GetInt64(5), reader.GetString(6), reader.GetString(7), value.RootElement.Clone(),
            checked((int)reader.GetInt64(9)), reader.GetBoolean(10), reader.GetFieldValue<DateTimeOffset>(11), reader.GetGuid(12), reader.GetNullableGuid(13), reader.GetString(14));
    }
}
