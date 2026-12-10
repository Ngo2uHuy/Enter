namespace Erp.BuildingBlocks.Time;

/// <summary>Đồng hồ UTC tường minh; business/posting date luôn truyền riêng, không suy từ timezone máy chủ.</summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
