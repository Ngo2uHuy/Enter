using System.Text.Json;

namespace Erp.Core.Platform.Audit;

/// <summary>Bản ghi audit append-only (actor/action/scope/reason/correlation). Before/after không chứa secret; PII tối thiểu.</summary>
public sealed record AuditEntry(
    string Action,
    string ResourceType,
    Guid ResourceId,
    string? CapabilityId,
    string? Reason = null,
    JsonElement? Before = null,
    JsonElement? After = null);

public interface IAuditWriter
{
    /// <summary>Ghi trong transaction nghiệp vụ hiện hành; actor/scope/correlation lấy từ ExecutionScope.</summary>
    Task WriteAsync(AuditEntry entry, CancellationToken cancellationToken);
}
