using Erp.BuildingBlocks.Time;

namespace Erp.BuildingBlocks.Ids;

/// <summary>UUIDv7 sinh ở app (ADR-013); ID không đoán được không thay authorization.</summary>
public interface IIdGenerator
{
    Guid NewId();
}

public sealed class UuidV7Generator(IClock clock) : IIdGenerator
{
    public Guid NewId() => Guid.CreateVersion7(clock.UtcNow);
}
