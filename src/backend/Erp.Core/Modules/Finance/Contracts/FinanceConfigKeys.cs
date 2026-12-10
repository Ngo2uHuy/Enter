using Erp.Core.Platform.Configuration;

namespace Erp.Core.Modules.Finance.Contracts;

public static class FinanceConfigKeys
{
    /// <summary>Series nội bộ, không phải số HĐĐT thuộc TAX-12/provider.</summary>
    public static readonly ConfigKey<string> JournalNumberSeries = new("finance.journal.number_series", 1, "BT",
        new HashSet<ConfigScopeType> { ConfigScopeType.Tenant, ConfigScopeType.Company }, true)
    {
        Validator = static value => value.Length is >= 1 and <= 10 && value.All(char.IsAsciiLetterOrDigit),
    };
}

public sealed class FinanceConfigurationModule : IConfigModule
{
    public IEnumerable<ConfigDefinition> Definitions =>
    [new ConfigDefinition<string>(FinanceConfigKeys.JournalNumberSeries, "Ký hiệu cấp số bút toán nội bộ", "finance")];
}
