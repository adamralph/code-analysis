using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Sealant;

internal static class SyntaxExtensions
{
    public static SyntaxTrivia GetEndOfLine(this SyntaxTree tree, Ct ct)
    {
        foreach (var trivia in tree.GetRoot(ct).DescendantTrivia())
        {
            ct.ThrowIfCancellationRequested();

            if (trivia.IsKind(SyntaxKind.EndOfLineTrivia))
            {
                return trivia;
            }
        }

        return SyntaxFactory.EndOfLine("\n");
    }

    public static bool HasEndOfLineBetween(this SyntaxToken first, SyntaxToken second) =>
        first.TrailingTrivia.ContainsEndOfLine() || second.LeadingTrivia.ContainsEndOfLine();

    public static SyntaxTriviaList GetTrailingWhitespace(this SyntaxTriviaList triviaList) =>
        SyntaxFactory.TriviaList(triviaList.Skip(triviaList.GetTrailingWhitespaceStart()));

    public static SyntaxToken TrimTrailingWhitespace(this SyntaxToken token) =>
        token.WithTrailingTrivia(token.TrailingTrivia.Take(token.TrailingTrivia.GetTrailingWhitespaceStart()));

    private static int GetTrailingWhitespaceStart(this SyntaxTriviaList triviaList)
    {
        var start = triviaList.Count;

        while (start > 0 && triviaList[start - 1].IsKind(SyntaxKind.WhitespaceTrivia))
        {
            start--;
        }

        return start;
    }

    public static bool StartsLine(this SyntaxToken token)
    {
        if (token.LeadingTrivia.ContainsEndOfLine())
        {
            return true;
        }

        var previous = token.GetPreviousToken();
        return previous.IsKind(SyntaxKind.None) || previous.TrailingTrivia.ContainsEndOfLine();
    }

    public static SyntaxTriviaList GetLineIndentation(this SyntaxTree tree, int position, Ct ct)
    {
        var text = tree.GetText(ct).Lines.GetLineFromPosition(position).ToString();
        return SyntaxFactory.ParseLeadingTrivia(text.Substring(0, text.Length - text.TrimStart().Length));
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
