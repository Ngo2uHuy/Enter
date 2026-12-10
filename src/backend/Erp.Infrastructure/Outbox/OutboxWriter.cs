using System.Text.Json;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Outbox;
using Erp.Infrastructure.Persistence;

namespace Erp.Infrastructure.Outbox;

/// <summary>
/// Ghi outbox cùng transaction nguồn (ARCH §5.1). stream_seq cấp bằng upsert trên outbox_dispatch_stream (row lock tới commit),
/// nên trong một stream sequence liên tục và commit theo thứ tự cấp; dispatcher tìm pending theo stream, không theo lookback.
/// </summary>
[Capability("INT-04")]
public sealed class OutboxWriter(ErpDbContext db, IExecutionScopeAccessor scopeAccessor, IIdGenerator ids, IClock clock) : IOutboxWriter
{
    public async Task<Guid> AppendAsync(IntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var scope = scopeAccessor.Current;
        var tenant = scope.RequiredTenant.Value;
        var streamId = integrationEvent.StreamId;

        var seq = await db.QuerySingleOrDefaultAsync(
            "INSERT INTO platform.outbox_dispatch_stream (tenant_id, stream_id, subject_company_id, last_produced_seq) "
            + "VALUES (@tenant, @stream, @company, 1) "
            + "ON CONFLICT (tenant_id, stream_id) DO UPDATE SET last_produced_seq = platform.outbox_dispatch_stream.last_produced_seq + 1, updated_at = now() "
            + "RETURNING last_produced_seq",
            r => r.GetInt64(0),
            cancellationToken,
            new SqlParam("tenant", tenant),
            new SqlParam("stream", streamId),
            SqlParam.Uuid("company", integrationEvent.CompanyId)).ConfigureAwait(false);

        var eventId = ids.NewId();
        await db.ExecuteAsync(
            "INSERT INTO platform.outbox (tenant_id, created_at, event_id, subject_company_id, event_type, schema_version, stream_id, stream_seq, "
            + "aggregate_type, aggregate_id, aggregate_version, occurred_at, correlation_id, causation_id, payload) "
            + "VALUES (@tenant, now(), @event, @company, @type, @schema, @stream, @seq, @aggType, @aggId, @aggVersion, @occurred, @correlation, @causation, @payload)",
            cancellationToken,
            new SqlParam("tenant", tenant),
            new SqlParam("event", eventId),
            SqlParam.Uuid("company", integrationEvent.CompanyId),
            new SqlParam("type", integrationEvent.EventType),
            new SqlParam("schema", (long)integrationEvent.SchemaVersion),
            new SqlParam("stream", streamId),
            new SqlParam("seq", seq),
            new SqlParam("aggType", integrationEvent.AggregateType),
            new SqlParam("aggId", integrationEvent.AggregateId),
            new SqlParam("aggVersion", integrationEvent.AggregateVersion),
            SqlParam.Timestamp("occurred", clock.UtcNow),
            new SqlParam("correlation", scope.CorrelationId),
            SqlParam.Uuid("causation", integrationEvent.CausationId),
            SqlParam.Json("payload", integrationEvent.Payload.GetRawText())).ConfigureAwait(false);
        return eventId;
    }
}
