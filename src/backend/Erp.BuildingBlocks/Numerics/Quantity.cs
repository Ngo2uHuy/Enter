namespace Erp.BuildingBlocks.Numerics;

/// <summary>Số lượng decimal kèm UOM; precision theo UOM/item (MDM-03), storage numeric(28,8).</summary>
public readonly record struct Quantity(decimal Value, string UomCode)
{
    public bool IsZero => Value == 0m;
}
