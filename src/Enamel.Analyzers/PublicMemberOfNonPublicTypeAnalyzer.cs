using System.Collections.Concurrent;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Enamel.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class PublicMemberOfNonPublicTypeAnalyzer : DiagnosticAnalyzer
{
    internal static readonly DiagnosticDescriptor Rule = new(
        id: "ENAM0001",
        title: "Public members of non-public types should be internal",
        messageFormat: "Member '{0}' of type '{1}' should be internal",
        category: "Design",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description:
            "Public members of non-public types should be internal. " +
            "A member cannot be more visible than its containing type. " +
            "Declare the member internal, " +
            "and make it public deliberately only if its type is made public and the member should be part of the public API.",
        helpLinkUri: "https://github.com/adamralph/code-analysis/blob/main/docs/rules/ENAM0001.md");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(compilationContext =>
        {
            var forEachSymbols = new ConcurrentDictionary<ISymbol, byte>(SymbolEqualityComparer.Default);
            var candidates = new ConcurrentBag<(ISymbol Symbol, Diagnostic Diagnostic)>();

            compilationContext.RegisterSyntaxNodeAction(
                syntaxContext => CollectForEachSymbols(syntaxContext, forEachSymbols),
                SyntaxKind.ForEachStatement,
                SyntaxKind.ForEachVariableStatement);

            compilationContext.RegisterSyntaxNodeAction(
                syntaxContext => AnalyzeMember(syntaxContext, candidates),
                SyntaxKind.MethodDeclaration,
                SyntaxKind.ConstructorDeclaration,
                SyntaxKind.OperatorDeclaration,
                SyntaxKind.ConversionOperatorDeclaration,
                SyntaxKind.PropertyDeclaration,
                SyntaxKind.IndexerDeclaration,
                SyntaxKind.EventDeclaration);

            compilationContext.RegisterSyntaxNodeAction(
                syntaxContext => AnalyzeField(syntaxContext, candidates),
                SyntaxKind.VariableDeclarator);

            compilationContext.RegisterSyntaxNodeAction(
                syntaxContext => AnalyzeType(syntaxContext, candidates),
                SyntaxKind.ClassDeclaration,
                SyntaxKind.StructDeclaration,
                SyntaxKind.InterfaceDeclaration,
                SyntaxKind.EnumDeclaration,
                SyntaxKind.RecordDeclaration,
                SyntaxKind.DelegateDeclaration);

            compilationContext.RegisterCompilationEndAction(
                endContext => ReportDiagnostics(endContext, candidates, forEachSymbols));
        });
    }

    private static void CollectForEachSymbols(
        SyntaxNodeAnalysisContext context, ConcurrentDictionary<ISymbol, byte> forEachSymbols)
    {
        if (context.Node is not CommonForEachStatementSyntax statement)
        {
            return;
        }

        var info = context.SemanticModel.GetForEachStatementInfo(statement);

        if (info.GetEnumeratorMethod is { } getEnumerator && !getEnumerator.IsExtensionMethod())
        {
            _ = forEachSymbols.TryAdd(getEnumerator.OriginalDefinition, 0);
        }

        if (info.MoveNextMethod is { } moveNext)
        {
            _ = forEachSymbols.TryAdd(moveNext.OriginalDefinition, 0);
        }

        if (info.CurrentProperty is { } current)
        {
            _ = forEachSymbols.TryAdd(current.OriginalDefinition, 0);
        }
    }

    private static void AnalyzeMember(
        SyntaxNodeAnalysisContext context, ConcurrentBag<(ISymbol Symbol, Diagnostic Diagnostic)> candidates)
    {
        if (context.Node is not MemberDeclarationSyntax member ||
            !TryGetPublicToken(member.Modifiers, out var publicToken) ||
            context.SemanticModel.GetDeclaredSymbol(member, context.CancellationToken) is not { } symbol)
        {
            return;
        }

        Analyze(symbol, publicToken, candidates);
    }

    private static void AnalyzeField(
        SyntaxNodeAnalysisContext context, ConcurrentBag<(ISymbol Symbol, Diagnostic Diagnostic)> candidates)
    {
        if (context.Node is not VariableDeclaratorSyntax variable ||
            variable.Parent?.Parent is not BaseFieldDeclarationSyntax field ||
            !TryGetPublicToken(field.Modifiers, out var publicToken) ||
            context.SemanticModel.GetDeclaredSymbol(variable, context.CancellationToken) is not { } symbol)
        {
            return;
        }

        Analyze(symbol, publicToken, candidates);
    }

    private static void AnalyzeType(
        SyntaxNodeAnalysisContext context, ConcurrentBag<(ISymbol Symbol, Diagnostic Diagnostic)> candidates)
    {
        if (context.Node is not MemberDeclarationSyntax declaration ||
            !TryGetPublicToken(declaration.Modifiers, out var publicToken) ||
            context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken) is not
                INamedTypeSymbol { ContainingType: { } containingType } symbol)
        {
            return;
        }

        Analyze(symbol, publicToken, candidates, containingType);
    }

    private static bool TryGetPublicToken(SyntaxTokenList modifiers, out SyntaxToken publicToken)
    {
        foreach (var modifier in modifiers)
        {
            if (!modifier.IsKind(SyntaxKind.PublicKeyword))
            {
                continue;
            }

            publicToken = modifier;
            return true;
        }

        publicToken = default;
        return false;
    }

    private static void Analyze(
        ISymbol symbol,
        SyntaxToken publicToken,
        ConcurrentBag<(ISymbol Symbol, Diagnostic Diagnostic)> candidates,
        INamedTypeSymbol? containingTypeOverride = null)
    {
        if ((containingTypeOverride ?? symbol.ContainingType) is not { } containingType ||
            containingType.IsVisibleOutsideAssembly() ||
            symbol is IMethodSymbol { MethodKind: MethodKind.UserDefinedOperator or MethodKind.Conversion } ||
            symbol is IMethodSymbol { ContainingType.TypeKind: TypeKind.Struct, MethodKind: MethodKind.Constructor, Parameters.Length: 0 } ||
            symbol.IsNonSealedRecordCopyConstructor() ||
            symbol.IsRequiredAttributeMember(containingType) ||
            symbol.HasHttpMethodAttribute() ||
            symbol.ImplementsInterface(containingType) ||
            symbol.OverridesPublicBaseMember())
        {
            return;
        }

        candidates.Add((symbol, Diagnostic.Create(Rule, publicToken.GetLocation(), symbol.Name, containingType.Name)));
    }

    private static void ReportDiagnostics(
        CompilationAnalysisContext context,
        ConcurrentBag<(ISymbol Symbol, Diagnostic Diagnostic)> candidates,
        ConcurrentDictionary<ISymbol, byte> forEachSymbols)
    {
        foreach (var (symbol, diagnostic) in candidates)
        {
            if (!forEachSymbols.ContainsKey(symbol.OriginalDefinition))
            {
                context.ReportDiagnostic(diagnostic);
            }
        }
    }
}
