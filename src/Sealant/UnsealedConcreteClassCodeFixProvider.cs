using System.Collections.Immutable;
using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FindSymbols;
using Sealant.Analyzers;

namespace Sealant;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(UnsealedConcreteClassCodeFixProvider)), Shared]
internal sealed class UnsealedConcreteClassCodeFixProvider : CodeFixProvider
{
    public override ImmutableArray<string> FixableDiagnosticIds { get; } =
        ImmutableArray.Create(UnsealedConcreteClassAnalyzer.Rule.Id);

    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        if (await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false) is not { } root)
        {
            return;
        }

        if (root.FindNode(context.Span).FirstAncestorOrSelf<TypeDeclarationSyntax>() is not { } declaration)
        {
            return;
        }

        if (await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false) is not { } model)
        {
            return;
        }

        if (model.GetDeclaredSymbol(declaration, context.CancellationToken) is not { } type)
        {
            return;
        }

        var derivedTypes = await SymbolFinder.FindDerivedClassesAsync(
            type, context.Document.Project.Solution, transitive: false, cancellationToken: context.CancellationToken).ConfigureAwait(false);

        void Register(string title, string key, Func<SyntaxNode, TypeDeclarationSyntax, Ct, SyntaxNode> fix) =>
            context.RegisterCodeFix(
                CodeAction.Create(
                    title,
                    ct => Task.FromResult(context.Document.WithSyntaxRoot(fix(root, declaration, ct))),
                    $"{UnsealedConcreteClassAnalyzer.Rule.Id}.{key}"),
                context.Diagnostics);

        if (derivedTypes.Any())
        {
            Register("Mark class as unsealed (has derived classes)", "Unseal.DerivedTypes", Unseal);
        }
        else if (type.HasNewVirtualMembers())
        {
            Register("Mark class as unsealed (has new virtual members)", "Unseal.NewVirtualMembers", Unseal);
        }
        else
        {
            Register("Seal class", "Seal", Seal);
            Register("Mark class as unsealed", "Unseal", Unseal);
        }
    }

    private static SyntaxNode Seal(SyntaxNode root, TypeDeclarationSyntax declaration, Ct ct)
    {
        var (nextToken, nextTokenIndex) = GetInsertionPoint(declaration);
        var @sealed = SyntaxFactory.Token(SyntaxKind.SealedKeyword).WithTrailingTrivia(SyntaxFactory.Space);
        var newDeclaration = declaration;

        if (nextTokenIndex == 0)
        {
            @sealed = @sealed.WithLeadingTrivia(nextToken.LeadingTrivia);
            newDeclaration = declaration.ReplaceToken(nextToken, nextToken.WithLeadingTrivia(SyntaxTriviaList.Empty));
        }

        return root.ReplaceNode(
            declaration, newDeclaration.WithModifiers(newDeclaration.Modifiers.Insert(nextTokenIndex, @sealed)));
    }

    private static SyntaxNode Unseal(SyntaxNode root, TypeDeclarationSyntax declaration, Ct ct)
    {
        var (nextToken, nextTokenIndex) = GetInsertionPoint(declaration);

        for (var i = nextTokenIndex - 1; i >= 0; i--)
        {
            var modifier = declaration.Modifiers[i];
            if (modifier.HasEndOfLineBetween(nextToken))
            {
                break;
            }

            nextToken = modifier;
        }

        var nextTokenStartsLine = nextToken.StartsLine();
        var nextTokenIndentation = nextToken.LeadingTrivia.GetTrailingWhitespace();
        var indentation = nextTokenStartsLine ? nextTokenIndentation : declaration.SyntaxTree.GetLineIndentation(nextToken.SpanStart, ct);
        var trivia = nextToken.LeadingTrivia.Take(nextToken.LeadingTrivia.Count - nextTokenIndentation.Count).ToList();
        var endOfLine = declaration.SyntaxTree.GetEndOfLine(ct);

        if (!nextTokenStartsLine)
        {
            trivia.Add(endOfLine);
        }

        trivia.AddRange(indentation);
        trivia.Add(SyntaxFactory.Comment("// unsealed"));
        trivia.Add(endOfLine);
        trivia.AddRange(indentation);

        return nextTokenStartsLine
            ? root.ReplaceToken(nextToken, nextToken.WithLeadingTrivia(SyntaxFactory.TriviaList(trivia)))
            : root.ReplaceTokens(
                [nextToken, nextToken.GetPreviousToken()],
                (original, _) => original == nextToken
                    ? nextToken.WithLeadingTrivia(SyntaxFactory.TriviaList(trivia))
                    : original.TrimTrailingWhitespace());
    }

    private static (SyntaxToken NextToken, int NextTokenIndex) GetInsertionPoint(TypeDeclarationSyntax declaration)
    {
        for (var i = 0; i < declaration.Modifiers.Count; i++)
        {
            if (declaration.Modifiers[i].IsKind(SyntaxKind.UnsafeKeyword) ||
                declaration.Modifiers[i].IsKind(SyntaxKind.PartialKeyword))
            {
                return (declaration.Modifiers[i], i);
            }
        }

        return (declaration.Keyword, declaration.Modifiers.Count);
    }
}
