namespace Erp.BuildingBlocks.Scope;

public enum ScopeKind
{
    /// <summary>Lệnh/truy vấn trong một company của tenant.</summary>
    Company,

    /// <summary>Dữ liệu tenant-shared (master dùng chung, membership).</summary>
    Tenant,

    /// <summary>Worker/control-plane của một cell: chỉ đọc placement/job registry, không đọc dữ liệu nghiệp vụ.</summary>
    Cell,
}

/// <summary>
/// Phạm vi thực thi đã được server xác minh (membership/placement). Mọi truy cập DB lấy context RLS từ đây;
/// không dựng từ giá trị browser gửi lên.
/// </summary>
public sealed record ExecutionScope
{
    private ExecutionScope(ScopeKind kind, TenantId? tenant, CompanyId? company, UserId? user, string? clientId, string? cellId, string correlationId)
    {
        Kind = kind;
        Tenant = tenant;
        Company = company;
        User = user;
        ClientId = clientId;
        CellId = cellId;
        CorrelationId = correlationId;
    }

    public ScopeKind Kind { get; }
    public TenantId? Tenant { get; }
    public CompanyId? Company { get; }
    public UserId? User { get; }

    /// <summary>OAuth client/partner hoặc service identity; null với phiên người dùng qua BFF.</summary>
    public string? ClientId { get; }
    public string? CellId { get; }
    public string CorrelationId { get; }

    public TenantId RequiredTenant => Tenant ?? throw ScopeMissing("tenant");
    public CompanyId RequiredCompany => Company ?? throw ScopeMissing("company");
    public UserId RequiredUser => User ?? throw ScopeMissing("user");

    /// <summary>Principal dùng cho scope idempotency: user hoặc client.</summary>
    public string PrincipalKey => User?.ToString() ?? ClientId ?? throw ScopeMissing("principal");

    public static ExecutionScope ForCompany(TenantId tenant, CompanyId company, UserId user, string correlationId, string? clientId = null)
        => new(ScopeKind.Company, tenant, company, user, clientId, null, correlationId);

    public static ExecutionScope ForTenant(TenantId tenant, UserId user, string correlationId, string? clientId = null)
        => new(ScopeKind.Tenant, tenant, null, user, clientId, null, correlationId);

    /// <summary>Service identity của worker xử lý một tenant cụ thể lấy từ placement registry.</summary>
    public static ExecutionScope ForTenantService(TenantId tenant, string serviceClientId, string correlationId, CompanyId? company = null)
        => new(company is null ? ScopeKind.Tenant : ScopeKind.Company, tenant, company, null, serviceClientId, null, correlationId);

    public static ExecutionScope ForCell(string cellId, string serviceClientId, string correlationId)
        => new(ScopeKind.Cell, null, null, null, serviceClientId, cellId, correlationId);

    private static Errors.ErpException ScopeMissing(string part)
        => new(Errors.PlatformErrors.ScopeMissing(part));
}
