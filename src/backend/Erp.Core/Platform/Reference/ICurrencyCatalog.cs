using Erp.BuildingBlocks.Numerics;

namespace Erp.Core.Platform.Reference;

/// <summary>Danh mục ISO 4217 + minor unit (platform.currency). Không hardcode minor unit trong module.</summary>
public interface ICurrencyCatalog
{
    /// <summary>Null nếu mã không tồn tại/không active.</summary>
    Task<Currency?> FindAsync(string code, CancellationToken cancellationToken);
}
