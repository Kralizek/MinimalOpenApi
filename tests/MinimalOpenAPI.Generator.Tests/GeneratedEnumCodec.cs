using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;

using Microsoft.CodeAnalysis;

namespace MinimalOpenAPI.Generator.Tests;

/// <summary>
/// Runs the generator on a contract with one enum schema <c>E</c>, compiles and loads the output,
/// and exposes the generated enum and its codec.
/// </summary>
internal sealed class GeneratedEnumCodec
{
    private readonly MethodInfo? _tryParse;
    private readonly MethodInfo? _format;
    private readonly JsonSerializerOptions? _codecJson;

    private GeneratedEnumCodec(string source, IReadOnlyList<Diagnostic> errors, IReadOnlyList<Diagnostic> generatorDiagnostics, Type? enumType, Type? codec)
    {
        Source = source;
        Errors = errors;
        GeneratorDiagnostics = generatorDiagnostics;
        EnumType = enumType;
        CodecType = codec;
        if (codec is not null)
        {
            // Spans cannot be passed through reflection: parse through the runtime string helper, and
            // format UTF-8 through the generic converter.
            _tryParse = typeof(MinimalOpenAPI.Enums.EnumCodec).GetMethod(nameof(MinimalOpenAPI.Enums.EnumCodec.TryParse))!.MakeGenericMethod(enumType!, codec);
            _format = codec.GetMethod("Format");
            _codecJson = new JsonSerializerOptions();
            _codecJson.Converters.Add((System.Text.Json.Serialization.JsonConverter)Activator.CreateInstance(
                typeof(MinimalOpenAPI.Enums.CodecEnumJsonConverter<,>).MakeGenericType(enumType!, codec))!);
        }
    }

    public string Source { get; }

    public IReadOnlyList<Diagnostic> Errors { get; }

    public IReadOnlyList<Diagnostic> GeneratorDiagnostics { get; }

    /// <summary>The compiler warnings of the last contract compiled with <see cref="CreateFromContract"/>.</summary>
    [ThreadStatic]
    public static IReadOnlyList<Diagnostic>? LastWarnings;

    public Type? EnumType { get; }

    public Type? CodecType { get; }

    public IReadOnlyList<string> MemberNames => EnumType is null ? [] : Enum.GetNames(EnumType);

    /// <summary>The member the codec resolves <paramref name="text"/> to, or <see langword="null"/> when it is rejected.</summary>
    public string? Parse(string text)
    {
        var arguments = new object?[] { text, null };
        return (bool)_tryParse!.Invoke(null, arguments)! ? Enum.GetName(EnumType!, arguments[1]!) : null;
    }

    /// <summary>Serializes <paramref name="member"/> with the codec converter (the UTF-8 path).</summary>
    public string SerializeWithCodec(string member) => JsonSerializer.Serialize(Enum.Parse(EnumType!, member), EnumType!, _codecJson);

    /// <summary>Reads <paramref name="json"/> with the codec converter; <see langword="null"/> when it is rejected.</summary>
    public string? DeserializeWithCodec(string json)
    {
        try
        {
            return Enum.GetName(EnumType!, JsonSerializer.Deserialize(json, EnumType!, _codecJson)!);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public string? Format(string member) => (string?)_format!.Invoke(null, [Enum.Parse(EnumType!, member)]);

    public string? FormatValue(int value) => (string?)_format!.Invoke(null, [Enum.ToObject(EnumType!, value)]);

    public IReadOnlyList<(string Name, int ILSize)> CodecMethodSizes()
        => CodecType!.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
            .Select(m => (m.Name, m.GetMethodBody()?.GetILAsByteArray()?.Length ?? 0))
            .ToList();

    public static string Contract(IEnumerable<string> values) => JsonSerializer.Serialize(new
    {
        openapi = "3.1.0",
        info = new { title = "codec", version = "1" },
        paths = new { },
        components = new { schemas = new { E = new { type = "string", @enum = values.ToArray() } } },
    });

    public static GeneratedEnumCodec Create(IEnumerable<string> values)
        => CreateFromContract(Contract(values), "E");

    public static GeneratedEnumCodec CreateFromContract(string contract, string enumName, string userSource = "")
    {
        var (result, compilation) = GeneratorTestHelper.RunGenerator(userSource, [("openapi.json", contract)], includeJsonUnionReference: true);
        var source = string.Join("\n", result.GeneratedTrees.Where(t => t.FilePath.EndsWith("Dtos.g.cs", StringComparison.Ordinal)).Select(t => t.GetText().ToString()));
        var generatorDiagnostics = result.Diagnostics;
        var full = GeneratorTestHelper.WithFrameworkReferences(compilation);
        var diagnostics = full.GetDiagnostics();
        var errors = diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        LastWarnings = diagnostics.Where(d => d.Severity == DiagnosticSeverity.Warning).ToList();
        if (errors.Count > 0)
            return new GeneratedEnumCodec(source, errors, generatorDiagnostics, null, null);

        using var stream = new MemoryStream();
        var emit = full.Emit(stream);
        if (!emit.Success)
            return new GeneratedEnumCodec(source, emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList(), generatorDiagnostics, null, null);

        stream.Position = 0;
        var context = new AssemblyLoadContext("codec-" + Guid.NewGuid(), isCollectible: true);
        var assembly = context.LoadFromStream(stream);
        var enumType = assembly.GetType($"TestProject.Openapi.Contracts.{enumName}", throwOnError: true)!;
        var codec = assembly.GetType($"TestProject.Openapi.Contracts.MinimalOpenApiEnumCodecs+{enumName}Codec");
        return new GeneratedEnumCodec(source, [], generatorDiagnostics, enumType, codec);
    }
}