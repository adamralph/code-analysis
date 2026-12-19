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
    public static async Task<string> ApplyFixAsync(
        this CodeFixProvider provider, DiagnosticAnalyzer analyzer, string source, string equivalenceKey, Ct ct) =>
        (await provider.ApplyFixAsync(analyzer, [(source, "Test.cs")], equivalenceKey, ct).ConfigureAwait(false))
        ["Test.cs"];

    public static async Task<ImmutableDictionary<string, string>> ApplyFixAsync(
        this CodeFixProvider provider, DiagnosticAnalyzer analyzer, (string Text, string Path)[] files, string equivalenceKey, Ct ct)
    {
        using var workspace = new AdhocWorkspace();
        var project = workspace.CreateProject(files);
        var compilation = await project.GetCompilationAsync(ct).ConfigureAwait(false);
        var diagnostics = await compilation!
            .WithAnalyzers([analyzer], cancellationToken: ct)
            .GetAnalyzerDiagnosticsAsync(ct).ConfigureAwait(false);

        foreach (var diagnostic in diagnostics)
        {
            if (diagnostic.Location.SourceTree is not { } tree || project.GetDocument(tree) is not { } document)
            {
                continue;
            }

            foreach (var action in await provider.RegisterAsync(document, diagnostic, ct).ConfigureAwait(false))
            {
                if (action.EquivalenceKey != equivalenceKey)
                {
                    continue;
                }

                var operations = await action.GetOperationsAsync(ct).ConfigureAwait(false);
                var changedSolution = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;
                var texts = ImmutableDictionary.CreateBuilder<string, string>();

                foreach (var changedProject in changedSolution.Projects)
                {
                    foreach (var changedDocument in changedProject.Documents)
                    {
                        var text = await changedDocument.GetTextAsync(ct).ConfigureAwait(false);
                        texts[changedDocument.FilePath ?? changedDocument.Name] = text.ToString();
                    }
                }

                return texts.ToImmutable();
            }
        }

        throw new InvalidOperationException($"No code action found for equivalence key '{equivalenceKey}'.");
    }

    public static async Task<string> ApplyFixAllAsync(
        this CodeFixProvider provider, DiagnosticAnalyzer analyzer, string source, string equivalenceKey, Ct ct)
    {
        using var workspace = new AdhocWorkspace();
        var document = workspace.CreateProject([(source, "Test.cs")]).Documents.Single();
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
        var operations = await action.GetOperationsAsync(ct).ConfigureAwait(false);
        var changedSolution = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;
        var changedDocument = changedSolution.GetDocument(document.Id)!;
        var text = await changedDocument.GetTextAsync(ct).ConfigureAwait(false);
        return text.ToString();
    }

    public static async Task<ImmutableArray<CodeAction>> GetCodeActionsAsync(
        this CodeFixProvider provider, DiagnosticAnalyzer analyzer, string source, Ct ct)
    {
        using var workspace = new AdhocWorkspace();
        var document = workspace.CreateProject([(source, "Test.cs")]).Documents.Single();
        var diagnostics = await document.GetAnalyzerDiagnosticsAsync(analyzer, ct).ConfigureAwait(false);
        return await provider.RegisterAsync(document, diagnostics.Single(), ct).ConfigureAwait(false);
    }

    public static async Task<ImmutableArray<CodeAction>> GetCodeActionsAsync(
        this CodeFixProvider provider, DiagnosticAnalyzer analyzer, string source, string typeName, Ct ct)
    {
        using var workspace = new AdhocWorkspace();
        var document = workspace.CreateProject([(source, "Test.cs")]).Documents.Single();
        var diagnostics = await document.GetAnalyzerDiagnosticsAsync(analyzer, ct).ConfigureAwait(false);
        var text = await document.GetTextAsync(ct).ConfigureAwait(false);
        var diagnostic = diagnostics.Single(candidate => text.ToString(candidate.Location.SourceSpan) == typeName);
        return await provider.RegisterAsync(document, diagnostic, ct).ConfigureAwait(false);
    }

    private static Project CreateProject(this AdhocWorkspace workspace, (string Text, string Path)[] files)
    {
        var project = workspace.AddProject(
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
                .WithMetadataReferences(TestReferences.All));

        foreach (var file in files)
        {
            project = project.AddDocument(file.Path, SourceText.From(file.Text), filePath: file.Path).Project;
        }

        return project;
    }

    private static async Task<ImmutableArray<Diagnostic>> GetAnalyzerDiagnosticsAsync(
        this Document document, DiagnosticAnalyzer analyzer, Ct ct) =>
        await (await document.Project.GetCompilationAsync(ct).ConfigureAwait(false))!
            .WithAnalyzers([analyzer], cancellationToken: ct)
            .GetAnalyzerDiagnosticsAsync(ct).ConfigureAwait(false);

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
