using Fixtures;
using Sealant;
using Sealant.Analyzers;
using Xunit;

namespace Tests;

public static class UnsealedConcreteClassCodeFixProviderTests
{
    private static Ct Ct => TestContext.Current.CancellationToken;

    [Fact]
    public static async Task RegistersSealAndUnsealActionsWhenTypeHasNoDerivedTypes()
    {
        var actions = await new UnsealedConcreteClassCodeFixProvider().GetCodeActionsAsync(new UnsealedConcreteClassAnalyzer(),
            "public class Foo { }", ct: Ct);

        Assert.Equal(2, actions.Length);
        Assert.Equal("Seal class", actions[0].Title);
        Assert.Equal("SEAL0001.Seal", actions[0].EquivalenceKey);
        Assert.Equal("Mark class as unsealed", actions[1].Title);
        Assert.Equal("SEAL0001.Unseal", actions[1].EquivalenceKey);
    }

    [Fact]
    public static async Task RegistersOnlyDerivedTypesUnsealActionWhenTypeHasDerivedTypes()
    {
        var actions = await new UnsealedConcreteClassCodeFixProvider().GetCodeActionsAsync(new UnsealedConcreteClassAnalyzer(),
            "public class Base { } public sealed class Derived : Base { }", ct: Ct);

        var action = Assert.Single(actions);
        Assert.Equal("Mark class as unsealed (has derived classes)", action.Title);
        Assert.Equal("SEAL0001.Unseal.DerivedTypes", action.EquivalenceKey);
    }

    [Fact]
    public static async Task RegistersOnlyDerivedTypesUnsealActionWhenGenericTypeHasDerivedTypes()
    {
        var actions = await new UnsealedConcreteClassCodeFixProvider().GetCodeActionsAsync(new UnsealedConcreteClassAnalyzer(),
            "public class Base<T> { } public sealed class Derived : Base<int> { }", ct: Ct);

        var action = Assert.Single(actions);
        Assert.Equal("Mark class as unsealed (has derived classes)", action.Title);
        Assert.Equal("SEAL0001.Unseal.DerivedTypes", action.EquivalenceKey);
    }

    [Theory]
    [InlineData("public class Foo { public virtual void M() { } }")]
    [InlineData("public class Foo { public virtual int P { get; set; } }")]
    [InlineData("public class Foo { public virtual int this[int index] => index; }")]
    [InlineData("public class Foo { public virtual event System.EventHandler? E; }")]
    public static async Task RegistersOnlyNewVirtualMembersUnsealActionWhenTypeHasNewVirtualMembers(string source)
    {
        var actions = await new UnsealedConcreteClassCodeFixProvider().GetCodeActionsAsync(new UnsealedConcreteClassAnalyzer(), source, ct: Ct);

        var action = Assert.Single(actions);
        Assert.Equal("Mark class as unsealed (has new virtual members)", action.Title);
        Assert.Equal("SEAL0001.Unseal.NewVirtualMembers", action.EquivalenceKey);
    }

    [Fact]
    public static async Task RegistersOnlyNewVirtualMembersUnsealActionWhenNewVirtualMemberIsInAnotherPartialPart()
    {
        var actions = await new UnsealedConcreteClassCodeFixProvider().GetCodeActionsAsync(new UnsealedConcreteClassAnalyzer(),
            "public partial class Foo { } public partial class Foo { public virtual void M() { } }", ct: Ct);

        var action = Assert.Single(actions);
        Assert.Equal("Mark class as unsealed (has new virtual members)", action.Title);
        Assert.Equal("SEAL0001.Unseal.NewVirtualMembers", action.EquivalenceKey);
    }

    [Fact]
    public static async Task RegistersOnlyNewVirtualMembersUnsealActionWhenMemberHidesBaseMemberWithNewVirtual()
    {
        var actions = await new UnsealedConcreteClassCodeFixProvider().GetCodeActionsAsync(new UnsealedConcreteClassAnalyzer(),
            "public class Base { public void M() { } } public class Foo : Base { public new virtual void M() { } }",
            "Foo", ct: Ct);

        var action = Assert.Single(actions);
        Assert.Equal("Mark class as unsealed (has new virtual members)", action.Title);
        Assert.Equal("SEAL0001.Unseal.NewVirtualMembers", action.EquivalenceKey);
    }

    [Fact]
    public static async Task RegistersSealAndUnsealActionsWhenMemberIsSealedOverride()
    {
        var actions = await new UnsealedConcreteClassCodeFixProvider().GetCodeActionsAsync(new UnsealedConcreteClassAnalyzer(),
            "public class Base { public virtual void M() { } } public class Foo : Base { public sealed override void M() { } }",
            "Foo", ct: Ct);

        Assert.Equal(2, actions.Length);
        Assert.Equal("Seal class", actions[0].Title);
        Assert.Equal("SEAL0001.Seal", actions[0].EquivalenceKey);
        Assert.Equal("Mark class as unsealed", actions[1].Title);
        Assert.Equal("SEAL0001.Unseal", actions[1].EquivalenceKey);
    }

    [Fact]
    public static async Task RegistersOnlyNewVirtualMembersUnsealActionWhenMemberIsProtectedVirtual()
    {
        var actions = await new UnsealedConcreteClassCodeFixProvider().GetCodeActionsAsync(new UnsealedConcreteClassAnalyzer(),
            "public class Foo { protected virtual void M() { } }", ct: Ct);

        var action = Assert.Single(actions);
        Assert.Equal("Mark class as unsealed (has new virtual members)", action.Title);
        Assert.Equal("SEAL0001.Unseal.NewVirtualMembers", action.EquivalenceKey);
    }

    [Fact]
    public static async Task RegistersSealAndUnsealActionsWhenTypeOnlyOverridesMembers()
    {
        var actions = await new UnsealedConcreteClassCodeFixProvider().GetCodeActionsAsync(new UnsealedConcreteClassAnalyzer(),
            """public class Foo { public override string ToString() => ""; }""", ct: Ct);

        Assert.Equal(2, actions.Length);
        Assert.Equal("Seal class", actions[0].Title);
        Assert.Equal("Mark class as unsealed", actions[1].Title);
    }

    [Fact]
    public static async Task FixAllDoesNotUnsealTypesWithNewVirtualMembers()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAllAsync(new UnsealedConcreteClassAnalyzer(),
            """
            public class Standalone { }
            public class Virtual { public virtual void M() { } }
            """, "SEAL0001.Unseal", ct: Ct);

        Assert.Equal("""
            // unsealed
            public class Standalone { }
            public class Virtual { public virtual void M() { } }
            """, actual);
    }

    [Fact]
    public static async Task FixAllNewVirtualMembersUnsealsEveryTypeWithNewVirtualMembers()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAllAsync(new UnsealedConcreteClassAnalyzer(),
            """
            public class Standalone { }
            public class Virtual { public virtual void M() { } }
            """, "SEAL0001.Unseal.NewVirtualMembers", ct: Ct);

        Assert.Equal("""
            public class Standalone { }
            // unsealed
            public class Virtual { public virtual void M() { } }
            """, actual);
    }

    [Theory]
    [InlineData("class Foo { }", "sealed class Foo { }")]
    [InlineData("internal class Foo { }", "internal sealed class Foo { }")]
    [InlineData("public class Foo { }", "public sealed class Foo { }")]
    [InlineData("public record Foo;", "public sealed record Foo;")]
    [InlineData("public record class Foo;", "public sealed record class Foo;")]
    [InlineData("public class Foo<T> { }", "public sealed class Foo<T> { }")]
    [InlineData("unsafe class Foo { }", "sealed unsafe class Foo { }")]
    [InlineData("    unsafe class Foo { }", "    sealed unsafe class Foo { }")]
    [InlineData("file class Foo { }", "file sealed class Foo { }")]
    [InlineData("[System.Obsolete]\nclass Foo { }", "[System.Obsolete]\nsealed class Foo { }")]
    [InlineData("[System.Obsolete]\n    class Foo { }", "[System.Obsolete]\n    sealed class Foo { }")]
    [InlineData(
        "public partial class Foo { } public partial class Foo { }",
        "public sealed partial class Foo { } public partial class Foo { }")]
    [InlineData(
        "sealed class Outer { public new class Inner { } }",
        "sealed class Outer { public new sealed class Inner { } }")]
    [InlineData(
        "public sealed class Out { public class N1 { } public class N2 : N1 { } }",
        "public sealed class Out { public class N1 { } public sealed class N2 : N1 { } }")]
    [InlineData(
        "[System.Obsolete] public class Foo { }",
        "[System.Obsolete] public sealed class Foo { }")]
    [InlineData(
        "sealed class Out { unsafe class Inner { } }",
        "sealed class Out { sealed unsafe class Inner { } }")]
    [InlineData(
        "sealed class Out { partial class Inner { } }",
        "sealed class Out { sealed partial class Inner { } }")]
    [InlineData(
        "sealed class Out { [System.Obsolete] unsafe class Inner { } }",
        "sealed class Out { [System.Obsolete] sealed unsafe class Inner { } }")]
    public static async Task SealsTypeWithoutDerivedTypes(string source, string expected)
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAsync(new UnsealedConcreteClassAnalyzer(), source, "SEAL0001.Seal", ct: Ct);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public static async Task FixAllSealsEveryTypeWithoutDerivedTypes()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAllAsync(new UnsealedConcreteClassAnalyzer(),
            "public class Foo { } public class Bar { }", "SEAL0001.Seal", ct: Ct);

        Assert.Equal(
            "public sealed class Foo { } public sealed class Bar { }", actual);
    }

    [Fact]
    public static async Task FixAllDoesNotSealTypeWithDerivedTypes()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAllAsync(new UnsealedConcreteClassAnalyzer(),
            "public class Foo { } public class Base { } public class Derived : Base { }", "SEAL0001.Seal", ct: Ct);

        Assert.Equal(
            "public sealed class Foo { } public class Base { } public sealed class Derived : Base { }", actual);
    }

    [Theory]
    [InlineData("class Foo { }", "// unsealed\nclass Foo { }")]
    [InlineData("public class Foo { }", "// unsealed\npublic class Foo { }")]
    [InlineData("internal class Foo { }", "// unsealed\ninternal class Foo { }")]
    [InlineData("public record Foo;", "// unsealed\npublic record Foo;")]
    [InlineData("public record class Foo;", "// unsealed\npublic record class Foo;")]
    [InlineData("public class Foo<T> { }", "// unsealed\npublic class Foo<T> { }")]
    [InlineData("    public class Foo { }", "    // unsealed\n    public class Foo { }")]
    [InlineData("[System.Obsolete]\nclass Foo { }", "[System.Obsolete]\n// unsealed\nclass Foo { }")]
    [InlineData("[System.Obsolete]\npublic class Foo { }", "[System.Obsolete]\n// unsealed\npublic class Foo { }")]
    [InlineData(
        "[System.Obsolete]\n    public class Foo { }",
        "[System.Obsolete]\n    // unsealed\n    public class Foo { }")]
    [InlineData(
        "/// <summary>Foo</summary>\npublic class Foo { }",
        "/// <summary>Foo</summary>\n// unsealed\npublic class Foo { }")]
    [InlineData(
        "    /// <summary>Foo</summary>\n    public class Foo { }",
        "    /// <summary>Foo</summary>\n    // unsealed\n    public class Foo { }")]
    [InlineData("""
        public
        class Foo { }
        """, """
        public
        // unsealed
        class Foo { }
        """)]
    [InlineData("""
        public
        partial class Foo { }
        """, """
        public
        // unsealed
        partial class Foo { }
        """)]
    [InlineData("""
        public partial
        class Foo { }
        """, """
        // unsealed
        public partial
        class Foo { }
        """)]
    [InlineData("""
        public
        unsafe class Foo { }
        """, """
        public
        // unsealed
        unsafe class Foo { }
        """)]
    [InlineData("""
        public unsafe
        class Foo { }
        """, """
        // unsealed
        public unsafe
        class Foo { }
        """)]
    [InlineData("""
        file
        class Foo { }
        """, """
        file
        // unsealed
        class Foo { }
        """)]
    [InlineData(
        """
        /// <summary>
        /// The command exited with an unexpected exit code.
        /// </summary>
        #pragma warning disable CA1032 // Implement standard exception constructors
        public class ExitCodeException : System.Exception
        #pragma warning restore CA1032
        {
        }
        """,
        """
        /// <summary>
        /// The command exited with an unexpected exit code.
        /// </summary>
        #pragma warning disable CA1032 // Implement standard exception constructors
        // unsealed
        public class ExitCodeException : System.Exception
        #pragma warning restore CA1032
        {
        }
        """)]
    [InlineData(
        "public partial class Foo { } public partial class Foo { }",
        "// unsealed\npublic partial class Foo { } public partial class Foo { }")]
    public static async Task UnsealsTypeWithoutDerivedTypes(string source, string expected)
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAsync(new UnsealedConcreteClassAnalyzer(), source, "SEAL0001.Unseal", ct: Ct);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public static async Task FixAllUnsealsEveryTypeWithoutDerivedTypes()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAllAsync(new UnsealedConcreteClassAnalyzer(),
            """
            public class Foo { }
            public class Bar { }
            """, "SEAL0001.Unseal", ct: Ct);

        Assert.Equal("""
            // unsealed
            public class Foo { }
            // unsealed
            public class Bar { }
            """, actual);
    }

    [Fact]
    public static async Task FixAllDoesNotUnsealTypesWithDerivedTypes()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAllAsync(new UnsealedConcreteClassAnalyzer(),
            """
            public class Base { }
            public class Derived : Base { }
            public class Standalone { }
            """, "SEAL0001.Unseal", ct: Ct);

        Assert.Equal("""
            public class Base { }
            // unsealed
            public class Derived : Base { }
            // unsealed
            public class Standalone { }
            """, actual);
    }

    [Fact]
    public static async Task UnsealsTypeWithDerivedTypes()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAsync(new UnsealedConcreteClassAnalyzer(),
            "public class Base { } public class Derived : Base { }", "SEAL0001.Unseal.DerivedTypes", ct: Ct);

        Assert.Equal(
            "// unsealed\npublic class Base { } public class Derived : Base { }", actual);
    }

    [Fact]
    public static async Task UnsealsDerivedTypeThatDoesNotStartItsLine()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAsync(new UnsealedConcreteClassAnalyzer(),
            "public class Out { public class N1 { } public class N2 : N1 { } }", "SEAL0001.Unseal.DerivedTypes", ct: Ct);

        Assert.Equal(
            "public class Out {\n// unsealed\npublic class N1 { } public class N2 : N1 { } }", actual);
    }

    [Fact]
    public static async Task FixAllDerivedTypesUnsealsDerivedTypeThatDoesNotStartItsLine()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAllAsync(new UnsealedConcreteClassAnalyzer(),
            "public class Out { public class N1 { } public class N2 : N1 { } }", "SEAL0001.Unseal.DerivedTypes", ct: Ct);

        Assert.Equal(
            "public class Out {\n// unsealed\npublic class N1 { } public class N2 : N1 { } }", actual);
    }

    [Fact]
    public static async Task FixAllDerivedTypesUnsealsDerivedTypesThatDoNotStartTheirLine()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAllAsync(new UnsealedConcreteClassAnalyzer(),
            "public class Out { public class N1 { } public class N2 : N1 { } public class N3 { } public class N4 : N3 { } }", "SEAL0001.Unseal.DerivedTypes", ct: Ct);

        Assert.Equal(
            "public class Out {\n// unsealed\npublic class N1 { } public class N2 : N1 { }\n// unsealed\npublic class N3 { } public class N4 : N3 { } }", actual);
    }

    [Fact]
    public static async Task UnsealsAndSealsOneLineTypesWithoutTrailingWhitespace()
    {
        var provider = new UnsealedConcreteClassCodeFixProvider();
        var analyzer = new UnsealedConcreteClassAnalyzer();

        var unsealed = await provider.ApplyFixAsync(analyzer,
            "public class Out { public class N1 { } public class N2 : N1 { } }", "SEAL0001.Unseal.DerivedTypes", ct: Ct);
        var actual = await provider.ApplyFixAllAsync(analyzer, unsealed, "SEAL0001.Seal", ct: Ct);

        Assert.Equal(
            "public sealed class Out {\n// unsealed\npublic class N1 { } public sealed class N2 : N1 { } }", actual);
    }

    [Fact]
    public static async Task UnsealsTypeWithAttributeOnTheSameLine()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAsync(new UnsealedConcreteClassAnalyzer(),
            "[System.Obsolete] public class Foo { }", "SEAL0001.Unseal", ct: Ct);

        Assert.Equal(
            "[System.Obsolete]\n// unsealed\npublic class Foo { }", actual);
    }

    [Fact]
    public static async Task UnsealsNestedTypeThatDoesNotStartItsLine()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAsync(new UnsealedConcreteClassAnalyzer(),
            "sealed class Outer { public class Inner { } }", "SEAL0001.Unseal", ct: Ct);

        Assert.Equal(
            "sealed class Outer {\n// unsealed\npublic class Inner { } }", actual);
    }

    [Fact]
    public static async Task UnsealsNestedTypeWithCommentOnTheSameLine()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAsync(new UnsealedConcreteClassAnalyzer(),
            "sealed class Outer { /* c */ public class Inner { } }", "SEAL0001.Unseal", ct: Ct);

        Assert.Equal(
            "sealed class Outer { /* c */\n// unsealed\npublic class Inner { } }", actual);
    }

    [Fact]
    public static async Task FixAllUnsealsNestedTypeWithCommentOnTheSameLine()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAllAsync(new UnsealedConcreteClassAnalyzer(),
            "sealed class Outer { /* c */ public class Inner { } }", "SEAL0001.Unseal", ct: Ct);

        Assert.Equal(
            "sealed class Outer { /* c */\n// unsealed\npublic class Inner { } }", actual);
    }

    [Fact]
    public static async Task UnsealsNestedTypeWithAttributeOnTheSameLine()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAsync(new UnsealedConcreteClassAnalyzer(),
            "sealed class Outer { [System.Obsolete] public class Inner { } }", "SEAL0001.Unseal", ct: Ct);

        Assert.Equal(
            "sealed class Outer { [System.Obsolete]\n// unsealed\npublic class Inner { } }", actual);
    }

    [Fact]
    public static async Task FixAllUnsealsTypeWithAttributeOnTheSameLine()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAllAsync(new UnsealedConcreteClassAnalyzer(),
            "[System.Obsolete] public class Foo { }", "SEAL0001.Unseal", ct: Ct);

        Assert.Equal(
            "[System.Obsolete]\n// unsealed\npublic class Foo { }", actual);
    }

    [Fact]
    public static async Task FixAllDerivedTypesUnsealsEveryTypeWithDerivedTypes()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAllAsync(new UnsealedConcreteClassAnalyzer(),
            """
            public class Base1 { }
            public sealed class Derived1 : Base1 { }
            public class Base2 { }
            public sealed class Derived2 : Base2 { }
            """, "SEAL0001.Unseal.DerivedTypes", ct: Ct);

        Assert.Equal("""
            // unsealed
            public class Base1 { }
            public sealed class Derived1 : Base1 { }
            // unsealed
            public class Base2 { }
            public sealed class Derived2 : Base2 { }
            """, actual);
    }

    [Fact]
    public static async Task FixAllDerivedTypesDoesNotUnsealTypesWithoutDerivedTypes()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAllAsync(new UnsealedConcreteClassAnalyzer(),
            """
            public class Base { }
            public class Derived : Base { }
            public class Standalone { }
            """, "SEAL0001.Unseal.DerivedTypes", ct: Ct);

        Assert.Equal("""
            // unsealed
            public class Base { }
            public class Derived : Base { }
            public class Standalone { }
            """, actual);
    }

    [Fact]
    public static async Task SealsPartialProgramDeclarationWithTopLevelStatements()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAsync(new UnsealedConcreteClassAnalyzer(),
            """
            using System;
            Console.WriteLine("hello");

            public partial class Program { }
            """, "SEAL0001.Seal", ct: Ct);

        Assert.Equal("""
            using System;
            Console.WriteLine("hello");

            public sealed partial class Program { }
            """, actual);
    }

    [Fact]
    public static async Task UnsealsPartialProgramDeclarationWithTopLevelStatements()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAsync(new UnsealedConcreteClassAnalyzer(),
            """
            using System;
            Console.WriteLine("hello");

            public partial class Program { }
            """, "SEAL0001.Unseal", ct: Ct);

        Assert.Equal("""
            using System;
            Console.WriteLine("hello");

            // unsealed
            public partial class Program { }
            """, actual);
    }

    [Fact]
    public static async Task UnsealsDerivedTypeThatDoesNotStartItsLineInsideNamespaceWithSpaces()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAsync(new UnsealedConcreteClassAnalyzer(),
            "namespace Ns\n{\n    public class Out { public class N1 { } public class N2 : N1 { } }\n}", "SEAL0001.Unseal.DerivedTypes", ct: Ct);

        Assert.Equal(
            "namespace Ns\n{\n    public class Out {\n    // unsealed\n    public class N1 { } public class N2 : N1 { } }\n}", actual);
    }

    [Fact]
    public static async Task UnsealsDerivedTypeThatDoesNotStartItsLineInsideNamespaceWithTabs()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAsync(new UnsealedConcreteClassAnalyzer(),
            "namespace Ns\n{\n\tpublic class Out { public class N1 { } public class N2 : N1 { } }\n}", "SEAL0001.Unseal.DerivedTypes", ct: Ct);

        Assert.Equal(
            "namespace Ns\n{\n\tpublic class Out {\n\t// unsealed\n\tpublic class N1 { } public class N2 : N1 { } }\n}", actual);
    }

    [Fact]
    public static async Task FixAllDerivedTypesUnsealsDerivedTypeThatDoesNotStartItsLineInsideNamespaceWithSpaces()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAllAsync(new UnsealedConcreteClassAnalyzer(),
            "namespace Ns\n{\n    public class Out { public class N1 { } public class N2 : N1 { } }\n}", "SEAL0001.Unseal.DerivedTypes", ct: Ct);

        Assert.Equal(
            "namespace Ns\n{\n    public class Out {\n    // unsealed\n    public class N1 { } public class N2 : N1 { } }\n}", actual);
    }

    [Fact]
    public static async Task FixAllDerivedTypesUnsealsDerivedTypeThatDoesNotStartItsLineInsideNamespaceWithTabs()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAllAsync(new UnsealedConcreteClassAnalyzer(),
            "namespace Ns\n{\n\tpublic class Out { public class N1 { } public class N2 : N1 { } }\n}", "SEAL0001.Unseal.DerivedTypes", ct: Ct);

        Assert.Equal(
            "namespace Ns\n{\n\tpublic class Out {\n\t// unsealed\n\tpublic class N1 { } public class N2 : N1 { } }\n}", actual);
    }

    [Fact]
    public static async Task UnsealsTypeWithAttributeOnTheSameLineInsideNamespaceWithSpaces()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAsync(new UnsealedConcreteClassAnalyzer(),
            "namespace Ns\n{\n    [System.Obsolete] public class M10 { }\n}", "SEAL0001.Unseal", ct: Ct);

        Assert.Equal(
            "namespace Ns\n{\n    [System.Obsolete]\n    // unsealed\n    public class M10 { }\n}", actual);
    }

    [Fact]
    public static async Task UnsealsTypeWithAttributeOnTheSameLineInsideNamespaceWithTabs()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAsync(new UnsealedConcreteClassAnalyzer(),
            "namespace Ns\n{\n\t[System.Obsolete] public class M10 { }\n}", "SEAL0001.Unseal", ct: Ct);

        Assert.Equal(
            "namespace Ns\n{\n\t[System.Obsolete]\n\t// unsealed\n\tpublic class M10 { }\n}", actual);
    }

    [Fact]
    public static async Task FixAllUnsealsTypeWithAttributeOnTheSameLineInsideNamespaceWithSpaces()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAllAsync(new UnsealedConcreteClassAnalyzer(),
            "namespace Ns\n{\n    [System.Obsolete] public class M10 { }\n}", "SEAL0001.Unseal", ct: Ct);

        Assert.Equal(
            "namespace Ns\n{\n    [System.Obsolete]\n    // unsealed\n    public class M10 { }\n}", actual);
    }

    [Fact]
    public static async Task FixAllUnsealsTypeWithAttributeOnTheSameLineInsideNamespaceWithTabs()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAllAsync(new UnsealedConcreteClassAnalyzer(),
            "namespace Ns\n{\n\t[System.Obsolete] public class M10 { }\n}", "SEAL0001.Unseal", ct: Ct);

        Assert.Equal(
            "namespace Ns\n{\n\t[System.Obsolete]\n\t// unsealed\n\tpublic class M10 { }\n}", actual);
    }

    [Fact]
    public static async Task UnsealsTypeWithEarlierAttributeOnAnotherLine()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAsync(new UnsealedConcreteClassAnalyzer(),
            "namespace Ns\n{\n    [System.Obsolete]\n        [System.Serializable] public class C { }\n}", "SEAL0001.Unseal", ct: Ct);

        Assert.Equal(
            "namespace Ns\n{\n    [System.Obsolete]\n        [System.Serializable]\n        // unsealed\n        public class C { }\n}", actual);
    }

    [Fact]
    public static async Task FixAllUnsealsTypeWithEarlierAttributeOnAnotherLine()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAllAsync(new UnsealedConcreteClassAnalyzer(),
            "namespace Ns\n{\n    [System.Obsolete]\n        [System.Serializable] public class C { }\n}", "SEAL0001.Unseal", ct: Ct);

        Assert.Equal(
            "namespace Ns\n{\n    [System.Obsolete]\n        [System.Serializable]\n        // unsealed\n        public class C { }\n}", actual);
    }

    [Fact]
    public static async Task UnsealsDerivedTypeThatStartsItsLineKeepsItsIndentation()
    {
        var actual = await new UnsealedConcreteClassCodeFixProvider().ApplyFixAsync(new UnsealedConcreteClassAnalyzer(),
            "namespace Ns\n{\n    public class Out\n    {\n        public class N1 { }\n        public class N2 : N1 { }\n    }\n}", "SEAL0001.Unseal.DerivedTypes", ct: Ct);

        Assert.Equal(
            "namespace Ns\n{\n    public class Out\n    {\n        // unsealed\n        public class N1 { }\n        public class N2 : N1 { }\n    }\n}", actual);
    }
}
