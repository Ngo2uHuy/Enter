using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Traceability;
using Erp.Infrastructure;
using Erp.Infrastructure.Jobs;
using Erp.Infrastructure.Outbox;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Erp.Worker;

/// <summary>Placement có phân trang → scope tenant riêng cho từng relay/runner; không dùng DbContext ở singleton.</summary>
[Capability("INT-04")]
[Capability("OPS-05")]
public sealed partial class CellWorker(
    IServiceScopeFactory scopeFactory,
    ErpInfrastructureOptions infrastructure,
    IOptions<CellWorkerOptions> options,
    ILogger<CellWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SweepAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                // Không đưa exception/payload/connection string vào log nền.
                LogSweepFailed(logger, infrastructure.CellId, ErrorCode(exception));
            }

            try
            {
                await Task.Delay(options.Value.PollInterval, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task SweepAsync(CancellationToken cancellationToken)
    {
        Guid? cursor = null;
        while (!cancellationToken.IsCancellationRequested)
        {
            var tenants = await ReadTenantsAsync(cursor, cancellationToken).ConfigureAwait(false);
            foreach (var tenant in tenants)
            {
                // Lỗi outbox không cản runner hoặc tenant tiếp theo; mỗi nhánh có DI scope/transaction riêng.
                await RunTenantAsync(tenant, dispatchOutbox: true, cancellationToken).ConfigureAwait(false);
                await RunTenantAsync(tenant, dispatchOutbox: false, cancellationToken).ConfigureAwait(false);
            }

            if (tenants.Count < options.Value.TenantPageSize)
            {
                return;
            }

            cursor = tenants[^1];
        }
    }

    private async Task<IReadOnlyList<Guid>> ReadTenantsAsync(Guid? cursor, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IExecutionScopeAccessor>().Set(
            ExecutionScope.ForCell(infrastructure.CellId, "worker:directory", Guid.CreateVersion7().ToString()));
        return await scope.ServiceProvider.GetRequiredService<CellTenantDirectory>()
            .ListActiveTenantsAsync(cursor, options.Value.TenantPageSize, cancellationToken).ConfigureAwait(false);
    }

    private async Task RunTenantAsync(Guid tenant, bool dispatchOutbox, CancellationToken cancellationToken)
    {
        var correlationId = Guid.CreateVersion7().ToString();
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<IExecutionScopeAccessor>().Set(
                ExecutionScope.ForTenantService(new TenantId(tenant), dispatchOutbox ? "worker:outbox" : "worker:jobs", correlationId));
            if (dispatchOutbox)
            {
                await scope.ServiceProvider.GetRequiredService<OutboxDispatcher>().DispatchAsync(cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await scope.ServiceProvider.GetRequiredService<JobRunner>().RunDueAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            LogTenantWorkFailed(logger, tenant, dispatchOutbox ? "outbox" : "jobs", correlationId, ErrorCode(exception));
        }
    }

    private static string ErrorCode(Exception exception) => exception is ErpException erp ? erp.Error.Code : exception.GetType().Name;

    [LoggerMessage(EventId = 4001, Level = LogLevel.Error, Message = "Không đọc/xử lý được placement của cell {CellId}: {ErrorCode}; sẽ retry theo poll interval")]
    private static partial void LogSweepFailed(ILogger logger, string cellId, string errorCode);

    [LoggerMessage(EventId = 4002, Level = LogLevel.Error, Message = "Worker {WorkType} thất bại cho tenant {TenantId}: {ErrorCode} (correlation {CorrelationId}); sẽ retry theo lease/backoff")]
    private static partial void LogTenantWorkFailed(ILogger logger, Guid tenantId, string workType, string correlationId, string errorCode);
}
