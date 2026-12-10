namespace Erp.Infrastructure;

/// <summary>Tùy chọn hạ tầng; giá trị thật lấy từ environment/secret manager, không commit vào repo.</summary>
public sealed class ErpInfrastructureOptions
{
    /// <summary>Connection string runtime (role erp_app/erp_worker qua PgBouncer transaction mode). Bắt buộc khi chạy.</summary>
    public string? ConnectionString { get; set; }

    /// <summary>Cell id của deployment này; tenant không thuộc cell → 404.</summary>
    public string CellId { get; set; } = "cell-local";

    public TimeSpan IdempotencyLease { get; set; } = TimeSpan.FromSeconds(30);

    public TimeSpan IdempotencyRetention { get; set; } = TimeSpan.FromDays(7);

    public TimeSpan OutboxLease { get; set; } = TimeSpan.FromSeconds(30);

    public int OutboxBatchSize { get; set; } = 50;

    public int OutboxMaxAttempts { get; set; } = 20;

    public TimeSpan JobLease { get; set; } = TimeSpan.FromMinutes(5);

    public int JobBatchSize { get; set; } = 20;
}
