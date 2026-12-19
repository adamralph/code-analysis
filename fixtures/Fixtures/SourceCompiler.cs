using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Fixtures;

public static class SourceCompiler
{
    public static ImmutableArray<Diagnostic> GetErrors(string source, Ct ct) =>
        [
            .. CSharpCompilation.Create(
                    "Test",
                    [CSharpSyntaxTree.ParseText(
                        source, new CSharpParseOptions(LanguageVersion.Latest), "Test.cs", cancellationToken: ct)],
                    TestReferences.All,
                    new CSharpCompilationOptions(
                        OutputKind.DynamicallyLinkedLibrary,
                        allowUnsafe: true,
                        nullableContextOptions: NullableContextOptions.Enable))
                .GetDiagnostics(ct)
                .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error),
        ];
}
