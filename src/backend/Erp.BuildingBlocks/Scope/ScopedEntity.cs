namespace Erp.BuildingBlocks.Scope;

/// <summary>Entity company-scoped: Infrastructure gắn global query filter tenant + company (lớp phòng thủ cùng RLS).</summary>
public interface ICompanyScopedEntity
{
    Guid TenantId { get; }

    Guid CompanyId { get; }
}
