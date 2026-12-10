using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Outbox;
using Erp.Core.Platform.Transactions;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace Erp.Infrastructure.Outbox;

/// <summary>
/// S1 transport (ADR-006): giao event cho consumer in-process; mỗi consumer chạy trong DI scope + transaction riêng với scope
/// tenant/company của event. Một consumer lỗi → publish lỗi → stream không ACK, các consumer đã apply được dedup ở lần sau.
/// </summary>
[Capability("INT-04")]
public sealed class InProcessEventPublisher(IServiceScopeFactory scopeFactory) : IIntegrationEventPublisher
{
    public async Task PublishAsync(OutboxEnvelope envelope, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        List<string> consumers;
        await using (var probe = scopeFactory.CreateAsyncScope())
        {
            consumers = probe.ServiceProvider.GetServices<IIntegrationEventHandler>()
                .Where(h => h.CanHandle(envelope.EventType, envelope.SchemaVersion))
                .Select(h => h.ConsumerName)
                .ToList();
        }

        foreach (var consumer in consumers)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<IExecutionScopeAccessor>().Set(ExecutionScope.ForTenantService(
                new TenantId(envelope.TenantId),
                "consumer:" + consumer,
                envelope.CorrelationId,
                envelope.CompanyId is { } company ? new CompanyId(company) : null));
            var handler = scope.ServiceProvider.GetServices<IIntegrationEventHandler>().Single(h => h.ConsumerName == consumer);
            await scope.ServiceProvider.GetRequiredService<InboxProcessor>().ApplyAsync(handler, envelope, cancellationToken).ConfigureAwait(false);
        }
    }
}

/// <summary>Inbox + checkpoint theo (consumer, stream) cập nhật cùng transaction với side effect local; gap → giữ pending.</summary>
public sealed class InboxProcessor(ErpDbContext db, ITransactionRunner transactions)
{
    public Task<bool> ApplyAsync(IIntegrationEventHandler handler, OutboxEnvelope envelope, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentNullException.ThrowIfNull(envelope);
        return transactions.ExecuteAsync(
            async ct =>
            {
                SqlParam[] key =
                [
                    new("tenant", envelope.TenantId),
                    new("consumer", handler.ConsumerName),
                    new("stream", envelope.StreamId),
                ];
                await db.ExecuteAsync(
                    "INSERT INTO platform.inbox_checkpoint (tenant_id, consumer, stream_id) VALUES (@tenant, @consumer, @stream) ON CONFLICT DO NOTHING",
                    ct,
                    key).ConfigureAwait(false);
                var last = await db.QuerySingleOrDefaultAsync(
                    "SELECT last_seq FROM platform.inbox_checkpoint WHERE tenant_id = @tenant AND consumer = @consumer AND stream_id = @stream FOR UPDATE",
                    r => r.GetInt64(0),
                    ct,
                    key).ConfigureAwait(false);
                var seen = await db.QuerySingleOrDefaultAsync(
                    "SELECT EXISTS (SELECT 1 FROM platform.inbox WHERE tenant_id = @tenant AND consumer = @consumer AND event_id = @event)",
                    r => r.GetBoolean(0),
                    ct,
                    new SqlParam("tenant", envelope.TenantId),
                    new SqlParam("consumer", handler.ConsumerName),
                    new SqlParam("event", envelope.EventId)).ConfigureAwait(false);
                if (seen || envelope.StreamSeq <= last)
                {
                    return false;
                }

                if (envelope.StreamSeq != last + 1)
                {
                    throw new ErpException(new ErpError("integration.inbox.gap", ErrorKind.Conflict, "Event đến sai thứ tự; giữ pending tới khi nhận đủ.", null, TimeSpan.FromSeconds(5)));
                }

                await handler.HandleAsync(envelope, ct).ConfigureAwait(false);
                await db.ExecuteAsync(
                    "INSERT INTO platform.inbox (tenant_id, consumer, event_id, stream_id, stream_seq) VALUES (@tenant, @consumer, @event, @stream, @seq)",
                    ct,
                    new SqlParam("tenant", envelope.TenantId),
                    new SqlParam("consumer", handler.ConsumerName),
                    new SqlParam("event", envelope.EventId),
                    new SqlParam("stream", envelope.StreamId),
                    new SqlParam("seq", envelope.StreamSeq)).ConfigureAwait(false);
                await db.ExecuteAsync(
                    "UPDATE platform.inbox_checkpoint SET last_seq = @seq, updated_at = now() WHERE tenant_id = @tenant AND consumer = @consumer AND stream_id = @stream",
                    ct,
                    [.. key, new SqlParam("seq", envelope.StreamSeq)]).ConfigureAwait(false);
                return true;
            },
            cancellationToken);
    }
}
