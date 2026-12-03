using Microsoft.CodeAnalysis;

namespace MinimalOpenAPI.Generator.Engine;

/// <summary>A generated source file: its hint name and text.</summary>
internal readonly record struct GeneratedSource(string HintName, string Text);

/// <summary>
/// Collects the sources and diagnostics the generation engine produces, so that the engine does not depend on
/// a Roslyn production context. The orchestration decides what to apply: today everything goes to one
/// <see cref="SourceProductionContext"/>, in the order it was produced.
/// </summary>
internal sealed class GenerationOutput
{
    private readonly List<GeneratedSource> _sources = [];
    private readonly List<Diagnostic> _diagnostics = [];

    public IReadOnlyList<GeneratedSource> Sources => _sources;

    public IReadOnlyList<Diagnostic> Diagnostics => _diagnostics;

    public void AddSource(string hintName, string source) => _sources.Add(new GeneratedSource(hintName, source));

    public void ReportDiagnostic(Diagnostic diagnostic) => _diagnostics.Add(diagnostic);

    /// <summary>Reports every diagnostic and adds every source to <paramref name="context"/>, in production order.</summary>
    public void ApplyTo(SourceProductionContext context)
    {
        foreach (var diagnostic in _diagnostics)
            context.ReportDiagnostic(diagnostic);
        foreach (var source in _sources)
            context.AddSource(source.HintName, source.Text);
    }
}