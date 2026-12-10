using Microsoft.CodeAnalysis;

namespace Erp.Analyzers
{
    internal static class Descriptors
    {
        private const string Category = "ErpArchitecture";

        public static readonly DiagnosticDescriptor FloatingPointMoney = new DiagnosticDescriptor(
            "ERP0001",
            "Tiền/số lượng/tỷ giá không dùng double/float",
            "{0}: dùng decimal (hoặc Money/Quantity/ExchangeRate) thay double/float (H1-03)",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor RoundingOutsidePolicy = new DiagnosticDescriptor(
            "ERP0002",
            "Làm tròn decimal phải qua RoundingPolicy",
            "Gọi {0} trực tiếp trên decimal; dùng Erp.BuildingBlocks.Numerics.RoundingPolicy (H1-03)",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor IgnoreQueryFilters = new DiagnosticDescriptor(
            "ERP0003",
            "IgnoreQueryFilters ngoài allowlist",
            "IgnoreQueryFilters bỏ qua filter scope; chỉ dùng trong method/type có [AllowlistedBypass(\"lý do\")] đã review (H1-04)",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor NonConstantRawSql = new DiagnosticDescriptor(
            "ERP0004",
            "Raw SQL phải là hằng số và parameterized",
            "{0} nhận SQL không phải hằng số (interpolation/nối chuỗi); dùng FromSql/ExecuteSql/SqlQuery với FormattableString hoặc SQL hằng + parameter (H1-04)",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        public static readonly DiagnosticDescriptor ForbiddenLayerDependency = new DiagnosticDescriptor(
            "ERP0005",
            "Vi phạm hướng phụ thuộc layer",
            "{0} không được tham chiếu {1} (BLUEPRINT §2.1: hướng phụ thuộc layer và Core/BuildingBlocks không phụ thuộc ASP.NET/EF/provider SDK) (H1-05)",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            customTags: WellKnownDiagnosticTags.CompilationEnd);

        public static readonly DiagnosticDescriptor CrossModuleInternal = new DiagnosticDescriptor(
            "ERP0006",
            "Tham chiếu nội bộ module khác",
            "{0} tham chiếu '{1}' thuộc nội bộ module {2}; chỉ được dùng namespace {2}.Contracts (H1-05)",
            Category,
            DiagnosticSeverity.Error,
            isEnabledByDefault: true);
    }
}
