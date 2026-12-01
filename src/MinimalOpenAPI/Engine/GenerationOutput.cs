using Microsoft.CodeAnalysis;

namespace MinimalOpenAPI.Generator.Engine;

/// <summary>Which phase of generation a source belongs to.</summary>
internal enum GeneratedSourceKind
{
    /// <summary>
    /// Depends only on the contract (documents, item metadata, referenced assemblies): emitted before
    /// compilation when the compiler supports it, so that other source generators see it.
    /// </summary>
    Contract,

    /// <summary>Depends on the consumer's code (discovered implementations): always emitted in the regular phase.</summary>
    Registration,
}

/// <summary>A generated source file: its hint name, text and phase.</summary>
internal readonly record struct GeneratedSource(string HintName, string Text, GeneratedSourceKind Kind);

/// <summary>
/// Collects the sources and diagnostics the generation engine produces, so that the engine does not depend on
/// a Roslyn production context. The orchestration decides what to apply, and where: the single-phase
/// orchestration applies everything to one <see cref="SourceProductionContext"/>; the two-phase orchestration
/// adds <see cref="GeneratedSourceKind.Contract"/> sources before compilation and everything else in the
/// regular phase. Order is production order.
/// </summary>
internal sealed class GenerationOutput
{
    private readonly List<GeneratedSource> _sources = [];
    private readonly List<Diagnostic> _diagnostics = [];

    public IReadOnlyList<GeneratedSource> Sources => _sources;

    public IReadOnlyList<Diagnostic> Diagnostics => _diagnostics;

    public void AddSource(string hintName, string source, GeneratedSourceKind kind = GeneratedSourceKind.Contract)
        => _sources.Add(new GeneratedSource(hintName, source, kind));

    public void ReportDiagnostic(Diagnostic diagnostic) => _diagnostics.Add(diagnostic);

    /// <summary>Reports every diagnostic and adds every source to <paramref name="context"/>, in production order.</summary>
    public void ApplyTo(SourceProductionContext context)
    {
        foreach (var diagnostic in _diagnostics)
            context.ReportDiagnostic(diagnostic);
        foreach (var source in _sources)
            context.AddSource(source.HintName, source.Text);
    }

    /// <summary>Reports every diagnostic and adds the sources of <paramref name="kind"/> to <paramref name="context"/>.</summary>
    public void ApplyTo(SourceProductionContext context, GeneratedSourceKind kind)
    {
        foreach (var diagnostic in _diagnostics)
            context.ReportDiagnostic(diagnostic);
        foreach (var source in _sources)
        {
            if (source.Kind == kind)
                context.AddSource(source.HintName, source.Text);
        }
    }

    /// <summary>Adds the sources of <paramref name="kind"/> through <paramref name="addSource"/>; diagnostics are not reported.</summary>
    public void AddSourcesTo(Action<string, string> addSource, GeneratedSourceKind kind)
    {
        foreach (var source in _sources)
        {
            if (source.Kind == kind)
                addSource(source.HintName, source.Text);
        }
    }
}