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
    private const string UnsealedComment = "// unsealed";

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

        void Register(string title, string key, Func<TypeDeclarationSyntax, Ct, TypeDeclarationSyntax> fix) =>
            context.RegisterCodeFix(
                CodeAction.Create(
                    title,
                    ct => Task.FromResult(context.Document.WithSyntaxRoot(root.ReplaceNode(declaration, fix(declaration, ct)))),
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

    private static TypeDeclarationSyntax Seal(TypeDeclarationSyntax declaration, Ct _)
    {
        var (insertionIndex, nextToken) = GetInsertionPoint(declaration);
        var sealedToken = SyntaxFactory.Token(SyntaxKind.SealedKeyword).WithTrailingTrivia(SyntaxFactory.Space);

        if (insertionIndex == 0)
        {
            declaration = declaration.ReplaceToken(nextToken, nextToken.WithLeadingTrivia(default(SyntaxTriviaList)));
            sealedToken = sealedToken.WithLeadingTrivia(nextToken.LeadingTrivia);
        }

        return declaration.WithModifiers(declaration.Modifiers.Insert(insertionIndex, sealedToken));
    }

    private static TypeDeclarationSyntax Unseal(TypeDeclarationSyntax declaration, Ct ct)
    {
        var (insertionIndex, nextToken) = GetInsertionPoint(declaration);

        for (var i = insertionIndex - 1; i >= 0; i--)
        {
            var modifier = declaration.Modifiers[i];
            if (modifier.HasEndOfLineBetween(nextToken))
            {
                break;
            }

            nextToken = modifier;
        }

        var newLine = declaration.SyntaxTree.GetNewLine(ct);
        var indentation = nextToken.LeadingTrivia.GetTrailingWhitespace();
        var trivia = new List<SyntaxTrivia>();

        for (var i = 0; i < nextToken.LeadingTrivia.Count - (indentation.HasValue ? 1 : 0); i++)
        {
            trivia.Add(nextToken.LeadingTrivia[i]);
        }

        if (!nextToken.StartsLine())
        {
            trivia.Add(SyntaxFactory.EndOfLine(newLine));
        }

        if (indentation.HasValue)
        {
            trivia.Add(indentation.Value);
        }

        trivia.Add(SyntaxFactory.Comment(UnsealedComment));
        trivia.Add(SyntaxFactory.EndOfLine(newLine));

        if (indentation.HasValue)
        {
            trivia.Add(indentation.Value);
        }

        return declaration.ReplaceToken(nextToken, nextToken.WithLeadingTrivia(SyntaxFactory.TriviaList(trivia)));
    }

    private static (int ModifiersIndex, SyntaxToken NextToken) GetInsertionPoint(TypeDeclarationSyntax declaration)
    {
        for (var i = 0; i < declaration.Modifiers.Count; i++)
        {
            if (declaration.Modifiers[i].IsKind(SyntaxKind.UnsafeKeyword) ||
                declaration.Modifiers[i].IsKind(SyntaxKind.PartialKeyword))
            {
                return (i, declaration.Modifiers[i]);
            }
        }

        return (declaration.Modifiers.Count, declaration.Keyword);
    }
}
