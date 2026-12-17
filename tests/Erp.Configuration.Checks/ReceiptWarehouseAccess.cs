using Erp.BuildingBlocks.Errors;
using Erp.Core.Platform.Governance;

namespace Erp.Core.Modules.Purchasing.Contracts;

internal sealed class ReceiptWarehouseAccess : IAbacScopeEvaluator
{
    public IReadOnlySet<Guid>? Allowed { get; set; }
    public Task<IReadOnlySet<Guid>?> GetAllowedWarehouseIdsAsync(CancellationToken ct) => Task.FromResult(Allowed);
    public Task<IReadOnlySet<Guid>?> GetAllowedOrgUnitIdsAsync(CancellationToken ct) => Task.FromResult<IReadOnlySet<Guid>?>(null);
    public Task RequireWarehouseAccessAsync(Guid id, CancellationToken ct) => Allowed is null || Allowed.Contains(id)
        ? Task.CompletedTask : Task.FromException(new ErpException(PlatformErrors.Forbidden("iam.warehouse.scope")));
    public Task RequireOrgUnitAccessAsync(Guid id, CancellationToken ct) => Task.CompletedTask;
}
