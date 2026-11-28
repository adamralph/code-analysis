using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Sealant;

internal static class SyntaxExtensions
{
    public static string GetNewLine(this SyntaxTree tree, Ct ct)
    {
        foreach (var trivia in tree.GetRoot(ct).DescendantTrivia())
        {
            ct.ThrowIfCancellationRequested();

            if (trivia.IsKind(SyntaxKind.EndOfLineTrivia))
            {
                return trivia.ToString();
            }
        }

        return "\n";
    }

    public static bool HasEndOfLineBetween(this SyntaxToken first, SyntaxToken second) =>
        first.TrailingTrivia.ContainsEndOfLine() || second.LeadingTrivia.ContainsEndOfLine();

    public static SyntaxTrivia? GetTrailingWhitespace(this SyntaxTriviaList triviaList) =>
        triviaList.Count > 0 &&
        triviaList[triviaList.Count - 1] is var lastTrivia &&
        lastTrivia.IsKind(SyntaxKind.WhitespaceTrivia)
            ? lastTrivia
            : null;

    public static bool StartsLine(this SyntaxToken token)
    {
        if (token.LeadingTrivia.ContainsEndOfLine())
        {
            return true;
        }

        var previous = token.GetPreviousToken();
        return previous.IsKind(SyntaxKind.None) || previous.TrailingTrivia.ContainsEndOfLine();
    }

    private static bool ContainsEndOfLine(this SyntaxTriviaList trivia)
    {
        foreach (var item in trivia)
        {
            if (item.IsKind(SyntaxKind.EndOfLineTrivia))
            {
                return true;
            }
        }

        return false;
    }
}
