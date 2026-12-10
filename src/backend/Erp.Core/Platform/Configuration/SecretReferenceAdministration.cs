using System.Text.Json;
using System.Text.RegularExpressions;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Identity;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Platform.Configuration;

[Capability("CFG-13")]
public sealed partial class SecretReferenceAdministration(ITransactionRunner transactions, IConfigGovernanceStore store,
    IPermissionService permissions, IStepUpVerifier stepUp, IExecutionScopeAccessor scopes, IClock clock,
    IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    [GeneratedRegex(@"^(vault|kms|hsm|env)://[A-Za-z0-9._:/-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex VaultUriRegex();

    public Task<IReadOnlyList<SecretReference>> ListAsync(string? afterCode, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "limit 1..100.");
        return transactions.ReadAsync(async c =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(ConfigPermissions.SecretViewMetadata, c).ConfigureAwait(false);
            return await store.ListSecretsAsync(afterCode, limit, c).ConfigureAwait(false);
        }, ct);
    }

    public Task<SecretReference> CreateAsync(CreateSecretReferenceCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var code = ValidateCode(cmd.Code);
        var name = ValidateText(cmd.Name, "name", 200);
        if (cmd.Provider is not ("vault" or "kms" or "hsm" or "env_ref")) throw Invalid("provider", "Invalid provider.");
        var uri = ValidateVaultUri(cmd.VaultUri);
        var owner = ValidateText(cmd.OwnerRole, "ownerRole", 64);
        var reason = ValidateText(cmd.Reason, "reason", 500);
        if (cmd.RotationDays is < 1 or > 365) throw Invalid("rotationDays", "1..365 days.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(ConfigPermissions.SecretCreate, ct).ConfigureAwait(false);
            if (idempotency.Replay is { } replay)
                return await store.GetSecretAsync(replay.ResourceId ?? Guid.Empty, ct).ConfigureAwait(false) ?? throw Missing("secret reference");
            var now = clock.UtcNow;
            var item = new SecretReference(ids.NewId(), code, name, cmd.Provider, uri, owner, 1, cmd.RotationDays, now, cmd.ExpiresAt, "active", 1, reason);
            await store.InsertSecretAsync(item, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("cfg.secret.created", "cfg.secret", item.Id, "CFG-13", reason,
                After: JsonSerializer.SerializeToElement(new { item.Id, item.Code, item.Provider, item.OwnerRole, item.KeyVersion, item.RotationDays })), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "cfg.secret", item.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return item;
        }, cancellationToken);
    }

    public Task<SecretReference> RotateAsync(RotateSecretReferenceCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var uri = ValidateVaultUri(cmd.VaultUri);
        var reason = ValidateText(cmd.Reason, "reason", 500);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(ConfigPermissions.SecretRotate, ct).ConfigureAwait(false);
            if (idempotency.Replay is not null)
                return await store.GetSecretAsync(cmd.Id, ct).ConfigureAwait(false) ?? throw Missing("secret reference");
            var cur = await store.GetSecretAsync(cmd.Id, ct).ConfigureAwait(false) ?? throw Missing("secret reference");
            if (cur.Version != cmd.Version) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.State != "active") throw new ErpException(new ErpError("cfg.secret.revoked", ErrorKind.Conflict, "Revoked."));
            await store.RotateSecretAsync(cur, uri, cmd.ExpiresAt, reason, ct).ConfigureAwait(false);
            var updated = await store.GetSecretAsync(cmd.Id, ct).ConfigureAwait(false) ?? cur with { KeyVersion = cur.KeyVersion + 1, Version = cur.Version + 1, VaultUri = uri };
            await audit.WriteAsync(new AuditEntry("cfg.secret.rotated", "cfg.secret", updated.Id, "CFG-13", reason,
                Before: JsonSerializer.SerializeToElement(new { cur.KeyVersion, cur.Version }), After: JsonSerializer.SerializeToElement(new { updated.KeyVersion, updated.Version })), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "cfg.secret", updated.Id, updated.Version, null, null, null, null), ct).ConfigureAwait(false);
            return updated;
        }, cancellationToken);
    }

    public Task<SecretReference> RevokeAsync(Guid id, long version, string reason, CancellationToken cancellationToken)
    {
        var clean = ValidateText(reason, "reason", 500);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(ConfigPermissions.SecretRevoke, ct).ConfigureAwait(false);
            if (idempotency.Replay is not null)
                return await store.GetSecretAsync(id, ct).ConfigureAwait(false) ?? throw Missing("secret reference");
            var cur = await store.GetSecretAsync(id, ct).ConfigureAwait(false) ?? throw Missing("secret reference");
            if (cur.Version != version) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.State != "active") throw new ErpException(new ErpError("cfg.secret.revoked", ErrorKind.Conflict, "Revoked."));
            await store.RevokeSecretAsync(cur, clean, ct).ConfigureAwait(false);
            var updated = await store.GetSecretAsync(id, ct).ConfigureAwait(false) ?? cur with { State = "revoked", Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("cfg.secret.revoked", "cfg.secret", id, "CFG-13", clean,
                Before: JsonSerializer.SerializeToElement(new { cur.State, cur.Version }), After: JsonSerializer.SerializeToElement(new { updated.State, updated.Version })), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "cfg.secret", id, updated.Version, null, null, null, null), ct).ConfigureAwait(false);
            return updated;
        }, cancellationToken);
    }

    public Task<SecretRevealGrant> RequestBreakGlassRevealAsync(RequestSecretRevealCommand cmd, Guid currentSessionId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var ticket = ValidateText(cmd.TicketRef, "ticketRef", 100);
        if (ticket.Length < 3) throw Invalid("ticketRef", "Min 3 chars.");
        var reason = ValidateText(cmd.Reason, "reason", 500);
        if (cmd.LeaseMinutes is < 1 or > 15) throw Invalid("leaseMinutes", "Break-glass reveal max 15m (D8).");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(ConfigPermissions.SecretReveal, ct).ConfigureAwait(false);
            await stepUp.RequireStepUpAsync(currentSessionId, "cfg.secret.reveal", ct).ConfigureAwait(false);
            var cur = await store.GetSecretAsync(cmd.SecretId, ct).ConfigureAwait(false) ?? throw Missing("secret reference");
            if (cur.State != "active") throw new ErpException(new ErpError("cfg.secret.revoked", ErrorKind.Conflict, "Revoked."));
            var eventId = ids.NewId();
            var expiresAt = clock.UtcNow.AddMinutes(cmd.LeaseMinutes);
            await store.InsertSecretAccessAsync(eventId, cur.Id, scopes.Current.RequiredUser.Value, ticket, reason, cmd.LeaseMinutes, expiresAt, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("cfg.secret.break_glass_reveal", "cfg.secret", cur.Id, "CFG-13", reason,
                After: JsonSerializer.SerializeToElement(new { eventId, cur.Code, ticket, cmd.LeaseMinutes, expiresAt })), ct).ConfigureAwait(false);
            return new SecretRevealGrant(eventId, cur.Id, cur.Code, cur.Provider, cur.VaultUri, cur.KeyVersion, ticket, expiresAt);
        }, cancellationToken);
    }

    private void RequireTenantScope() { if (scopes.Current.Kind != ScopeKind.Tenant || scopes.Current.Company is not null) throw new ErpException(PlatformErrors.Forbidden("cfg.tenant_scope")); _ = scopes.Current.RequiredTenant; }
    private static string ValidateCode(string? v) { var s = v?.Trim().ToUpperInvariant() ?? ""; if (s.Length is < 2 or > 64 || !s.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-')) throw Invalid("code", "2..64 ASCII."); return s; }
    private static string ValidateVaultUri(string? v) { var s = v?.Trim() ?? ""; if (s.Length > 500 || !VaultUriRegex().IsMatch(s)) throw Invalid("vaultUri", "Vault URI only (vault://, kms://, hsm://, env://)."); return s; }
    private static string ValidateText(string? v, string f, int max) { if (string.IsNullOrWhiteSpace(v) || v.Trim().Length > max) throw Invalid(f, $"Max {max}."); return v.Trim(); }
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "cfg.input.invalid", m));
    private static ErpException Missing(string t) => new(PlatformErrors.NotFound(t));
}
