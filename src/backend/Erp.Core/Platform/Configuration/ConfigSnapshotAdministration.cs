using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Platform.Configuration;

[Capability("CFG-11")]
public sealed class ConfigSnapshotAdministration(ITransactionRunner transactions, IConfigGovernanceStore store,
    IConfigChangeStore configStore, ConfigCatalog catalog, IPermissionService permissions,
    IExecutionScopeAccessor scopes, IClock clock, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<PolicySnapshot>> ListSnapshotsAsync(string? documentType, Guid? documentId, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "limit 1..100.");
        return transactions.ReadAsync(async c =>
        {
            RequireCompanyScope();
            await permissions.RequireAsync(ConfigPermissions.SnapshotView, c).ConfigureAwait(false);
            return await store.ListSnapshotsAsync(documentType, documentId, limit, c).ConfigureAwait(false);
        }, ct);
    }

    public Task<PolicySnapshot> CaptureAsync(CapturePolicySnapshotCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var docType = ValidateDocType(cmd.DocumentType);
        if (cmd.DocumentId == Guid.Empty) throw Invalid("documentId", "Required.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompanyScope();
            await permissions.RequireAsync(ConfigPermissions.SnapshotView, ct).ConfigureAwait(false);
            if (idempotency.Replay is { } r)
                return await store.GetSnapshotAsync(r.ResourceId ?? Guid.Empty, ct).ConfigureAwait(false) ?? throw Missing("policy snapshot");
            var snap = await BuildSnapshotAsync(docType, cmd.DocumentId, ct).ConfigureAwait(false);
            await store.InsertSnapshotAsync(snap, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("cfg.snapshot.captured", "cfg.snapshot", snap.Id, "CFG-11", "Capture snapshot",
                After: JsonSerializer.SerializeToElement(new { snap.Id, snap.DocumentType, snap.DocumentId, snap.SnapshotHash })), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "cfg.snapshot", snap.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return snap;
        }, cancellationToken);
    }

    public Task<InflightMigration> MigrateInflightAsync(MigrateInflightCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var docType = ValidateDocType(cmd.DocumentType);
        if (cmd.DocumentId == Guid.Empty) throw Invalid("documentId", "Required.");
        if (cmd.DocumentState == "posted") throw new ErpException(new ErpError("cfg.snapshot.posted_immutable", ErrorKind.Conflict, "Cannot migrate posted document."));
        if (cmd.DocumentState is not ("draft" or "submitted")) throw Invalid("documentState", "Must be draft or submitted.");
        if (string.IsNullOrWhiteSpace(cmd.Reason) || cmd.Reason.Trim().Length > 500) throw Invalid("reason", "Max 500.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompanyScope();
            await permissions.RequireAsync(ConfigPermissions.SnapshotMigrateInflight, ct).ConfigureAwait(false);
            var prev = await store.GetSnapshotAsync(cmd.FromSnapshotId, ct).ConfigureAwait(false) ?? throw Missing("source snapshot");
            if (prev.DocumentType != docType || prev.DocumentId != cmd.DocumentId) throw new ErpException(new ErpError("cfg.snapshot.mismatch", ErrorKind.Conflict, "Snapshot mismatch."));
            var next = await BuildSnapshotAsync(docType, cmd.DocumentId, ct).ConfigureAwait(false);
            await store.InsertSnapshotAsync(next, ct).ConfigureAwait(false);
            var mig = new InflightMigration(ids.NewId(), docType, cmd.DocumentId, cmd.DocumentState, prev.Id, next.Id, scopes.Current.RequiredUser.Value, cmd.Reason.Trim(), clock.UtcNow);
            await store.InsertInflightMigrationAsync(mig, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("cfg.snapshot.migrated_inflight", "cfg.snapshot", mig.Id, "CFG-11", cmd.Reason.Trim(),
                Before: JsonSerializer.SerializeToElement(new { fromSnapshotId = prev.Id, prev.SnapshotHash }),
                After: JsonSerializer.SerializeToElement(new { toSnapshotId = next.Id, next.SnapshotHash, cmd.DocumentState })), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "cfg.inflight_migration", mig.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return mig;
        }, cancellationToken);
    }

    private async Task<PolicySnapshot> BuildSnapshotAsync(string docType, Guid docId, CancellationToken ct)
    {
        var entries = new SortedDictionary<string, object>(StringComparer.Ordinal);
        foreach (var def in catalog.All.OrderBy(d => d.Key, StringComparer.Ordinal))
        {
            var res = await configStore.ResolveAsync(def, ct).ConfigureAwait(false);
            entries[def.Key] = new { res.Source, res.Revision, res.Checksum, value = res.Value };
        }
        var json = JsonSerializer.Serialize(entries, ConfigJson.Options);
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
        using var doc = JsonDocument.Parse(json);
        return new PolicySnapshot(ids.NewId(), docType, docId, hash, doc.RootElement.Clone(), scopes.Current.RequiredUser.Value, clock.UtcNow);
    }

    private void RequireCompanyScope() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("cfg.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static string ValidateDocType(string? v) { var s = v?.Trim() ?? ""; if (s.Length is < 2 or > 80) throw Invalid("documentType", "2..80 chars."); return s; }
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "cfg.input.invalid", m));
    private static ErpException Missing(string t) => new(PlatformErrors.NotFound(t));
}
