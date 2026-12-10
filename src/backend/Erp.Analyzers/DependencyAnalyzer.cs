using System;
using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Erp.Analyzers
{
    /// <summary>
    /// ERP0005: Core/BuildingBlocks không phụ thuộc ASP.NET/EF/Npgsql (assembly reference + symbol usage).
    /// ERP0006: code của module A (hoặc platform/Processes) chỉ dùng namespace <c>Erp.Core.Modules.B.Contracts</c> của module B.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class DependencyAnalyzer : DiagnosticAnalyzer
    {
        private static readonly string[] ForbiddenForCore = { "Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore", "Npgsql" };

        private static readonly Regex SourceModule = new Regex(@"^Erp\.(Core|Infrastructure|Api|Worker)\.Modules\.([A-Za-z0-9_]+)", RegexOptions.Compiled);
        private static readonly Regex TargetModule = new Regex(@"^Erp\.Core\.Modules\.([A-Za-z0-9_]+)(?:\.([A-Za-z0-9_]+))?", RegexOptions.Compiled);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
            ImmutableArray.Create(Descriptors.ForbiddenLayerDependency, Descriptors.CrossModuleInternal);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(start =>
            {
                var assembly = start.Compilation.AssemblyName ?? string.Empty;
                var isCoreLayer = assembly == "Erp.Core" || assembly == "Erp.BuildingBlocks";
                if (assembly.StartsWith("Erp.", StringComparison.Ordinal))
                {
                    start.RegisterCompilationEndAction(end =>
                    {
                        foreach (var reference in end.Compilation.ReferencedAssemblyNames)
                        {
                            if ((isCoreLayer && IsForbidden(reference.Name)) || IsForbiddenProjectReference(assembly, reference.Name))
                            {
                                end.ReportDiagnostic(Diagnostic.Create(Descriptors.ForbiddenLayerDependency, Location.None, assembly, reference.Name));
                            }
                        }
                    });
                }

                start.RegisterSyntaxNodeAction(c => AnalyzeName(c, isCoreLayer), SyntaxKind.IdentifierName, SyntaxKind.GenericName);
            });
        }

        private static bool IsForbidden(string name)
        {
            foreach (var prefix in ForbiddenForCore)
            {
                if (name == prefix || name.StartsWith(prefix + ".", StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsForbiddenProjectReference(string assembly, string reference)
        {
            if (!reference.StartsWith("Erp.", StringComparison.Ordinal))
            {
                return false;
            }

            switch (assembly)
            {
                case "Erp.BuildingBlocks":
                    return true;
                case "Erp.Core":
                    return reference != "Erp.BuildingBlocks";
                case "Erp.Infrastructure":
                    return reference != "Erp.BuildingBlocks" && reference != "Erp.Core";
                case "Erp.Api":
                case "Erp.Worker":
                    return reference != "Erp.BuildingBlocks" && reference != "Erp.Core" && reference != "Erp.Infrastructure";
                default:
                    return false;
            }
        }

        private static void AnalyzeName(SyntaxNodeAnalysisContext context, bool isCoreLayer)
        {
            var node = (SimpleNameSyntax)context.Node;

            // Chỉ xét tên ngoài cùng của qualified name để không báo trùng từng đoạn namespace.
            if (node.Parent is QualifiedNameSyntax q && q.Left == node)
            {
                return;
            }

            var symbol = context.SemanticModel.GetSymbolInfo(node, context.CancellationToken).Symbol;
            if (symbol is null || symbol is INamespaceSymbol || symbol is ILocalSymbol || symbol is IParameterSymbol || symbol is ITypeParameterSymbol)
            {
                return;
            }

            var targetType = symbol as INamedTypeSymbol ?? symbol.ContainingType;
            if (targetType is null)
            {
                return;
            }

            var targetNs = AnalyzerHelpers.Namespace(targetType);
            var sourceNs = AnalyzerHelpers.Namespace(context.ContainingSymbol is INamedTypeSymbol t ? t : context.ContainingSymbol?.ContainingType ?? context.ContainingSymbol);

            if (isCoreLayer && IsForbidden(targetNs))
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.ForbiddenLayerDependency, node.GetLocation(), sourceNs, targetNs));
                return;
            }

            var target = TargetModule.Match(targetNs);
            if (!target.Success)
            {
                return;
            }

            var targetModule = target.Groups[1].Value;
            var targetLayer = target.Groups[2].Success ? target.Groups[2].Value : string.Empty;
            if (targetLayer == "Contracts")
            {
                return;
            }

            var source = SourceModule.Match(sourceNs);
            if (source.Success && source.Groups[2].Value == targetModule)
            {
                return;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.CrossModuleInternal,
                node.GetLocation(),
                sourceNs.Length == 0 ? "(global)" : sourceNs,
                targetType.ToDisplayString(),
                "Erp.Core.Modules." + targetModule));
        }
    }
}
