using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Enamel;

internal static class SyntaxExtensions
{
    internal static SyntaxTokenList Replace(this SyntaxTokenList tokens, SyntaxKind oldKind, params SyntaxKind[] newKinds)
    {
        var result = new List<SyntaxToken>();

        foreach (var token in tokens)
        {
            if (!token.IsKind(oldKind))
            {
                result.Add(token);
                continue;
            }

            for (var i = 0; i < newKinds.Length; i++)
            {
                var leadingTrivia = i == 0 ? token.LeadingTrivia : SyntaxTriviaList.Empty;
                var trailingTrivia = i == newKinds.Length - 1 ? token.TrailingTrivia : SyntaxFactory.TriviaList(SyntaxFactory.Space);
                result.Add(SyntaxFactory.Token(leadingTrivia, newKinds[i], trailingTrivia));
            }
        }

        return SyntaxFactory.TokenList(result);
    }

    internal static SyntaxTokenList Remove(this SyntaxTokenList tokens, params SyntaxKind[] kinds) =>
        SyntaxFactory.TokenList(tokens.Where(token => !kinds.Any(kind => token.IsKind(kind))));
}
