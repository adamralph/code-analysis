using Enamel;
using Enamel.Analyzers;
using Fixtures;
using Xunit;

namespace Tests;

public static class PublicMemberOfNonPublicTypeCodeFixProviderTests
{
    private static Ct Ct => TestContext.Current.CancellationToken;

    [Fact]
    public static async Task RegistersMakeInternalAction()
    {
        var actions = await new PublicMemberOfNonPublicTypeCodeFixProvider().GetCodeActionsAsync(
            new PublicMemberOfNonPublicTypeAnalyzer(), "internal class Foo { public void M() { } }", ct: Ct);

        var action = Assert.Single(actions);
        Assert.Equal("Make internal", action.Title);
        Assert.Equal("ENAM0001.MakeInternal", action.EquivalenceKey);
    }

    [Theory]
    [InlineData(
        "internal class Foo { public void M() { } }",
        "internal class Foo { internal void M() { } }")]
    [InlineData(
        "internal class Foo { public int F; }",
        "internal class Foo { internal int F; }")]
    [InlineData(
        "internal class Foo { public event System.EventHandler? E; }",
        "internal class Foo { internal event System.EventHandler? E; }")]
    [InlineData(
        "internal class Foo { public int this[int index] => index; }",
        "internal class Foo { internal int this[int index] => index; }")]
    [InlineData(
        "internal class Foo { public Foo(int x) { } }",
        "internal class Foo { internal Foo(int x) { } }")]
    [InlineData(
        "internal class Foo { public int P { get; internal set; } }",
        "internal class Foo { internal int P { get; set; } }")]
    [InlineData(
        "internal class Foo { public int P { get; protected set; } }",
        "internal class Foo { internal int P { get; private protected set; } }")]
    [InlineData(
        "internal class Foo { public int P { protected internal get; set; } }",
        "internal class Foo { internal int P { get; set; } }")]
    [InlineData(
        "internal class Foo { public int P { private protected get; set; } }",
        "internal class Foo { internal int P { private protected get; set; } }")]
    [InlineData(
        "internal class Foo { public int this[int index] { get => index; protected set { } } }",
        "internal class Foo { internal int this[int index] { get => index; private protected set { } } }")]
    [InlineData(
        "internal class Outer { public class Foo { } }",
        "internal class Outer { internal class Foo { } }")]
    [InlineData(
        "file class Foo { public void M() { } }",
        "file class Foo { internal void M() { } }")]
    [InlineData(
        "class Outer { private class Foo { public void M() { } } }",
        "class Outer { private class Foo { internal void M() { } } }")]
    [InlineData(
        "internal class Outer { protected class Foo { public void M() { } } }",
        "internal class Outer { protected class Foo { internal void M() { } } }")]
    [InlineData(
        "internal class Outer { private protected class Foo { public void M() { } } }",
        "internal class Outer { private protected class Foo { internal void M() { } } }")]
    [InlineData(
        "internal class Outer { public struct Foo { } }",
        "internal class Outer { internal struct Foo { } }")]
    [InlineData(
        "internal class Outer { public enum Foo { A } }",
        "internal class Outer { internal enum Foo { A } }")]
    [InlineData(
        "internal class Outer { public interface Foo { } }",
        "internal class Outer { internal interface Foo { } }")]
    [InlineData(
        "internal class Outer { public delegate void Foo(); }",
        "internal class Outer { internal delegate void Foo(); }")]
    [InlineData(
        "internal class Foo { public int A, B; }",
        "internal class Foo { internal int A, B; }")]
    public static async Task MakeInternalChangesPublicToInternal(string source, string expected)
    {
        Assert.Empty(SourceCompiler.GetErrors(source, Ct));

        var actual = await new PublicMemberOfNonPublicTypeCodeFixProvider().ApplyFixAsync(
            new PublicMemberOfNonPublicTypeAnalyzer(), source, equivalenceKey: "ENAM0001.MakeInternal", ct: Ct);

        Assert.Equal(expected, actual);
        Assert.Empty(SourceCompiler.GetErrors(actual, Ct));
    }

    [Fact]
    public static async Task FixUpdatesEveryPartOfAPartialType()
    {
        const string part = "internal class Outer { public partial class Foo { } }";
        Assert.Empty(SourceCompiler.GetErrors(part, Ct));

        var documents = await new PublicMemberOfNonPublicTypeCodeFixProvider().ApplyFixAsync(
            new PublicMemberOfNonPublicTypeAnalyzer(),
            [
                (part, "A.cs"),
                (part, "B.cs"),
            ],
            equivalenceKey: "ENAM0001.MakeInternal",
            ct: Ct);

        Assert.Equal("internal class Outer { internal partial class Foo { } }", documents["A.cs"]);
        Assert.Equal("internal class Outer { internal partial class Foo { } }", documents["B.cs"]);
        Assert.Empty(SourceCompiler.GetErrors(documents["A.cs"], Ct));
        Assert.Empty(SourceCompiler.GetErrors(documents["B.cs"], Ct));
    }

    [Fact]
    public static async Task FixAllMakesEveryNestedMemberInternal()
    {
        const string source = "internal class Outer { public class Middle { private class Foo { public void M() { } } } }";
        Assert.Empty(SourceCompiler.GetErrors(source, Ct));

        var actual = await new PublicMemberOfNonPublicTypeCodeFixProvider().ApplyFixAllAsync(
            new PublicMemberOfNonPublicTypeAnalyzer(), source, equivalenceKey: "ENAM0001.MakeInternal", ct: Ct);

        Assert.Equal("internal class Outer { internal class Middle { private class Foo { internal void M() { } } } }", actual);
        Assert.Empty(SourceCompiler.GetErrors(actual, Ct));
    }

    [Fact]
    public static async Task FixAllMakesEveryMemberInternal()
    {
        const string source = "internal class Foo { public void M() { } public int P { get; set; } }";
        Assert.Empty(SourceCompiler.GetErrors(source, Ct));

        var actual = await new PublicMemberOfNonPublicTypeCodeFixProvider().ApplyFixAllAsync(
            new PublicMemberOfNonPublicTypeAnalyzer(), source, equivalenceKey: "ENAM0001.MakeInternal", ct: Ct);

        Assert.Equal("internal class Foo { internal void M() { } internal int P { get; set; } }", actual);
        Assert.Empty(SourceCompiler.GetErrors(actual, Ct));
    }
}
