using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Jobs;
using Erp.Infrastructure.Persistence;

namespace Erp.Infrastructure.Jobs;

/// <summary>OPS-05 lát S1: job durable ghi cùng transaction nghiệp vụ; dedup_key chống tạo trùng khi retry.</summary>
[Capability("OPS-05")]
public sealed class JobScheduler(ErpDbContext db, IExecutionScopeAccessor scopeAccessor, IIdGenerator ids) : IJobScheduler
{
    public async Task<Guid> ScheduleAsync(JobRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var scope = scopeAccessor.Current;
        var id = ids.NewId();
        var inserted = await db.QuerySingleOrDefaultAsync(
            "INSERT INTO platform.job (tenant_id, id, job_type, subject_company_id, initiated_by, payload, run_after, max_attempts, dedup_key, correlation_id) "
            + "VALUES (@tenant, @id, @type, @company, @user, @payload, coalesce(@runAfter, now()), @max, @dedup, @correlation) "
            + "ON CONFLICT (tenant_id, job_type, dedup_key) WHERE dedup_key IS NOT NULL DO NOTHING RETURNING id",
            r => r.GetGuid(0),
            cancellationToken,
            new SqlParam("tenant", scope.RequiredTenant.Value),
            new SqlParam("id", id),
            new SqlParam("type", request.JobType),
            SqlParam.Uuid("company", request.CompanyId),
            SqlParam.Uuid("user", scope.User?.Value),
            SqlParam.Json("payload", request.Payload.GetRawText()),
            SqlParam.Timestamp("runAfter", request.RunAfter),
            new SqlParam("max", (long)request.MaxAttempts),
            SqlParam.Text("dedup", request.DedupKey),
            new SqlParam("correlation", scope.CorrelationId)).ConfigureAwait(false);
        if (inserted != Guid.Empty)
        {
            return inserted;
        }

        return await db.QuerySingleOrDefaultAsync(
            "SELECT id FROM platform.job WHERE tenant_id = @tenant AND job_type = @type AND dedup_key = @dedup",
            r => r.GetGuid(0),
            cancellationToken,
            new SqlParam("tenant", scope.RequiredTenant.Value),
            new SqlParam("type", request.JobType),
            SqlParam.Text("dedup", request.DedupKey)).ConfigureAwait(false);
    }
}
