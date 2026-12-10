using System.Text.Json;

namespace Erp.Core.Platform.Jobs;

/// <summary>Job durable (OPS-05 lát S1) chạy bằng quyền actor khởi tạo hoặc service identity có scope cố định.</summary>
public sealed record JobRequest(string JobType, Guid? CompanyId, JsonElement Payload, string? DedupKey, DateTimeOffset? RunAfter = null, int MaxAttempts = 5);

public sealed record JobContext(Guid JobId, string JobType, Guid TenantId, Guid? CompanyId, Guid? InitiatedBy, int Attempt, JsonElement Payload);

public interface IJobScheduler
{
    /// <summary>Ghi job trong transaction hiện hành; dedup_key trùng trả job id cũ.</summary>
    Task<Guid> ScheduleAsync(JobRequest request, CancellationToken cancellationToken);
}

/// <summary>Handler job: idempotent theo JobId (retry có thể chạy lại sau lease hết hạn).</summary>
public interface IJobHandler
{
    string JobType { get; }

    Task ExecuteAsync(JobContext context, CancellationToken cancellationToken);
}
