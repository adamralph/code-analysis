using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Fixtures;

public static class CodeFixProviderExtensions
{
    private static readonly ImmutableArray<MetadataReference> References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)),
    ];

    public static async Task<string> ApplyFixAsync(
        this CodeFixProvider provider,
        DiagnosticAnalyzer analyzer,
        string source,
        string equivalenceKey,
        Ct ct)
    {
        using var workspace = new AdhocWorkspace();
        var document = workspace.CreateDocument(source);
        var diagnostics = await document.GetAnalyzerDiagnosticsAsync(analyzer, ct).ConfigureAwait(false);
        var action = await provider.GetActionAsync(document, diagnostics, equivalenceKey, ct).ConfigureAwait(false);
        return await action.ApplyAsync(document, ct).ConfigureAwait(false);
    }

    public static async Task<string> ApplyFixAllAsync(
        this CodeFixProvider provider,
        DiagnosticAnalyzer analyzer,
        string source,
        string equivalenceKey,
        Ct ct)
    {
        using var workspace = new AdhocWorkspace();
        var document = workspace.CreateDocument(source);
        var diagnostics = await document.GetAnalyzerDiagnosticsAsync(analyzer, ct).ConfigureAwait(false);
        var context = new FixAllContext(
            document,
            provider,
            FixAllScope.Document,
            equivalenceKey,
            provider.FixableDiagnosticIds,
            new StaticDiagnosticProvider(diagnostics),
            ct);

        var action = (await provider.GetFixAllProvider()!.GetFixAsync(context).ConfigureAwait(false))!;
        return await action.ApplyAsync(document, ct).ConfigureAwait(false);
    }

    public static async Task<ImmutableArray<CodeAction>> GetCodeActionsAsync(
        this CodeFixProvider provider, DiagnosticAnalyzer analyzer, string source, Ct ct)
    {
        using var workspace = new AdhocWorkspace();
        var document = workspace.CreateDocument(source);
        var diagnostics = await document.GetAnalyzerDiagnosticsAsync(analyzer, ct).ConfigureAwait(false);
        return await provider.RegisterAsync(document, diagnostics.Single(), ct).ConfigureAwait(false);
    }

    public static async Task<ImmutableArray<CodeAction>> GetCodeActionsAsync(
        this CodeFixProvider provider, DiagnosticAnalyzer analyzer, string source, string typeName, Ct ct)
    {
        using var workspace = new AdhocWorkspace();
        var document = workspace.CreateDocument(source);
        var diagnostics = await document.GetAnalyzerDiagnosticsAsync(analyzer, ct).ConfigureAwait(false);
        var diagnostic = diagnostics.Single(
            candidate => candidate.GetMessage(System.Globalization.CultureInfo.InvariantCulture).Contains($"'{typeName}'", StringComparison.Ordinal));
        return await provider.RegisterAsync(document, diagnostic, ct).ConfigureAwait(false);
    }

    private static async Task<CodeAction> GetActionAsync(
        this CodeFixProvider provider,
        Document document,
        ImmutableArray<Diagnostic> diagnostics,
        string equivalenceKey,
        Ct ct)
    {
        foreach (var diagnostic in diagnostics)
        {
            foreach (var action in await provider.RegisterAsync(document, diagnostic, ct).ConfigureAwait(false))
            {
                if (action.EquivalenceKey == equivalenceKey)
                {
                    return action;
                }
            }
        }

        throw new InvalidOperationException($"No code action found for equivalence key '{equivalenceKey}'.");
    }

    private static async Task<string> ApplyAsync(this CodeAction action, Document document, Ct ct)
    {
        var operations = await action.GetOperationsAsync(ct).ConfigureAwait(false);
        var changedSolution = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;
        var changedDocument = changedSolution.GetDocument(document.Id)!;
        var text = await changedDocument.GetTextAsync(ct).ConfigureAwait(false);
        return text.ToString();
    }

    private static Document CreateDocument(this AdhocWorkspace workspace, string source) =>
        workspace.AddProject(
                ProjectInfo.Create(
                    ProjectId.CreateNewId(),
                    VersionStamp.Create(),
                    name: "Test",
                    assemblyName: "Test",
                    LanguageNames.CSharp)
                .WithCompilationOptions(
                    new CSharpCompilationOptions(
                        OutputKind.DynamicallyLinkedLibrary,
                        nullableContextOptions: NullableContextOptions.Enable,
                        allowUnsafe: true))
                .WithMetadataReferences(References))
            .AddDocument("Test.cs", SourceText.From(source), filePath: "Test.cs");

    private static async Task<ImmutableArray<Diagnostic>> GetAnalyzerDiagnosticsAsync(
        this Document document, DiagnosticAnalyzer analyzer, Ct ct)
    {
        var compilation = await document.Project.GetCompilationAsync(ct).ConfigureAwait(false);
        return await compilation!
            .WithAnalyzers([analyzer], cancellationToken: ct)
            .GetAnalyzerDiagnosticsAsync(ct).ConfigureAwait(false);
    }

    private static async Task<ImmutableArray<CodeAction>> RegisterAsync(
        this CodeFixProvider provider, Document document, Diagnostic diagnostic, Ct ct)
    {
        var actions = new List<CodeAction>();
        var context = new CodeFixContext(document, diagnostic, (codeAction, _) => actions.Add(codeAction), ct);
        await provider.RegisterCodeFixesAsync(context).ConfigureAwait(false);
        return [.. actions];
    }

    private sealed class StaticDiagnosticProvider(ImmutableArray<Diagnostic> diagnostics) : FixAllContext.DiagnosticProvider
    {
        public override Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, Ct ct) =>
            Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);

        public override Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, Ct ct) =>
            Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);

        public override Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, Ct ct) =>
            Task.FromResult(Enumerable.Empty<Diagnostic>());
    }
}
