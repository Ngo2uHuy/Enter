namespace Erp.BuildingBlocks.Analysis;

/// <summary>
/// Allowlist có review cho analyzer H1-04 (IgnoreQueryFilters / raw SQL không hằng số). Bắt buộc lý do;
/// thêm attribute này là thay đổi cần reviewer tenant-isolation duyệt.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class | AttributeTargets.Constructor, AllowMultiple = false, Inherited = false)]
public sealed class AllowlistedBypassAttribute(string reason) : Attribute
{
    public string Reason { get; } = reason;
}

/// <summary>
/// Đánh dấu tham số nhận SQL: analyzer ERP0004 bắt call site truyền hằng số (SQL tĩnh + parameter), không interpolation/nối chuỗi.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter, AllowMultiple = false, Inherited = false)]
public sealed class ConstantSqlAttribute : Attribute
{
}
