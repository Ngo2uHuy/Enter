using System.Text.Json;

namespace Erp.Core.Platform.Configuration;

public sealed record PolicySnapshot(Guid Id, string DocumentType, Guid DocumentId, string SnapshotHash,
    JsonElement Payload, Guid CreatedBy, DateTimeOffset CreatedAt);

public sealed record CapturePolicySnapshotCommand(string DocumentType, Guid DocumentId);

public sealed record InflightMigration(Guid Id, string DocumentType, Guid DocumentId, string DocumentState,
    Guid FromSnapshotId, Guid ToSnapshotId, Guid MigratedBy, string Reason, DateTimeOffset MigratedAt);

public sealed record MigrateInflightCommand(string DocumentType, Guid DocumentId, string DocumentState,
    Guid FromSnapshotId, string Reason);

public sealed record SecretReference(Guid Id, string Code, string Name, string Provider, string VaultUri,
    string OwnerRole, long KeyVersion, int RotationDays, DateTimeOffset LastRotatedAt, DateTimeOffset? ExpiresAt,
    string State, long Version, string Reason);

public sealed record CreateSecretReferenceCommand(string Code, string Name, string Provider, string VaultUri,
    string OwnerRole, int RotationDays, DateTimeOffset? ExpiresAt, string Reason);

public sealed record RotateSecretReferenceCommand(Guid Id, long Version, string VaultUri, DateTimeOffset? ExpiresAt, string Reason);

public sealed record RequestSecretRevealCommand(Guid SecretId, string TicketRef, int LeaseMinutes, string Reason);

public sealed record SecretRevealGrant(Guid EventId, Guid SecretId, string Code, string Provider, string VaultUri,
    long KeyVersion, string TicketRef, DateTimeOffset ExpiresAt);

public interface IConfigGovernanceStore
{
    Task<IReadOnlyList<PolicySnapshot>> ListSnapshotsAsync(string? documentType, Guid? documentId, int limit, CancellationToken ct);
    Task<PolicySnapshot?> GetSnapshotAsync(Guid id, CancellationToken ct);
    Task InsertSnapshotAsync(PolicySnapshot snapshot, CancellationToken ct);
    Task InsertInflightMigrationAsync(InflightMigration migration, CancellationToken ct);
    Task<IReadOnlyList<SecretReference>> ListSecretsAsync(string? afterCode, int limit, CancellationToken ct);
    Task<SecretReference?> GetSecretAsync(Guid id, CancellationToken ct);
    Task InsertSecretAsync(SecretReference secret, CancellationToken ct);
    Task RotateSecretAsync(SecretReference current, string vaultUri, DateTimeOffset? expiresAt, string reason, CancellationToken ct);
    Task RevokeSecretAsync(SecretReference current, string reason, CancellationToken ct);
    Task InsertSecretAccessAsync(Guid eventId, Guid secretId, Guid actorUserId, string ticketRef, string reason, int leaseMinutes, DateTimeOffset expiresAt, CancellationToken ct);
}
