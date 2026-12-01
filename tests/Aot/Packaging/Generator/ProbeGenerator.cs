using System.Collections.Immutable;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace MoaPackagingProbe;

/// <summary>
/// The orchestration over <see cref="GenerationEngine"/>. One source file, three builds:
/// <list type="bullet">
///   <item>Roslyn 4.11 (no symbol): everything in the regular phase, as MinimalOpenAPI today.</item>
///   <item>Roslyn 5.9 (<c>PRECOMPILATION</c>): contract-driven output in the pre-compilation phase.</item>
///   <item>Roslyn 4.11 (<c>ADAPTIVE</c>, plus Adaptive/PreCompilation.cs): one asset that uses the pre-compilation phase when the running
///   compiler has it, found by reflection, and the regular phase otherwise.</item>
/// </list>
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class ProbeGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var documents = context.AdditionalTextsProvider
            .Where(static file => file.Path.EndsWith(".probe", System.StringComparison.Ordinal))
            .Collect()
            .Select(static (files, _) => files.Length);

        var classes = context.SyntaxProvider
            .CreateSyntaxProvider(static (node, _) => node is ClassDeclarationSyntax, static (_, _) => 1)
            .Collect()
            .Select(static (all, _) => all.Length);

#if PRECOMPILATION
        const string pipeline = "precompilation (roslyn5.9 asset)";
        context.RegisterPreCompilationSourceOutput(documents, static (spc, count) =>
            spc.AddSource("Pipeline.g.cs", GenerationEngine.ContractSource(pipeline, count)));
#elif ADAPTIVE
        var pipeline = PreCompilation.IsAvailable ? "precompilation (adaptive asset)" : "regular (adaptive asset)";
        if (!PreCompilation.TryRegister(context, documents, (addSource, count) => addSource("Pipeline.g.cs", GenerationEngine.ContractSource(pipeline, count))))
        {
            context.RegisterSourceOutput(documents, (spc, count) => spc.AddSource("Pipeline.g.cs", GenerationEngine.ContractSource(pipeline, count)));
        }
#else
        const string pipeline = "regular (roslyn4.11 asset)";
        context.RegisterSourceOutput(documents, static (spc, count) =>
            spc.AddSource("Pipeline.g.cs", GenerationEngine.ContractSource(pipeline, count)));
#endif

        // In the pre-compilation pipelines this phase also sees the generated Pipeline class.
        context.RegisterSourceOutput(classes, (spc, count) => spc.AddSource("Registration.g.cs", GenerationEngine.RegistrationSource(pipeline, count)));
    }
}