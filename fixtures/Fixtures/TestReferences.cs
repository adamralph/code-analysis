using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace Fixtures;

internal static class TestReferences
{
    internal static readonly ImmutableArray<MetadataReference> All =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)),
    ];
}
