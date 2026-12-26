using System.Collections.Immutable;
using System.Composition;
using Enamel.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Enamel;

[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(PublicMemberOfNonPublicTypeCodeFixProvider)), Shared]
internal sealed class PublicMemberOfNonPublicTypeCodeFixProvider : CodeFixProvider
{
    public override ImmutableArray<string> FixableDiagnosticIds { get; } =
        ImmutableArray.Create(PublicMemberOfNonPublicTypeAnalyzer.Rule.Id);

    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        if (await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false) is not { } root)
        {
            return;
        }

        var token = root.FindToken(context.Span.Start);

        if (!token.IsKind(SyntaxKind.PublicKeyword))
        {
            return;
        }

        if (token.Parent is not MemberDeclarationSyntax declaration)
        {
            return;
        }

        context.RegisterCodeFix(
            CodeAction.Create(
                "Make internal",
                ct => FixAsync(context.Document, declaration, ct),
                $"{PublicMemberOfNonPublicTypeAnalyzer.Rule.Id}.MakeInternal"),
            context.Diagnostics);
    }

    private static async Task<Solution> FixAsync(Document document, MemberDeclarationSyntax declaration, Ct ct)
    {
        if (await GetSymbolAsync(document, declaration, ct).ConfigureAwait(false) is not { } symbol)
        {
            return document.Project.Solution;
        }

        var solution = document.Project.Solution;

        foreach (var reference in symbol.DeclaringSyntaxReferences
            .OrderBy(item => item.SyntaxTree.FilePath, StringComparer.Ordinal)
            .ThenByDescending(item => item.Span.Start))
        {
            if (await FindDocumentAsync(solution, reference.SyntaxTree, ct).ConfigureAwait(false) is not { } referenceDocument ||
                await referenceDocument.GetSyntaxRootAsync(ct).ConfigureAwait(false) is not { } root ||
                root.FindNode(reference.Span).FirstAncestorOrSelf<MemberDeclarationSyntax>() is not { } rootDeclaration)
            {
                return document.Project.Solution;
            }

            solution = referenceDocument.WithSyntaxRoot(root.ReplaceNode(rootDeclaration, Fix(rootDeclaration))).Project.Solution;
        }

        return solution;
    }

    private static async Task<ISymbol?> GetSymbolAsync(Document document, MemberDeclarationSyntax declaration, Ct ct) =>
        await document.GetSemanticModelAsync(ct).ConfigureAwait(false) is not { } model
            ? null
            : declaration switch
            {
                FieldDeclarationSyntax field => model.GetDeclaredSymbol(field.Declaration.Variables[0], ct),
                EventFieldDeclarationSyntax eventField => model.GetDeclaredSymbol(eventField.Declaration.Variables[0], ct),
                _ => model.GetDeclaredSymbol(declaration, ct)
            };

    private static async Task<Document?> FindDocumentAsync(Solution solution, SyntaxTree tree, Ct ct)
    {
        foreach (var project in solution.Projects)
        {
            foreach (var document in project.Documents)
            {
                if (await document.GetSyntaxTreeAsync(ct).ConfigureAwait(false) == tree)
                {
                    return document;
                }
            }
        }

        return null;
    }

    private static MemberDeclarationSyntax Fix(MemberDeclarationSyntax declaration)
    {
        var changed = declaration.WithModifiers(
            declaration.Modifiers.Replace(SyntaxKind.PublicKeyword, SyntaxKind.InternalKeyword));

        return changed switch
        {
            PropertyDeclarationSyntax property => property.WithAccessorList(Fix(property.AccessorList)),
            IndexerDeclarationSyntax indexer => indexer.WithAccessorList(Fix(indexer.AccessorList)),
            EventDeclarationSyntax @event => @event.WithAccessorList(Fix(@event.AccessorList)),
            _ => changed,
        };
    }

    private static AccessorListSyntax? Fix(AccessorListSyntax? accessors) =>
        accessors?.WithAccessors(
            SyntaxFactory.List(
                accessors.Accessors.Select(accessor => accessor.WithModifiers(FixAccessorModifiers(accessor.Modifiers)))));

    private static SyntaxTokenList FixAccessorModifiers(SyntaxTokenList modifiers) =>
        modifiers.Any(SyntaxKind.PrivateKeyword)
            ? modifiers
            : modifiers.Any(SyntaxKind.ProtectedKeyword)
                ? modifiers.Any(SyntaxKind.InternalKeyword)
                    ? modifiers.Remove(SyntaxKind.ProtectedKeyword, SyntaxKind.InternalKeyword)
                    : modifiers.Replace(SyntaxKind.ProtectedKeyword, SyntaxKind.PrivateKeyword, SyntaxKind.ProtectedKeyword)
                : modifiers.Any(SyntaxKind.InternalKeyword)
                    ? modifiers.Remove(SyntaxKind.InternalKeyword)
                    : modifiers;
}
