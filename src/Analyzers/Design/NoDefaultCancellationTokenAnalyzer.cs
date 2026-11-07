using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Analyzers.Design;

/// <summary>A defaulted token lets a caller forget it; without the default, forgetting it doesn't compile.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NoDefaultCancellationTokenAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "APP0001";

    private static readonly DiagnosticDescriptor _rule = new(
        DiagnosticId,
        title: "CancellationToken parameters have no default value",
        messageFormat: "Remove the default value of '{0}': every caller passes a CancellationToken",
        category: "Design",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [_rule];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            if (start.Compilation.GetTypeByMetadataName("System.Threading.CancellationToken") is { } token)
            {
                // Syntax, not symbols: also covers local functions, lambdas and primary constructors.
                start.RegisterSyntaxNodeAction(node => Analyze(node, token), SyntaxKind.Parameter);
            }
        });
    }

    private static void Analyze(SyntaxNodeAnalysisContext context, INamedTypeSymbol token)
    {
        var parameter = (ParameterSyntax)context.Node;
        if (parameter.Default is null || parameter.Type is null)
        {
            return;
        }

        var type = context.SemanticModel.GetTypeInfo(parameter.Type, context.CancellationToken).Type;
        // CancellationToken? = null is a default too.
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
        {
            type = nullable.TypeArguments[0];
        }

        if (SymbolEqualityComparer.Default.Equals(type, token))
        {
            context.ReportDiagnostic(Diagnostic.Create(_rule, parameter.Default.GetLocation(), parameter.Identifier.Text));
        }
    }
}
