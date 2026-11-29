using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using Microsoft.CodeAnalysis;
using MinimalOpenAPI.Generator.Tests;

namespace EnumSpike.Generator.Tests;

/// <summary>Runs the real generator on a one-enum contract, compiles the output and exposes the codec.</summary>
public sealed class GeneratedEnum
{
    private readonly MethodInfo? _tryParse;
    private readonly MethodInfo? _format;

    private GeneratedEnum(string source, IReadOnlyList<Diagnostic> errors, Type? enumType, Type? codec)
    {
        Source = source;
        Errors = errors;
        EnumType = enumType;
        _tryParse = codec?.GetMethod("TryParse", [typeof(string), enumType!.MakeByRefType()]);
        _format = codec?.GetMethod("Format");
    }

    public string Source { get; }
    public IReadOnlyList<Diagnostic> Errors { get; }
    public Type? EnumType { get; }

    public IReadOnlyList<string> MemberNames => EnumType is null ? [] : Enum.GetNames(EnumType);

    /// <summary>Member name the codec resolves <paramref name="text"/> to, or null when rejected.</summary>
    public string? Parse(string? text)
    {
        var args = new object?[] { text, null };
        return (bool)_tryParse!.Invoke(null, args)! ? args[1]!.ToString() : null;
    }

    public string? Format(string member) => (string?)_format!.Invoke(null, [Enum.Parse(EnumType!, member)]);

    public string? FormatUndefined(int value) => (string?)_format!.Invoke(null, [Enum.ToObject(EnumType!, value)]);

    public static string Contract(IEnumerable<string> values) => JsonSerializer.Serialize(new
    {
        openapi = "3.1.0",
        info = new { title = "codec", version = "1" },
        paths = new { },
        components = new { schemas = new { E = new { type = "string", @enum = values.ToArray() } } },
    });

    public static GeneratedEnum Create(IEnumerable<string> values, string? mode)
    {
        var properties = mode is null ? null : new Dictionary<string, string> { ["MinimalOpenApiExperimentalEnumCodecs"] = mode };
        var (result, compilation) = GeneratorTestHelper.RunGenerator(
            "",
            [("openapi.json", Contract(values))],
            globalProperties: properties,
            includeJsonUnionReference: true);
        var source = string.Join("\n", result.GeneratedTrees.Where(t => t.FilePath.EndsWith("Dtos.g.cs")).Select(t => t.GetText().ToString()));
        var full = GeneratorTestHelper.WithFrameworkReferences(compilation)
            .AddReferences(MetadataReference.CreateFromFile(typeof(MinimalOpenAPI.Experimental.IEnumCodec<>).Assembly.Location));
        var errors = full.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        if (errors.Count > 0)
            return new GeneratedEnum(source, errors, null, null);

        using var stream = new MemoryStream();
        var emit = full.Emit(stream);
        if (!emit.Success)
            return new GeneratedEnum(source, emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList(), null, null);
        stream.Position = 0;
        var context = new AssemblyLoadContext("codec-" + Guid.NewGuid(), isCollectible: true);
        context.Resolving += (ctx, name) => name.Name == "EnumSpike.Runtime" ? ctx.LoadFromAssemblyPath(typeof(MinimalOpenAPI.Experimental.IEnumCodec<>).Assembly.Location) : null;
        var assembly = context.LoadFromStream(stream);
        var enumType = assembly.GetType("TestProject.Openapi.Contracts.E", throwOnError: true)!;
        var codec = assembly.GetType("TestProject.Openapi.Contracts.MinimalOpenApiEnumCodecs+ECodec");
        return new GeneratedEnum(source, [], enumType, codec);
    }
}
