namespace Erp.BuildingBlocks.Traceability;

/// <summary>
/// Gắn ID capability của catalog (vd <c>[Capability("FIN-03")]</c>) lên handler/endpoint/entity config/job để
/// traceability H1-08 đọc được. ID phải tồn tại trong plans/ERP-FUNCTION-CATALOG.md.
/// </summary>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface | AttributeTargets.Method | AttributeTargets.Assembly,
    AllowMultiple = true,
    Inherited = false)]
public sealed class CapabilityAttribute(string id) : Attribute
{
    public string Id { get; } = id;
}
