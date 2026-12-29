using System.Reflection;
using Fixtures;

namespace Tests.Internal.Fixtures;

internal static class Sut
{
    private static IReadOnlyCollection<Assembly> Assemblies { get; } =
    [
        // Enamel
        typeof(Enamel.PublicMemberOfNonPublicTypeCodeFixProvider).Assembly,
        // Enamel.Analyzers
        typeof(Enamel.Analyzers.PublicMemberOfNonPublicTypeAnalyzer).Assembly,
        // Sealant
        typeof(Sealant.UnsealedConcreteClassCodeFixProvider).Assembly,
        // Sealant.Analyzers
        typeof(Sealant.Analyzers.UnsealedConcreteClassAnalyzer).Assembly,
    ];

    private static IReadOnlyCollection<TypeInfo> Types { get; } =
    [
        .. Assemblies.SelectMany(a => a.DefinedTypes).Where(t => !t.IsCompilerGenerated() && !t.HasGeneratedName())
    ];

    internal static IReadOnlyCollection<MethodInfo> Methods { get; } = [.. Types.SelectMany(t => t.DeclaredMethods)];

    internal static IEnumerable<MethodInfo> MethodsRequiringTokens { get; } =
        Methods.Where(m => m.IsAsync() && !m.IsOverride() && !m.IsFromPublicInterface());
}
