namespace MoaPackagingProbe;

/// <summary>
/// The shared generation engine: pure functions from inputs to source text, compiled unchanged into every
/// orchestration. Only how its output is registered differs between the generator builds.
/// </summary>
internal static class GenerationEngine
{
    /// <summary>Contract-driven output: depends only on the documents (additional files).</summary>
    public static string ContractSource(string pipeline, int documents)
        => $$"""
            namespace PackagingProbe;
            public static class Pipeline
            {
                public const string Name = "{{pipeline}}";
                public const int Documents = {{documents}};
            }
            """;

    /// <summary>Compilation-dependent output: depends on the classes of the compilation.</summary>
    public static string RegistrationSource(string pipeline, int classes)
        => $$"""
            namespace PackagingProbe;
            public static class Registration
            {
                public const string Pipeline = "{{pipeline}}";
                public const int Classes = {{classes}};
            }
            """;
}