using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace AotProbe.PreCompilationRelay;

/// <summary>
/// Adds every <c>*.g.cs</c> additional file to the compilation before it exists, so other generators
/// (the Request Delegate Generator, the System.Text.Json source generator, ASP.NET Core's validation
/// generator) see it like user code. Pre-compilation inputs may not depend on the compilation or on
/// syntax: additional files and options qualify.
/// <para>
/// With <c>AotProbeAutoJson=true</c> (experiment 4) it also emits, per OpenAPI document, a
/// <c>JsonSerializerContext</c> of every request body and response payload of its endpoints, and its
/// registration. The type list is derived from the generated endpoint code here; a production generator
/// would compute it from the document model that produced that code.
/// </para>
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class PreCompilationRelayGenerator : IIncrementalGenerator
{
    private const string Marker = "/MinimalOpenAPI/";

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var files = context.AdditionalTextsProvider
            .Where(static file => file.Path.EndsWith(".g.cs", System.StringComparison.OrdinalIgnoreCase))
            .Select(static (file, ct) => (Path: file.Path.Replace('\\', '/'), Text: file.GetText(ct)?.ToString()));

        context.RegisterPreCompilationSourceOutput(files, static (spc, file) =>
        {
            if (file.Text is not null)
            {
                spc.AddSource(HintName(file.Path), SourceText.From(file.Text, Encoding.UTF8));
            }
        });

        var autoJson = context.AnalyzerConfigOptionsProvider.Select(static (options, _) =>
            options.GlobalOptions.TryGetValue("build_property.AotProbeAutoJson", out var value)
            && string.Equals(value, "true", System.StringComparison.OrdinalIgnoreCase));

        var documents = files
            .Where(static file => file.Text is not null)
            .Select(static (file, ct) => JsonTypes.Collect(file.Path, file.Text!, ct))
            .Where(static types => types is not null)
            .Collect()
            .Combine(autoJson)
            .Select(static (input, _) => input.Right ? JsonTypes.ByDocument(input.Left!) : ImmutableArray<JsonTypes.Document>.Empty);

        context.RegisterPreCompilationSourceOutput(documents, static (spc, all) =>
        {
            foreach (var document in all)
            {
                spc.AddSource($"{document.Namespace}.MinimalOpenApiJson.g.cs", JsonTypes.Emit(document));
            }
        });
    }

    private static string HintName(string path)
    {
        // The path below .../MinimalOpenAPI/, which is unique across documents.
        var index = path.LastIndexOf(Marker, System.StringComparison.Ordinal);
        return index >= 0 ? path.Substring(index + Marker.Length) : System.IO.Path.GetFileName(path);
    }
}

/// <summary>Derives the JSON payload types of generated endpoint code.</summary>
internal static class JsonTypes
{
    /// <summary>The types of one generated file: its namespace and fully qualified payload types.</summary>
    public sealed class FileTypes(string ns, ImmutableArray<string> types)
    {
        public string Namespace { get; } = ns;

        public ImmutableArray<string> Types { get; } = types;
    }

    public sealed class Document(string ns, ImmutableArray<string> types)
    {
        public string Namespace { get; } = ns;

        public ImmutableArray<string> Types { get; } = types;
    }

    // HttpResults whose single type argument is serialized as JSON.
    private static readonly HashSet<string> ValueResults = new(System.StringComparer.Ordinal)
    {
        "Ok", "Created", "CreatedAtRoute", "Accepted", "AcceptedAtRoute", "BadRequest", "NotFound", "Conflict",
        "UnprocessableEntity", "InternalServerError", "JsonHttpResult",
    };

    private static readonly HashSet<string> Wrappers = new(System.StringComparer.Ordinal) { "Task", "ValueTask", "Results" };

    /// <summary>Collects the payload types of an operation file (handler base) or mapping file (request bodies).</summary>
    public static FileTypes? Collect(string path, string text, System.Threading.CancellationToken cancellationToken)
    {
        var root = CSharpSyntaxTree.ParseText(text, cancellationToken: cancellationToken).GetCompilationUnitRoot(cancellationToken);
        var ns = root.Members.OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault()?.Name.ToString();
        if (ns is null || !ns.EndsWith(".Endpoints", System.StringComparison.Ordinal))
        {
            return null;
        }

        var types = new List<string>();
        foreach (var handlerBase in root.DescendantNodes().OfType<ClassDeclarationSyntax>().Where(static c => c.Identifier.Text.EndsWith("EndpointBase", System.StringComparison.Ordinal)))
        {
            var nested = handlerBase.Members.OfType<TypeDeclarationSyntax>().ToDictionary(static t => t.Identifier.Text, System.StringComparer.Ordinal);
            foreach (var method in handlerBase.Members.OfType<MethodDeclarationSyntax>().Where(static m => m.Identifier.Text == "HandleAsync"))
            {
                CollectPayloads(method.ReturnType, ns, handlerBase.Identifier.Text, nested, types);
            }
        }

        // Request bodies: [FromBody] parameters of the mapping lambdas.
        foreach (var parameter in root.DescendantNodes().OfType<ParameterSyntax>())
        {
            var fromBody = parameter.AttributeLists.SelectMany(static l => l.Attributes).Any(static a => a.Name.ToString().EndsWith("FromBody", System.StringComparison.Ordinal));
            if (fromBody && parameter.Type is not null)
            {
                types.Add(Qualify(parameter.Type, ns, null, null));
            }
        }

        return types.Count == 0 ? null : new FileTypes(ns, [.. types]);
    }

    public static ImmutableArray<Document> ByDocument(ImmutableArray<FileTypes?> files)
        => [.. files
            .Where(static f => f is not null)
            .GroupBy(static f => f!.Namespace, System.StringComparer.Ordinal)
            .OrderBy(static g => g.Key, System.StringComparer.Ordinal)
            .Select(static g => new Document(g.Key, [.. g.SelectMany(static f => f!.Types).Distinct(System.StringComparer.Ordinal).OrderBy(static t => t, System.StringComparer.Ordinal)]))];

    private static void CollectPayloads(TypeSyntax type, string ns, string handlerBase, Dictionary<string, TypeDeclarationSyntax> nested, List<string> types)
    {
        if (type is NullableTypeSyntax nullable)
        {
            CollectPayloads(nullable.ElementType, ns, handlerBase, nested, types);
            return;
        }

        var name = Rightmost(type);
        if (name is GenericNameSyntax generic)
        {
            if (Wrappers.Contains(generic.Identifier.Text))
            {
                foreach (var argument in generic.TypeArgumentList.Arguments)
                {
                    CollectPayloads(argument, ns, handlerBase, nested, types);
                }
            }
            else if (ValueResults.Contains(generic.Identifier.Text) && generic.TypeArgumentList.Arguments.Count == 1)
            {
                types.Add(Qualify(generic.TypeArgumentList.Arguments[0], ns, handlerBase, nested));
            }

            return;
        }

        // A generated result wrapper (for example NotFoundProblem): its IValueHttpResult<T> payload.
        if (name is IdentifierNameSyntax identifier && nested.TryGetValue(identifier.Identifier.Text, out var wrapper) && wrapper.BaseList is not null)
        {
            foreach (var baseType in wrapper.BaseList.Types)
            {
                if (Rightmost(baseType.Type) is GenericNameSyntax { Identifier.Text: "IValueHttpResult" } value && value.TypeArgumentList.Arguments.Count == 1)
                {
                    types.Add(Qualify(value.TypeArgumentList.Arguments[0], ns, handlerBase, nested));
                }
            }
        }
    }

    private static SimpleNameSyntax? Rightmost(TypeSyntax type)
        => type switch
        {
            QualifiedNameSyntax qualified => qualified.Right,
            AliasQualifiedNameSyntax alias => alias.Name,
            SimpleNameSyntax simple => simple,
            _ => null,
        };

    /// <summary>A fully qualified name: generated code qualifies everything but its own nested types.</summary>
    private static string Qualify(TypeSyntax type, string ns, string? handlerBase, Dictionary<string, TypeDeclarationSyntax>? nested)
    {
        var text = type.ToString();
        if (text.StartsWith("global::", System.StringComparison.Ordinal))
        {
            return text;
        }

        var head = text.Split('.', '<')[0];
        return handlerBase is not null && nested is not null && nested.ContainsKey(head)
            ? $"global::{ns}.{handlerBase}.{text}"
            : $"global::{ns}.{text}";
    }

    public static string Emit(Document document)
    {
        // Unique per compilation: the JSON source generator names its files {Context}.{TypeInfoPropertyName}.g.cs,
        // without the namespace, so same-named contexts of two documents collide and fail the whole generator.
        var segments = document.Namespace.Split('.');
        var context = segments[segments.Length - 2] + "MinimalOpenApiJsonContext";
        return Emit(document, context);
    }

    private static string Emit(Document document, string context)
    {
        var source = new StringBuilder()
            .AppendLine("// <auto-generated/> by the AOT probe's relay generator (experiment 4).")
            .AppendLine("#nullable enable")
            .AppendLine($"namespace {document.Namespace};")
            .AppendLine()
            .AppendLine("/// <summary>JSON metadata of every request body and response payload of this document's endpoints.</summary>");

        // Inline types of different operations share simple names (OkResponse, Request): name every entry.
        var types = document.Types
            .Concat(["global::Microsoft.AspNetCore.Mvc.ProblemDetails", "global::Microsoft.AspNetCore.Http.HttpValidationProblemDetails", "string"])
            .Distinct(System.StringComparer.Ordinal);
        foreach (var type in types)
        {
            source.AppendLine($"[global::System.Text.Json.Serialization.JsonSerializable(typeof({type}), TypeInfoPropertyName = \"{PropertyName(type)}\")]");
        }

        source
            .AppendLine($"internal sealed partial class {context} : global::System.Text.Json.Serialization.JsonSerializerContext;")
            .AppendLine()
            .AppendLine($"/// <summary>Registers <see cref=\"{context}\"/> in the HTTP JSON options, once, before reflection.</summary>")
            .AppendLine("public static class MinimalOpenApiJson")
            .AppendLine("{")
            .AppendLine("    [global::System.Runtime.CompilerServices.ModuleInitializer]")
            .AppendLine("    internal static void Initialize() => global::MinimalOpenAPI.ServiceCollectionExtensions.RegisterGeneratedServices(Register);")
            .AppendLine()
            .AppendLine("    public static void Register(global::Microsoft.Extensions.DependencyInjection.IServiceCollection services)")
            .AppendLine("        => global::Microsoft.Extensions.DependencyInjection.HttpJsonServiceExtensions.ConfigureHttpJsonOptions(services, static options =>")
            .AppendLine("        {")
            .AppendLine("            var chain = options.SerializerOptions.TypeInfoResolverChain;")
            .AppendLine($"            if (chain.Contains({context}.Default))")
            .AppendLine("                return;")
            .AppendLine()
            .AppendLine("            // Before the reflection fallback (JIT), so JIT and Native AOT use the same metadata; after")
            .AppendLine("            // resolvers registered earlier, so an application's context inserted first still wins.")
            .AppendLine("            var index = 0;")
            .AppendLine("            while (index < chain.Count && chain[index] is not global::System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver)")
            .AppendLine("                index++;")
            .AppendLine($"            chain.Insert(index, {context}.Default);")
            .AppendLine("        });")
            .AppendLine("}");
        return source.ToString();
    }

    private static string PropertyName(string type)
    {
        var builder = new StringBuilder();
        foreach (var c in type.Replace("global::", string.Empty))
        {
            builder.Append(char.IsLetterOrDigit(c) ? c : '_');
        }

        // An identifier, never a keyword (TypeInfoPropertyName becomes a property name): String, not string.
        if (builder.Length > 0)
            builder[0] = char.ToUpperInvariant(builder[0]);
        return builder.ToString();
    }
}