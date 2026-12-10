using System.Data.Common;
using System.Text.Json;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Outbox;
using Erp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Erp.Infrastructure.Outbox;

/// <summary>Transport gửi event (S1: in-process + inbox; ADR-006 thêm broker ở E). Không gọi trong DB transaction.</summary>
public interface IIntegrationEventPublisher
{
    Task PublishAsync(OutboxEnvelope envelope, CancellationToken cancellationToken);
}

/// <summary>
/// Relay outbox theo stream (ARCH §5.1): claim row outbox_dispatch_stream bằng FOR UPDATE SKIP LOCKED + lease token,
/// chỉ gửi head chưa xác nhận, publish ngoài transaction, ACK bằng CAS token/lease/seq. Lỗi → backoff, quá ngưỡng → dead-letter.
/// Chạy dưới scope service của đúng một tenant.
/// </summary>
[Capability("INT-04")]
public sealed partial class OutboxDispatcher(
    ErpDbContext db,
    IExecutionScopeAccessor scopeAccessor,
    IIntegrationEventPublisher publisher,
    ErpInfrastructureOptions options,
    ILogger<OutboxDispatcher> logger)
{
    public async Task<int> DispatchAsync(CancellationToken cancellationToken)
    {
        var tenant = scopeAccessor.Current.RequiredTenant.Value;
        var token = Guid.NewGuid();
        var streams = await InTransactionAsync(
            () => db.QueryAsync(
                "WITH claimed AS (SELECT tenant_id, stream_id FROM platform.outbox_dispatch_stream "
                + "WHERE tenant_id = @tenant AND last_confirmed_seq < last_produced_seq AND dead_lettered_at IS NULL "
                + "AND next_attempt_at <= now() AND (lease_until IS NULL OR lease_until < clock_timestamp()) "
                + "ORDER BY next_attempt_at LIMIT @limit FOR UPDATE SKIP LOCKED) "
                + "UPDATE platform.outbox_dispatch_stream s SET lease_token = @token, lease_until = clock_timestamp() + @lease, updated_at = now() "
                + "FROM claimed WHERE s.tenant_id = claimed.tenant_id AND s.stream_id = claimed.stream_id "
                + "RETURNING s.stream_id, s.last_confirmed_seq, s.last_produced_seq, s.attempts",
                r => new ClaimedStream(r.GetString(0), r.GetInt64(1), r.GetInt64(2), r.GetInt64(3)),
                cancellationToken,
                new SqlParam("tenant", tenant),
                new SqlParam("limit", options.OutboxBatchSize),
                new SqlParam("token", token),
                new SqlParam("lease", options.OutboxLease)),
            cancellationToken).ConfigureAwait(false);

        var published = 0;
        foreach (var stream in streams)
        {
            published += await DrainAsync(tenant, stream, token, cancellationToken).ConfigureAwait(false);
        }

        return published;
    }

    private async Task<int> DrainAsync(Guid tenant, ClaimedStream stream, Guid token, CancellationToken cancellationToken)
    {
        var count = 0;
        for (var seq = stream.LastConfirmed + 1; seq <= stream.LastProduced && count < options.OutboxBatchSize; seq++)
        {
            var envelope = await InTransactionAsync(
                () => db.QuerySingleOrDefaultAsync(
                    "SELECT event_id, event_type, schema_version, tenant_id, subject_company_id, stream_id, stream_seq, aggregate_type, aggregate_id, "
                    + "aggregate_version, occurred_at, correlation_id, causation_id, payload::text, created_at "
                    + "FROM platform.outbox WHERE tenant_id = @tenant AND stream_id = @stream AND stream_seq = @seq",
                    Map,
                    cancellationToken,
                    new SqlParam("tenant", tenant),
                    new SqlParam("stream", stream.StreamId),
                    new SqlParam("seq", seq)),
                cancellationToken).ConfigureAwait(false);
            if (envelope is null)
            {
                await RecordFailureAsync(tenant, stream, token, "outbox.head_missing", cancellationToken).ConfigureAwait(false);
                return count;
            }

            try
            {
                await publisher.PublishAsync(envelope.Envelope, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogPublishFailed(logger, stream.StreamId, seq, ex);
                await RecordFailureAsync(tenant, stream, token, ex is Erp.BuildingBlocks.Errors.ErpException erp ? erp.Error.Code : "outbox.publish_failed", cancellationToken).ConfigureAwait(false);
                return count;
            }

            var acked = await InTransactionAsync(
                async () =>
                {
                    var updated = await db.ExecuteAsync(
                        "UPDATE platform.outbox_dispatch_stream SET last_confirmed_seq = @seq, attempts = 0, last_error_code = NULL, updated_at = now() "
                        + "WHERE tenant_id = @tenant AND stream_id = @stream AND lease_token = @token AND lease_until > clock_timestamp() AND last_confirmed_seq = @seq - 1",
                        cancellationToken,
                        new SqlParam("tenant", tenant),
                        new SqlParam("stream", stream.StreamId),
                        new SqlParam("token", token),
                        new SqlParam("seq", seq)).ConfigureAwait(false);
                    if (updated == 1)
                    {
                        await db.ExecuteAsync(
                            "UPDATE platform.outbox SET published_at = now() WHERE tenant_id = @tenant AND created_at = @created AND event_id = @event",
                            cancellationToken,
                            new SqlParam("tenant", tenant),
                            SqlParam.Timestamp("created", envelope.CreatedAt),
                            new SqlParam("event", envelope.Envelope.EventId)).ConfigureAwait(false);
                    }

                    return updated == 1;
                },
                cancellationToken).ConfigureAwait(false);
            if (!acked)
            {
                // Lease mất/stale token: dừng, worker sở hữu mới tiếp tục; consumer dedup theo event_id/checkpoint.
                LogStaleLease(logger, stream.StreamId, seq);
                return count;
            }

            count++;
        }

        await InTransactionAsync(
            () => db.ExecuteAsync(
                "UPDATE platform.outbox_dispatch_stream SET lease_token = NULL, lease_until = NULL WHERE tenant_id = @tenant AND stream_id = @stream AND lease_token = @token",
                cancellationToken,
                new SqlParam("tenant", tenant),
                new SqlParam("stream", stream.StreamId),
                new SqlParam("token", token)),
            cancellationToken).ConfigureAwait(false);
        return count;
    }

    private Task<int> RecordFailureAsync(Guid tenant, ClaimedStream stream, Guid token, string errorCode, CancellationToken cancellationToken)
    {
        var backoff = TimeSpan.FromSeconds(Math.Min(300, Math.Pow(2, Math.Min(stream.Attempts + 1, 8))));
        return InTransactionAsync(
            () => db.ExecuteAsync(
                "UPDATE platform.outbox_dispatch_stream SET attempts = attempts + 1, next_attempt_at = now() + @backoff, last_error_code = @code, "
                + "lease_token = NULL, lease_until = NULL, dead_lettered_at = CASE WHEN attempts + 1 >= @max THEN now() END, updated_at = now() "
                + "WHERE tenant_id = @tenant AND stream_id = @stream AND lease_token = @token",
                cancellationToken,
                new SqlParam("tenant", tenant),
                new SqlParam("stream", stream.StreamId),
                new SqlParam("token", token),
                new SqlParam("backoff", backoff),
                new SqlParam("code", errorCode),
                new SqlParam("max", (long)options.OutboxMaxAttempts)),
            cancellationToken);
    }

    private async Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var result = await work().ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return result;
    }

    private static HeadEvent Map(DbDataReader r)
    {
        using var payload = JsonDocument.Parse(r.GetString(13));
        return new HeadEvent(
            new OutboxEnvelope(
                r.GetGuid(0),
                r.GetString(1),
                (int)r.GetInt64(2),
                r.GetGuid(3),
                r.GetNullableGuid(4),
                r.GetString(5),
                r.GetInt64(6),
                r.GetString(7),
                r.GetGuid(8),
                r.GetInt64(9),
                r.GetFieldValue<DateTimeOffset>(10),
                r.GetString(11),
                r.GetNullableGuid(12),
                payload.RootElement.Clone()),
            r.GetFieldValue<DateTimeOffset>(14));
    }

    [LoggerMessage(EventId = 2001, Level = LogLevel.Warning, Message = "Publish thất bại stream {StreamId} seq {Seq}")]
    private static partial void LogPublishFailed(ILogger logger, string streamId, long seq, Exception exception);

    [LoggerMessage(EventId = 2002, Level = LogLevel.Warning, Message = "ACK bị từ chối (lease/token cũ) stream {StreamId} seq {Seq}")]
    private static partial void LogStaleLease(ILogger logger, string streamId, long seq);

    private sealed record ClaimedStream(string StreamId, long LastConfirmed, long LastProduced, long Attempts);

    private sealed record HeadEvent(OutboxEnvelope Envelope, DateTimeOffset CreatedAt);
}
