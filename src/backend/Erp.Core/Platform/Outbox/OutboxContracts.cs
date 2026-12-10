using System.Text.Json;

namespace Erp.Core.Platform.Outbox;

/// <summary>
/// Integration event ghi vào outbox cùng transaction nguồn (ARCH §5.1). Stream id do server xác định từ
/// aggregate type + id; stream_seq cấp trong transaction dưới lock của stream row. Payload không chứa PII/secret dư thừa.
/// </summary>
public sealed record IntegrationEvent(
    string EventType,
    int SchemaVersion,
    Guid? CompanyId,
    string AggregateType,
    Guid AggregateId,
    long AggregateVersion,
    JsonElement Payload,
    Guid? CausationId = null)
{
    public string StreamId => $"{AggregateType}:{AggregateId:D}";
}

/// <summary>Envelope đọc ra ở phía dispatcher/consumer.</summary>
public sealed record OutboxEnvelope(
    Guid EventId,
    string EventType,
    int SchemaVersion,
    Guid TenantId,
    Guid? CompanyId,
    string StreamId,
    long StreamSeq,
    string AggregateType,
    Guid AggregateId,
    long AggregateVersion,
    DateTimeOffset OccurredAt,
    string CorrelationId,
    Guid? CausationId,
    JsonElement Payload);

public interface IOutboxWriter
{
    /// <summary>Phải gọi trong transaction nghiệp vụ; trả event id. Khóa stream row theo aggregate (đã khóa aggregate trước).</summary>
    Task<Guid> AppendAsync(IntegrationEvent integrationEvent, CancellationToken cancellationToken);
}

/// <summary>Consumer in-process (S1 không có broker, ADR-006). Inbox/checkpoint cập nhật cùng transaction với side effect.</summary>
public interface IIntegrationEventHandler
{
    /// <summary>Tên consumer ổn định, dùng làm khóa inbox/checkpoint.</summary>
    string ConsumerName { get; }

    bool CanHandle(string eventType, int schemaVersion);

    /// <summary>Chạy trong transaction có scope tenant/company của event; không gọi provider ngoài trong transaction.</summary>
    Task HandleAsync(OutboxEnvelope envelope, CancellationToken cancellationToken);
}
