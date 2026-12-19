# Enamel

![Enamel](https://raw.githubusercontent.com/adamralph/code-analysis/main/assets/enamel/icon.svg)

_[![NuGet version](https://img.shields.io/nuget/v/Enamel.svg?style=flat)](https://www.nuget.org/packages/Enamel)_

_[![CI](https://github.com/adamralph/code-analysis/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/adamralph/code-analysis/actions/workflows/ci.yml?query=branch%3Amain)_
_[![InferSharp](https://github.com/adamralph/code-analysis/actions/workflows/infer-sharp.yml/badge.svg?branch=main)](https://github.com/adamralph/code-analysis/actions/workflows/infer-sharp.yml?query=branch%3Amain)_
_[![Lint](https://github.com/adamralph/code-analysis/actions/workflows/lint.yml/badge.svg?branch=main)](https://github.com/adamralph/code-analysis/actions/workflows/lint.yml?query=branch%3Amain)_
_[![Spell check](https://github.com/adamralph/code-analysis/actions/workflows/spell-check.yml/badge.svg?branch=main)](https://github.com/adamralph/code-analysis/actions/workflows/spell-check.yml?query=branch%3Amain)_

Enamel is a [.NET source code analysis](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/overview) package, developed by humans, that reports a compiler warning whenever a member or nested type is explicitly `public` but its containing type is not visible outside the assembly, and includes a code fix that changes `public` to `internal`.

Platform support: any project built with [.NET SDK 7.0 or later](https://dot.net), for any target framework.

- [Quick start](#quick-start)
- [Why](#why)
- [Rules](#rules)

## Quick start

- Install [Enamel](https://www.nuget.org/packages/Enamel).

If your IDE supports .NET source code analysis, it shows a warning for each explicitly `public` member or nested type of a type that is not visible outside the assembly. Build your project to see the same warnings from the command line. The package only provides .NET source code analysis and code fixes, and adds no runtime dependency to your project.

## Why

A public member of an internal type is a promise the type cannot keep. It looks public, it reads public, but nothing outside the assembly can use it.

In C#, this compiles:

```csharp
internal class Invoice
{
    public decimal Total { get; }
    public void Send() { }
}
```

If a new feature needs `Invoice` and its `Total` to be part of the public API, changing `internal class` to `public class` makes `Send` public too. Not because anyone decided it should be, but because it was already labelled `public`.

`public` does not mean "visible outside the assembly". It means "visible to anyone who can see the containing type". Both `public` and `internal` state where the member belongs if the type's accessibility changes. Eric Lippert [favoured `public` over `internal`](https://ericlippert.com/2014/09/15/internal-or-public/): if making the type public would mean changing the member from `internal` to `public`, it should have been public all along. But making a type public should not silently expose every member with it. As [Stepan Stulov put it](https://ericlippert.com/2014/09/15/internal-or-public/#comment-123375), an open door in a closed building is still an open door. Opening the outer gate should not silently open every inner door.

Several tools already come close. [NDepend](https://www.ndepend.com/default-rules/nd1807-avoid-public-methods-not-publicly-visible) and [ReSharper](https://www.jetbrains.com/help/resharper/MemberCanBeInternal.html) warn about these members, but they are external tools, not part of the build. On NuGet there are packages with the rule: [Gu.Analyzers](https://www.nuget.org/packages/Gu.Analyzers), [StyleCop.Analyzers](https://www.nuget.org/packages/StyleCop.Analyzers), and [SonarAnalyzer.CSharp](https://www.nuget.org/packages/SonarAnalyzer.CSharp). Each bundles many opinions and rules. Enamel does one thing.

Enamel makes accessibility deliberate, not accidental.

## Rules

- [ENAM0001: Public members of non-public types should be internal](https://github.com/adamralph/code-analysis/blob/main/docs/rules/ENAM0001.md)
