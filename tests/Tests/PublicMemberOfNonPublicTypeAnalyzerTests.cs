using System.Collections.Immutable;
using System.Globalization;
using Enamel.Analyzers;
using Fixtures;
using Microsoft.CodeAnalysis;
using Xunit;

namespace Tests;

public static class PublicMemberOfNonPublicTypeAnalyzerTests
{
    private static Ct Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("internal class Foo { public void M() { } }")]
    [InlineData("internal class Foo { public int P { get; set; } }")]
    [InlineData("internal class Foo { public int F; }")]
    [InlineData("internal class Foo { public event System.EventHandler? E; }")]
    [InlineData("internal class Foo { public Foo() { } }")]
    [InlineData("internal class Foo { public Foo(int x) { } }")]
    [InlineData("internal class Foo { public int this[int index] => index; }")]
    [InlineData("internal static class Foo { public static void M() { } }")]
    [InlineData("internal abstract class Foo { public abstract void M(); }")]
    [InlineData("internal class Foo { public virtual void M() { } }")]
    [InlineData("internal record Foo { public int P { get; set; } }")]
    [InlineData("internal record struct Foo { public int P { get; set; } }")]
    [InlineData("internal sealed record Foo { public Foo(Foo other) { } }")]
    [InlineData("file class Foo { public void M() { } }")]
    [InlineData("class Outer { private class Foo { public void M() { } } }")]
    [InlineData("internal class Outer { internal class Foo { public void M() { } } }")]
    [InlineData("internal class Outer { public class Foo { } }")]
    [InlineData("internal class Outer { public struct Foo { } }")]
    [InlineData("internal class Outer { public enum Foo { A } }")]
    [InlineData("internal class Outer { public interface Foo { } }")]
    [InlineData("internal interface Foo { public void M(); }")]
    [InlineData("internal interface Foo { public int P { get; } }")]
    [InlineData("internal interface Foo { public class Bar { } }")]
    [InlineData("internal class Outer { public delegate void Foo(); }")]
    [InlineData("public class Outer { private protected class Foo { public void M() { } } }")]
    [InlineData("internal class Outer { protected class Foo { public void M() { } } }")]
    [InlineData("internal class Outer { private protected class Foo { public void M() { } } }")]
    [InlineData("internal class A : System.Attribute { public A() { } }")]
    [InlineData("internal class A : System.Attribute { public A(int x) { } }")]
    [InlineData("internal class A : System.Attribute { public readonly int F; }")]
    [InlineData("internal class A : System.Attribute { public static int F; }")]
    [InlineData("internal class A : System.Attribute { public const int F = 1; }")]
    [InlineData("internal class A : System.Attribute { public static int P { get; set; } }")]
    [InlineData("internal class A : System.Attribute { public int P { get; private set; } }")]
    [InlineData("internal class A : System.Attribute { public int P { private get; set; } }")]
    [InlineData("internal class A : System.Attribute { public int P { get; } }")]
    [InlineData("internal class A : System.Attribute { public int P { set { } } }")]
    [InlineData("internal class A : System.Attribute { public int this[int index] { get => index; set { } } }")]
    [InlineData("internal class B { public virtual void M() { } } internal class Foo : B { public override void M() { } }")]
    public static async Task PublicMemberOfNonPublicTypeIsReported(string source)
    {
        var diagnostics = await AnalyzeAsync(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("ENAM0001", diagnostic.Id);
    }

    [Theory]
    [InlineData("file class Outer { public class Foo { public void M() { } } }", 2)]
    [InlineData("class Outer { private class Middle { public class Foo { public void M() { } } } }", 2)]
    [InlineData("internal class Outer { public class Middle { private class Foo { public void M() { } } } }", 2)]
    [InlineData("internal class Outer { internal class Middle { public class Foo { public void M() { } } } }", 2)]
    [InlineData("internal class Outer { public class Middle { public class Foo { public void M() { } } } }", 3)]
    public static async Task EveryLevelOfNestingIsReported(string source, int expected)
    {
        var diagnostics = await AnalyzeAsync(source);

        Assert.Equal(expected, diagnostics.Length);
    }

    [Fact]
    public static async Task ExtensionEnumeratorMethodIsReported()
    {
        var diagnostics = await AnalyzeAsync("""
            internal class Foo { }
            internal sealed class Enumerator
            {
                public bool MoveNext() => false;
                public int Current => 0;
            }
            internal static class Extensions
            {
                public static Enumerator GetEnumerator(this Foo foo) => new();
            }
            internal class Bar
            {
                void M()
                {
                    foreach (var item in new Foo()) { }
                }
            }
            """);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("ENAM0001", diagnostic.Id);
    }

    [Theory]
    [InlineData("public class Foo { public void M() { } }")]
    [InlineData("public class Outer { protected class Foo { public void M() { } } }")]
    [InlineData("public class Outer { protected internal class Foo { public void M() { } } }")]
    [InlineData("internal class Foo { internal void M() { } }")]
    [InlineData("internal class Foo { private void M() { } }")]
    [InlineData("internal class Foo { protected void M() { } }")]
    [InlineData("internal class Foo { protected internal void M() { } }")]
    [InlineData("internal class Foo { void M() { } }")]
    [InlineData("internal interface Foo { void M(); }")]
    [InlineData("internal enum Foo { A, B }")]
    [InlineData("internal record Foo(int Value);")]
    public static async Task MemberThatIsNotExplicitPublicOfNonPublicTypeIsNotReported(string source)
    {
        var diagnostics = await AnalyzeAsync(source);

        Assert.Empty(diagnostics);
    }

    [Theory]
    [InlineData("internal interface I { void M(); } internal class Foo : I { public void M() { } }")]
    [InlineData("internal interface I { int P { get; } } internal class Foo : I { public int P { get; } }")]
    [InlineData("internal interface I { static abstract void M(); } internal class Foo : I { public static void M() { } }")]
    [InlineData("internal interface I { static abstract int P { get; } } internal class Foo : I { public static int P => 0; }")]
    [InlineData("public class B { public virtual void M() { } } internal class Foo : B { public override void M() { } }")]
    [InlineData("internal interface I { void M(); } internal class B : I { public virtual void M() { } } internal class Foo : B { public override void M() { } }")]
    [InlineData("internal class Foo { public static Foo operator +(Foo a, Foo b) => a; }")]
    [InlineData("internal class Foo { public static implicit operator int(Foo f) => 0; }")]
    [InlineData("internal struct Foo { public Foo() { } }")]
    [InlineData("internal record struct Foo { public Foo() { } }")]
    [InlineData("internal record Foo { public Foo(Foo other) { } }")]
    [InlineData("internal class A : System.Attribute { public string P { get; set; } }")]
    [InlineData("internal class A : System.Attribute { public string P { get; init; } }")]
    [InlineData("internal class A : System.Attribute { public int F; }")]
    public static async Task MemberRequiredToBePublicIsNotReported(string source)
    {
        var diagnostics = await AnalyzeAsync(source);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public static async Task PatternBasedForeachMembersAreNotReported()
    {
        var diagnostics = await AnalyzeAsync("""
            internal class Foo
            {
                public Enumerator GetEnumerator() => new();
                internal sealed class Enumerator
                {
                    public bool MoveNext() => false;
                    public int Current => 0;
                }
            }
            internal class Bar
            {
                void M()
                {
                    foreach (var item in new Foo()) { }
                }
            }
            """);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public static async Task ConstrainedTypeParameterEnumeratorMembersAreNotReported()
    {
        var diagnostics = await AnalyzeAsync("""
            internal class Enumerator
            {
                public bool MoveNext() => false;
                public int Current => 0;
            }
            internal class Foo<T> where T : Enumerator, new()
            {
                public T GetEnumerator() => new();
            }
            internal class Bar
            {
                void M()
                {
                    foreach (var item in new Foo<Enumerator>()) { }
                }
            }
            """);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public static async Task AspNetCoreControllerActionIsNotReported()
    {
        var diagnostics = await AnalyzeAsync("""
            namespace Microsoft.AspNetCore.Mvc.Routing
            {
                class HttpMethodAttribute : System.Attribute { }
                sealed class HttpGetAttribute : HttpMethodAttribute { }
            }
            internal class Foo
            {
                [Microsoft.AspNetCore.Mvc.Routing.HttpGet]
                public void M() { }
            }
            """);

        Assert.Empty(diagnostics);
    }

    [Theory]
    [InlineData("internal class Foo { public void M() { } }")]
    [InlineData("internal class Foo { public int P { get; set; } }")]
    [InlineData("internal class Foo { public Foo() { } }")]
    [InlineData("internal class Outer { public class Foo { } }")]
    public static async Task DiagnosticIsReportedAtPublicModifier(string source)
    {
        var diagnostics = await AnalyzeAsync(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(source.IndexOf("public", StringComparison.Ordinal), diagnostic.Location.SourceSpan.Start);
        Assert.Equal("public".Length, diagnostic.Location.SourceSpan.Length);
    }

    [Fact]
    public static async Task DiagnosticMessageNamesTheMemberAndType()
    {
        var diagnostics = await AnalyzeAsync("internal class Foo { public int P { get; set; } }");

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("Member 'P' of type 'Foo' should be internal", diagnostic.GetMessage(CultureInfo.InvariantCulture));
    }

    [Fact]
    public static void SupportedDiagnosticsContainsRule()
    {
        var descriptors = new PublicMemberOfNonPublicTypeAnalyzer().SupportedDiagnostics;

        var descriptor = Assert.Single(descriptors);
        Assert.Equal("ENAM0001", descriptor.Id);
        Assert.Equal(DiagnosticSeverity.Warning, descriptor.DefaultSeverity);
        Assert.True(descriptor.IsEnabledByDefault);
    }

    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source) =>
        new PublicMemberOfNonPublicTypeAnalyzer().GetDiagnosticsAsync([(Text: source, Path: "Test.cs")], ct: Ct);
}
