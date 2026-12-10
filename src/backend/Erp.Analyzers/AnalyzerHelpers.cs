using System;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Erp.Analyzers
{
    internal static class AnalyzerHelpers
    {
        public const string AllowlistAttribute = "Erp.BuildingBlocks.Analysis.AllowlistedBypassAttribute";

        public static string Namespace(ISymbol? symbol)
        {
            var ns = symbol?.ContainingNamespace;
            return ns is null || ns.IsGlobalNamespace ? string.Empty : ns.ToDisplayString();
        }

        /// <summary>Allowlist có lý do không rỗng trên method/property/ctor chứa hoặc type chứa.</summary>
        public static bool IsAllowlisted(ISymbol? containing)
        {
            for (var s = containing; s is not null; s = s.ContainingSymbol)
            {
                if (s is INamespaceSymbol)
                {
                    break;
                }

                foreach (var attr in s.GetAttributes())
                {
                    if (attr.AttributeClass?.ToDisplayString() == AllowlistAttribute
                        && attr.ConstructorArguments.Length == 1
                        && attr.ConstructorArguments[0].Value is string reason
                        && reason.Trim().Length >= 10)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public static bool IsFloatingPoint(ITypeSymbol? type)
        {
            switch (type)
            {
                case null:
                    return false;
                case IArrayTypeSymbol array:
                    return IsFloatingPoint(array.ElementType);
                case INamedTypeSymbol named when named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T:
                    return IsFloatingPoint(named.TypeArguments[0]);
                case INamedTypeSymbol named when named.IsGenericType && named.TypeArguments.Any(IsFloatingPoint)
                    && (named.Name.IndexOf("List", StringComparison.Ordinal) >= 0 || named.Name.IndexOf("Enumerable", StringComparison.Ordinal) >= 0 || named.Name.IndexOf("Collection", StringComparison.Ordinal) >= 0):
                    return true;
                default:
                    return type.SpecialType == SpecialType.System_Double || type.SpecialType == SpecialType.System_Single;
            }
        }

        private static readonly string[] MoneyWords =
        {
            "money", "amount", "price", "qty", "quantity", "rate", "cost", "total", "balance", "debit", "credit", "tax", "discount", "fee",
        };

        public static bool IsMoneyLikeName(string name)
        {
            var lower = name.ToLowerInvariant();
            return MoneyWords.Any(w => lower.IndexOf(w, StringComparison.Ordinal) >= 0);
        }
    }
}
