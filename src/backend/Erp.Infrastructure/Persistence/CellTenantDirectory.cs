using Erp.BuildingBlocks.Scope;
using Microsoft.EntityFrameworkCore;

namespace Erp.Infrastructure.Persistence;

/// <summary>
/// Danh sách tenant active của cell từ placement (control-plane). Worker dùng để mở transaction theo từng tenant;
/// không có tenant-null fallback hay BYPASSRLS để quét cả cell (ARCH §5.1).
/// </summary>
public sealed class CellTenantDirectory(ErpDbContext db, IExecutionScopeAccessor scopeAccessor, ErpInfrastructureOptions options)
{
    public async Task<IReadOnlyList<Guid>> ListActiveTenantsAsync(Guid? afterTenantId, int limit, CancellationToken cancellationToken)
    {
        if (scopeAccessor.Current.Kind != ScopeKind.Cell)
        {
            throw new InvalidOperationException("Chỉ scope Cell được liệt kê placement.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var tenants = await db.QueryAsync(
            "SELECT p.tenant_id FROM platform.tenant_placement p JOIN platform.tenant t ON t.id = p.tenant_id "
            + "WHERE p.cell_id = @cell AND p.state = 'active' AND t.state = 'active' AND (@after::uuid IS NULL OR p.tenant_id > @after) "
            + "ORDER BY p.tenant_id LIMIT @limit",
            r => r.GetGuid(0),
            cancellationToken,
            new SqlParam("cell", options.CellId),
            SqlParam.Uuid("after", afterTenantId),
            new SqlParam("limit", limit)).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return tenants;
    }
}
