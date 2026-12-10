using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Erp.Analyzers
{
    /// <summary>ERP0003 (IgnoreQueryFilters) và ERP0004 (raw SQL không hằng số) — H1-04.</summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class DataAccessAnalyzer : DiagnosticAnalyzer
    {
        private static readonly ImmutableHashSet<string> RawSqlMethods =
            ImmutableHashSet.Create("FromSqlRaw", "ExecuteSqlRaw", "ExecuteSqlRawAsync", "SqlQueryRaw");

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
            ImmutableArray.Create(Descriptors.IgnoreQueryFilters, Descriptors.NonConstantRawSql);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
            context.RegisterOperationAction(AnalyzeObjectCreation, OperationKind.ObjectCreation);
            context.RegisterOperationAction(AnalyzeAssignment, OperationKind.SimpleAssignment);
        }

        private static void AnalyzeInvocation(OperationAnalysisContext context)
        {
            var invocation = (IInvocationOperation)context.Operation;
            var method = invocation.TargetMethod;
            var ns = AnalyzerHelpers.Namespace(method.ContainingType);

            if (method.Name == "IgnoreQueryFilters" && ns.StartsWith("Microsoft.EntityFrameworkCore", System.StringComparison.Ordinal))
            {
                if (!AnalyzerHelpers.IsAllowlisted(context.ContainingSymbol))
                {
                    context.ReportDiagnostic(Diagnostic.Create(Descriptors.IgnoreQueryFilters, invocation.Syntax.GetLocation()));
                }

                return;
            }

            if (RawSqlMethods.Contains(method.Name) && ns.StartsWith("Microsoft.EntityFrameworkCore", System.StringComparison.Ordinal))
            {
                var sql = invocation.Arguments.FirstOrDefault(a => a.Parameter?.Type.SpecialType == SpecialType.System_String);
                Check(context, sql?.Value, method.Name);
                return;
            }

            // Tham số đánh dấu [ConstantSql] trong helper SQL nội bộ phải nhận hằng số ở call site.
            foreach (var argument in invocation.Arguments)
            {
                if (argument.Parameter is { Type.SpecialType: SpecialType.System_String } p
                    && p.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "Erp.BuildingBlocks.Analysis.ConstantSqlAttribute"))
                {
                    Check(context, argument.Value, method.Name);
                }
            }
        }

        private static void AnalyzeObjectCreation(OperationAnalysisContext context)
        {
            var creation = (IObjectCreationOperation)context.Operation;
            var type = creation.Type;
            if (type is null || !IsDbCommandType(type))
            {
                return;
            }

            var sql = creation.Arguments.FirstOrDefault(a => a.Parameter?.Type.SpecialType == SpecialType.System_String);
            Check(context, sql?.Value, type.Name);
        }

        private static void AnalyzeAssignment(OperationAnalysisContext context)
        {
            var assignment = (ISimpleAssignmentOperation)context.Operation;
            if (assignment.Target is IPropertyReferenceOperation { Property.Name: "CommandText" } property
                && property.Property.ContainingType is { } owner
                && (IsDbCommandType(owner) || owner.ToDisplayString() == "System.Data.IDbCommand"))
            {
                Check(context, assignment.Value, "CommandText");
            }
        }

        /// <summary>Hằng số, toán tử ?: giữa các hằng, hoặc chuyển tiếp tham số đã đánh dấu [ConstantSql].</summary>
        private static bool IsConstantSql(IOperation value)
        {
            var unwrapped = value is IConversionOperation conversion ? conversion.Operand : value;
            if (unwrapped.ConstantValue.HasValue)
            {
                return true;
            }

            if (unwrapped is IConditionalOperation conditional && conditional.WhenFalse is not null)
            {
                return IsConstantSql(conditional.WhenTrue) && IsConstantSql(conditional.WhenFalse);
            }

            return unwrapped is IParameterReferenceOperation parameter
                && parameter.Parameter.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "Erp.BuildingBlocks.Analysis.ConstantSqlAttribute");
        }

        private static bool IsDbCommandType(ITypeSymbol type)
        {
            for (var t = type; t is not null; t = t.BaseType)
            {
                var name = t.ToDisplayString();
                if (name == "System.Data.Common.DbCommand" || name == "System.Data.Common.DbBatchCommand")
                {
                    return true;
                }
            }

            return false;
        }

        private static void Check(OperationAnalysisContext context, IOperation? value, string what)
        {
            if (value is null)
            {
                return;
            }

            if (IsConstantSql(value) || AnalyzerHelpers.IsAllowlisted(context.ContainingSymbol))
            {
                return;
            }

            context.ReportDiagnostic(Diagnostic.Create(Descriptors.NonConstantRawSql, value.Syntax.GetLocation(), what));
        }
    }
}
