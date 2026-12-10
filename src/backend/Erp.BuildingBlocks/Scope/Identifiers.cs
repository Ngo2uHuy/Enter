namespace Erp.BuildingBlocks.Scope;

/// <summary>Định danh tenant. Giá trị đến từ route chỉ là input chưa tin cậy cho tới khi membership được xác minh.</summary>
public readonly record struct TenantId(Guid Value)
{
    public override string ToString() => Value.ToString("D");
}

/// <summary>Định danh company (pháp nhân) thuộc một tenant.</summary>
public readonly record struct CompanyId(Guid Value)
{
    public override string ToString() => Value.ToString("D");
}

/// <summary>Định danh user nội bộ ERP (không phải subject của IdP).</summary>
public readonly record struct UserId(Guid Value)
{
    public override string ToString() => Value.ToString("D");
}
