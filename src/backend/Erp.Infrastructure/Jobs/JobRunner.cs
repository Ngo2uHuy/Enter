using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Jobs;
using Erp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Erp.Infrastructure.Jobs;

/// <summary>
/// OPS-05 lát S1: claim job đến hạn bằng FOR UPDATE SKIP LOCKED + lease token, chạy handler trong DI scope riêng bằng quyền
/// actor khởi tạo (hoặc service identity), hoàn tất/backoff/dead bằng CAS token. Chạy dưới scope service của một tenant.
/// </summary>
[Capability("OPS-05")]
public sealed partial class JobRunner(
    ErpDbContext db,
    IExecutionScopeAccessor scopeAccessor,
    IServiceScopeFactory scopeFactory,
    ErpInfrastructureOptions options,
    ILogger<JobRunner> logger)
{
    public async Task<int> RunDueAsync(CancellationToken cancellationToken)
    {
        var tenant = scopeAccessor.Current.RequiredTenant.Value;
        var token = Guid.NewGuid();
        List<ClaimedJob> jobs;
        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false))
        {
            jobs = await db.QueryAsync(
                "WITH due AS (SELECT tenant_id, id FROM platform.job WHERE tenant_id = @tenant AND run_after <= now() "
                + "AND (status = 'queued' OR (status = 'running' AND lease_until < clock_timestamp())) "
                + "ORDER BY run_after LIMIT @limit FOR UPDATE SKIP LOCKED) "
                + "UPDATE platform.job j SET status = 'running', attempts = j.attempts + 1, lease_token = @token, "
                + "lease_until = clock_timestamp() + @lease, updated_at = now() FROM due WHERE j.tenant_id = due.tenant_id AND j.id = due.id "
                + "RETURNING j.id, j.job_type, j.subject_company_id, j.initiated_by, j.attempts, j.max_attempts, j.payload::text, j.correlation_id",
                r => new ClaimedJob(r.GetGuid(0), r.GetString(1), r.GetNullableGuid(2), r.GetNullableGuid(3), (int)r.GetInt64(4), (int)r.GetInt64(5), r.GetString(6), r.GetString(7)),
                cancellationToken,
                new SqlParam("tenant", tenant),
                new SqlParam("limit", options.JobBatchSize),
                new SqlParam("token", token),
                new SqlParam("lease", options.JobLease)).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }

        foreach (var job in jobs)
        {
            string? errorCode = null;
            try
            {
                await ExecuteAsync(tenant, job, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                errorCode = ex is ErpException erp ? erp.Error.Code : "job.unhandled_error";
                LogJobFailed(logger, job.JobType, job.Id, ex);
            }

            await CompleteAsync(tenant, job, token, errorCode, cancellationToken).ConfigureAwait(false);
        }

        return jobs.Count;
    }

    private async Task ExecuteAsync(Guid tenant, ClaimedJob job, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var tenantId = new TenantId(tenant);
        var executionScope = job.InitiatedBy is { } user
            ? job.CompanyId is { } company
                ? ExecutionScope.ForCompany(tenantId, new CompanyId(company), new UserId(user), job.CorrelationId)
                : ExecutionScope.ForTenant(tenantId, new UserId(user), job.CorrelationId)
            : ExecutionScope.ForTenantService(tenantId, "job:" + job.JobType, job.CorrelationId, job.CompanyId is { } c ? new CompanyId(c) : null);
        scope.ServiceProvider.GetRequiredService<IExecutionScopeAccessor>().Set(executionScope);

        var handler = scope.ServiceProvider.GetServices<IJobHandler>().SingleOrDefault(h => h.JobType == job.JobType)
            ?? throw new ErpException(new ErpError("job.handler_missing", ErrorKind.BusinessRule, "Không có handler cho job type."));
        using var payload = JsonDocument.Parse(job.Payload);
        await handler.ExecuteAsync(
            new JobContext(job.Id, job.JobType, tenant, job.CompanyId, job.InitiatedBy, job.Attempts, payload.RootElement.Clone()),
            cancellationToken).ConfigureAwait(false);
    }

    private async Task CompleteAsync(Guid tenant, ClaimedJob job, Guid token, string? errorCode, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        if (errorCode is null)
        {
            await db.ExecuteAsync(
                "UPDATE platform.job SET status = 'succeeded', completed_at = now(), lease_token = NULL, lease_until = NULL, updated_at = now() "
                + "WHERE tenant_id = @tenant AND id = @id AND lease_token = @token",
                cancellationToken,
                new SqlParam("tenant", tenant),
                new SqlParam("id", job.Id),
                new SqlParam("token", token)).ConfigureAwait(false);
        }
        else
        {
            var backoff = TimeSpan.FromSeconds(Math.Min(3600, 15 * Math.Pow(2, Math.Min(job.Attempts, 8))));
            await db.ExecuteAsync(
                "UPDATE platform.job SET status = CASE WHEN attempts >= max_attempts THEN 'dead' ELSE 'queued' END, "
                + "run_after = now() + @backoff, last_error_code = @code, lease_token = NULL, lease_until = NULL, updated_at = now() "
                + "WHERE tenant_id = @tenant AND id = @id AND lease_token = @token",
                cancellationToken,
                new SqlParam("tenant", tenant),
                new SqlParam("id", job.Id),
                new SqlParam("token", token),
                new SqlParam("backoff", backoff),
                new SqlParam("code", errorCode)).ConfigureAwait(false);
        }

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    [LoggerMessage(EventId = 3001, Level = LogLevel.Warning, Message = "Job {JobType} {JobId} thất bại")]
    private static partial void LogJobFailed(ILogger logger, string jobType, Guid jobId, Exception exception);

    private sealed record ClaimedJob(Guid Id, string JobType, Guid? CompanyId, Guid? InitiatedBy, int Attempts, int MaxAttempts, string Payload, string CorrelationId);
}
