using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Erp.Analyzers
{
    /// <summary>ERP0001 (double/float cho tiền/số lượng/tỷ giá) và ERP0002 (làm tròn decimal ngoài RoundingPolicy).</summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class MoneyAnalyzer : DiagnosticAnalyzer
    {
        private const string RoundingPolicyType = "Erp.BuildingBlocks.Numerics.RoundingPolicy";

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
            ImmutableArray.Create(Descriptors.FloatingPointMoney, Descriptors.RoundingOutsidePolicy);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSymbolAction(AnalyzeMember, SymbolKind.Field, SymbolKind.Property, SymbolKind.Parameter);
            context.RegisterOperationAction(AnalyzeLocal, OperationKind.VariableDeclarator);
            context.RegisterOperationAction(AnalyzeConversion, OperationKind.Conversion);
            context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
        }

        private static void AnalyzeMember(SymbolAnalysisContext context)
        {
            var symbol = context.Symbol;
            if (symbol.IsImplicitlyDeclared && symbol is not IParameterSymbol)
            {
                return;
            }

            var type = symbol switch
            {
                IFieldSymbol f => f.Type,
                IPropertySymbol p => p.Type,
                IParameterSymbol p => p.Type,
                _ => null,
            };

            if (AnalyzerHelpers.IsFloatingPoint(type) && AnalyzerHelpers.IsMoneyLikeName(symbol.Name))
            {
                foreach (var location in symbol.Locations)
                {
                    if (location.IsInSource)
                    {
                        context.ReportDiagnostic(Diagnostic.Create(Descriptors.FloatingPointMoney, location, symbol.Name));
                    }
                }
            }
        }

        private static void AnalyzeLocal(OperationAnalysisContext context)
        {
            var declarator = (IVariableDeclaratorOperation)context.Operation;
            var local = declarator.Symbol;
            if (AnalyzerHelpers.IsFloatingPoint(local.Type) && AnalyzerHelpers.IsMoneyLikeName(local.Name))
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.FloatingPointMoney, declarator.Syntax.GetLocation(), local.Name));
            }
        }

        private static void AnalyzeConversion(OperationAnalysisContext context)
        {
            var conversion = (IConversionOperation)context.Operation;
            if (conversion.Type?.SpecialType == SpecialType.System_Decimal
                && conversion.Operand.Type is { } source
                && (source.SpecialType == SpecialType.System_Double || source.SpecialType == SpecialType.System_Single))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.FloatingPointMoney,
                    conversion.Syntax.GetLocation(),
                    "chuyển double/float sang decimal"));
            }
        }

        private static void AnalyzeInvocation(OperationAnalysisContext context)
        {
            var invocation = (IInvocationOperation)context.Operation;
            var method = invocation.TargetMethod;
            var owner = method.ContainingType?.SpecialType;
            var isMath = method.ContainingType?.ToDisplayString() == "System.Math";
            if (!(isMath || owner == SpecialType.System_Decimal))
            {
                return;
            }

            if (method.Name != "Round" && method.Name != "Truncate" && method.Name != "Floor" && method.Name != "Ceiling")
            {
                return;
            }

            if (method.Parameters.Length == 0 || method.Parameters[0].Type.SpecialType != SpecialType.System_Decimal)
            {
                return;
            }

            for (var t = context.ContainingSymbol.ContainingType; t is not null; t = t.ContainingType)
            {
                if (t.ToDisplayString() == RoundingPolicyType)
                {
                    return;
                }
            }

            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.RoundingOutsidePolicy,
                invocation.Syntax.GetLocation(),
                method.ContainingType!.Name + "." + method.Name));
        }
    }
}
