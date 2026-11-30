using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace AotProbe.PreCompilationRelay;

/// <summary>
/// Adds every <c>*.g.cs</c> additional file to the compilation before it exists, so other generators
/// (the Request Delegate Generator, the System.Text.Json source generator) see it like user code.
/// Pre-compilation inputs may not depend on the compilation or on syntax: additional files qualify.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class PreCompilationRelayGenerator : IIncrementalGenerator
{
    private const string Marker = "/MinimalOpenAPI/";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var files = context.AdditionalTextsProvider
            .Where(static file => file.Path.EndsWith(".g.cs", System.StringComparison.OrdinalIgnoreCase))
            .Select(static (file, ct) => (Path: file.Path.Replace('\\', '/'), Text: file.GetText(ct)));

        context.RegisterPreCompilationSourceOutput(files, static (spc, file) =>
        {
            if (file.Text is null)
            {
                return;
            }

            // Hint name: the path below .../MinimalOpenAPI/, which is unique across documents.
            var index = file.Path.LastIndexOf(Marker, System.StringComparison.Ordinal);
            var hintName = index >= 0 ? file.Path.Substring(index + Marker.Length) : System.IO.Path.GetFileName(file.Path);
            spc.AddSource(hintName, SourceText.From(file.Text.ToString(), System.Text.Encoding.UTF8));
        });
    }
}