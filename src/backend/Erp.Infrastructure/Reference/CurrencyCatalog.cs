using Erp.BuildingBlocks.Numerics;
using Erp.Core.Platform.Reference;
using Erp.Infrastructure.Persistence;

namespace Erp.Infrastructure.Reference;

/// <summary>Đọc platform.currency trong transaction hiện hành; cache theo DI scope (dữ liệu chuẩn ISO, control-plane).</summary>
public sealed class CurrencyCatalog(ErpDbContext db) : ICurrencyCatalog
{
    private readonly Dictionary<string, Currency?> _cache = new(StringComparer.Ordinal);

    public async Task<Currency?> FindAsync(string code, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(code))
        {
            return null;
        }

        if (_cache.TryGetValue(code, out var cached))
        {
            return cached;
        }

        var currency = await db.QuerySingleOrDefaultAsync(
            "SELECT code, minor_unit FROM platform.currency WHERE code = @code AND active",
            r => new Currency(r.GetString(0), (int)r.GetInt64(1)),
            cancellationToken,
            new SqlParam("code", code)).ConfigureAwait(false);
        _cache[code] = currency;
        return currency;
    }
}
