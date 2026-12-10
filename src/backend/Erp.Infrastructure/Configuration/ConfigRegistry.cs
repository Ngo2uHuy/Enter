using System.Text.Json;
using Erp.Core.Platform.Configuration;

namespace Erp.Infrastructure.Configuration;

/// <summary>??c trong transaction do caller m?; catalog/guardrail lu?n ???c ki?m, kh?ng cache gi? tr? nh?y c?m.</summary>
public sealed class ConfigRegistry(ConfigCatalog catalog, IConfigChangeStore store) : IConfigRegistry
{
    public async Task<T> GetEffectiveAsync<T>(ConfigKey<T> key, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(key);
        catalog.Require(key);
        var result = await store.ResolveAsync(catalog.Get(key.Key), cancellationToken).ConfigureAwait(false);
        return result.Value.Deserialize<T>(ConfigJson.Options)!;
    }
}
