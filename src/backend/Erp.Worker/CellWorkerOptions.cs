namespace Erp.Worker;

public sealed class CellWorkerOptions
{
    public int TenantPageSize { get; set; } = 100;

    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(5);
}
