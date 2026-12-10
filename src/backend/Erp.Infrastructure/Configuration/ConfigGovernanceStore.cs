using System.Data.Common;
using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Platform.Configuration;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Configuration;

public sealed class ConfigGovernanceStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IConfigGovernanceStore
{
    public async Task<IReadOnlyList<PolicySnapshot>> ListSnapshotsAsync(string? documentType, Guid? documentId, int limit, CancellationToken ct)
        => await db.QueryAsync(
            "SELECT id, document_type, document_id, snapshot_hash, payload::text, created_by, created_at FROM configuration.policy_snapshot "
            + "WHERE tenant_id = @tenant AND company_id = @company AND (@type::text IS NULL OR document_type = @type) AND (@doc::uuid IS NULL OR document_id = @doc) "
            + "ORDER BY created_at DESC LIMIT @limit",
            ReadSnapshot, ct, C(SqlParam.Text("type", documentType), SqlParam.Uuid("doc", documentId), new SqlParam("limit", limit))).ConfigureAwait(false);

    public Task<PolicySnapshot?> GetSnapshotAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(
            "SELECT id, document_type, document_id, snapshot_hash, payload::text, created_by, created_at FROM configuration.policy_snapshot "
            + "WHERE tenant_id = @tenant AND company_id = @company AND id = @id", ReadSnapshot, ct, C(new SqlParam("id", id)));

    public Task InsertSnapshotAsync(PolicySnapshot s, CancellationToken ct)
        => db.ExecuteAsync(
            "INSERT INTO configuration.policy_snapshot (tenant_id, company_id, id, document_type, document_id, snapshot_hash, payload, created_by, created_at) "
            + "VALUES (@tenant, @company, @id, @type, @doc, @hash, @payload, @actor, @at)",
            ct, C(new SqlParam("id", s.Id), new SqlParam("type", s.DocumentType), new SqlParam("doc", s.DocumentId), new SqlParam("hash", s.SnapshotHash),
                new SqlParam("payload", s.Payload.GetRawText(), NpgsqlDbType.Jsonb), new SqlParam("actor", s.CreatedBy), SqlParam.Timestamp("at", s.CreatedAt)));

    public Task InsertInflightMigrationAsync(InflightMigration m, CancellationToken ct)
        => db.ExecuteAsync(
            "INSERT INTO configuration.inflight_migration (tenant_id, company_id, id, document_type, document_id, document_state, from_snapshot_id, to_snapshot_id, migrated_by, reason, migrated_at) "
            + "VALUES (@tenant, @company, @id, @type, @doc, @st, @from, @to, @actor, @reason, @at)",
            ct, C(new SqlParam("id", m.Id), new SqlParam("type", m.DocumentType), new SqlParam("doc", m.DocumentId), new SqlParam("st", m.DocumentState),
                new SqlParam("from", m.FromSnapshotId), new SqlParam("to", m.ToSnapshotId), new SqlParam("actor", m.MigratedBy), new SqlParam("reason", m.Reason), SqlParam.Timestamp("at", m.MigratedAt)));

    public async Task<IReadOnlyList<SecretReference>> ListSecretsAsync(string? afterCode, int limit, CancellationToken ct)
        => await db.QueryAsync(
            "SELECT id, code, name, provider, vault_uri, owner_role, key_version, rotation_days, last_rotated_at, expires_at, state, row_version, reason "
            + "FROM configuration.secret_reference WHERE tenant_id = @tenant AND (@after::text IS NULL OR code COLLATE \"C\" > @after COLLATE \"C\") ORDER BY code COLLATE \"C\" LIMIT @limit",
            ReadSecret, ct, T(SqlParam.Text("after", afterCode), new SqlParam("limit", limit))).ConfigureAwait(false);

    public Task<SecretReference?> GetSecretAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(
            "SELECT id, code, name, provider, vault_uri, owner_role, key_version, rotation_days, last_rotated_at, expires_at, state, row_version, reason "
            + "FROM configuration.secret_reference WHERE tenant_id = @tenant AND id = @id", ReadSecret, ct, T(new SqlParam("id", id)));

    public Task InsertSecretAsync(SecretReference s, CancellationToken ct)
        => db.ExecuteAsync(
            "INSERT INTO configuration.secret_reference (tenant_id, id, code, name, provider, vault_uri, owner_role, key_version, rotation_days, last_rotated_at, expires_at, state, created_by, updated_by, reason) "
            + "VALUES (@tenant, @id, @code, @name, @prov, @uri, @owner, @kv, @rd, @rot, @exp, 'active', @actor, @actor, @reason)",
            ct, T(new SqlParam("id", s.Id), new SqlParam("code", s.Code), new SqlParam("name", s.Name), new SqlParam("prov", s.Provider),
                new SqlParam("uri", s.VaultUri), new SqlParam("owner", s.OwnerRole), new SqlParam("kv", s.KeyVersion), new SqlParam("rd", (long)s.RotationDays),
                SqlParam.Timestamp("rot", s.LastRotatedAt), SqlParam.Timestamp("exp", s.ExpiresAt), new SqlParam("actor", scopes.Current.RequiredUser.Value), new SqlParam("reason", s.Reason)));

    public async Task RotateSecretAsync(SecretReference cur, string vaultUri, DateTimeOffset? expiresAt, string reason, CancellationToken ct)
    {
        var updated = await db.ExecuteAsync(
            "UPDATE configuration.secret_reference SET vault_uri = @uri, key_version = key_version + 1, last_rotated_at = clock_timestamp(), expires_at = @exp, updated_by = @actor, reason = @reason, updated_at = clock_timestamp(), row_version = row_version + 1 "
            + "WHERE tenant_id = @tenant AND id = @id AND row_version = @ver AND state = 'active'",
            ct, T(new SqlParam("id", cur.Id), new SqlParam("ver", cur.Version), new SqlParam("uri", vaultUri), SqlParam.Timestamp("exp", expiresAt),
                new SqlParam("actor", scopes.Current.RequiredUser.Value), new SqlParam("reason", reason))).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task RevokeSecretAsync(SecretReference cur, string reason, CancellationToken ct)
    {
        var updated = await db.ExecuteAsync(
            "UPDATE configuration.secret_reference SET state = 'revoked', updated_by = @actor, reason = @reason, updated_at = clock_timestamp(), row_version = row_version + 1 "
            + "WHERE tenant_id = @tenant AND id = @id AND row_version = @ver AND state = 'active'",
            ct, T(new SqlParam("id", cur.Id), new SqlParam("ver", cur.Version), new SqlParam("actor", scopes.Current.RequiredUser.Value), new SqlParam("reason", reason))).ConfigureAwait(false);
        if (updated != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public Task InsertSecretAccessAsync(Guid eventId, Guid secretId, Guid actorUserId, string ticketRef, string reason, int leaseMinutes, DateTimeOffset expiresAt, CancellationToken ct)
        => db.ExecuteAsync(
            "INSERT INTO configuration.secret_access_event (tenant_id, id, secret_id, actor_user_id, ticket_ref, reason, lease_minutes, expires_at) "
            + "VALUES (@tenant, @id, @sec, @actor, @ticket, @reason, @lease, @exp)",
            ct, T(new SqlParam("id", eventId), new SqlParam("sec", secretId), new SqlParam("actor", actorUserId),
                new SqlParam("ticket", ticketRef), new SqlParam("reason", reason), new SqlParam("lease", (long)leaseMinutes), SqlParam.Timestamp("exp", expiresAt)));

    private SqlParam[] T(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), .. extra];
    private SqlParam[] C(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), new SqlParam("company", scopes.Current.RequiredCompany.Value), .. extra];
    private static PolicySnapshot ReadSnapshot(DbDataReader r) { using var d = JsonDocument.Parse(r.GetString(4)); return new(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetString(3), d.RootElement.Clone(), r.GetGuid(5), r.GetFieldValue<DateTimeOffset>(6)); }
    private static SecretReference ReadSecret(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetInt64(6), (int)r.GetInt64(7), r.GetFieldValue<DateTimeOffset>(8), r.GetNullableTimestamp(9), r.GetString(10), r.GetInt64(11), r.GetString(12));
}
