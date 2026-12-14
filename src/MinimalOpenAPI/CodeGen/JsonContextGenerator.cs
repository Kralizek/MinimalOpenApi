using System.Text;

using Microsoft.CodeAnalysis.CSharp;

namespace MinimalOpenAPI.Generator.CodeGen;

/// <summary>
/// Generates, for a document whose project generates endpoints, a <c>JsonSerializerContext</c> listing the JSON
/// request and response payloads of its endpoints, so they have source-generated System.Text.Json metadata (#128).
/// </summary>
/// <remarks>
/// <para>
/// The context is only useful when the System.Text.Json source generator sees it, so it is emitted only by the
/// two-phase orchestration, before compilation. The System.Text.Json generator then adds the metadata for every
/// listed type and the types they reach.
/// </para>
/// <para>
/// Two rules come from failures of the System.Text.Json generator (#154): the context's simple name must be
/// unique in the compilation, because the generator names its files after it without the namespace (a collision
/// fails the generator for the whole compilation, CS8785); and every entry gets an explicit
/// <c>TypeInfoPropertyName</c>, because inline types of different operations share simple names (SYSLIB1031).
/// <c>JsonSourceGenerationOptions</c> are left unset, so the application's runtime options stay authoritative.
/// </para>
/// </remarks>
internal static class JsonContextGenerator
{
    /// <summary>
    /// The context's class name, <c>{SpecName}MinimalOpenApiJsonContext_{hash}</c>. The System.Text.Json generator
    /// names its files after the simple name, and a collision with any other context of the compilation (one the
    /// application declares, or one of another generator) fails it for every context. Spec names are unique among
    /// documents (MOA009); the suffix, eight hex digits of the SHA-256 of <c>{RootNamespace}.{SpecName}</c>, makes an
    /// accidental collision with other contexts practically impossible while staying deterministic. The dots of a
    /// dotted spec name are removed from the name (<see cref="TypeMapper.SpecNameIdentifier"/>), not from the hash.
    /// </summary>
    public static string ContextClassName(string rootNamespace, string specName)
        => $"{TypeMapper.SpecNameIdentifier(specName)}MinimalOpenApiJsonContext_{ShortHash(rootNamespace + "." + specName)}";

    /// <summary>The fully qualified (<c>global::</c>) name of a document's context.</summary>
    public static string ContextTypeName(string rootNamespace, string specName)
        => $"global::{rootNamespace}.{specName}.Endpoints.{ContextClassName(rootNamespace, specName)}";

    private static string ShortHash(string value)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(value));
        var sb = new StringBuilder(8);
        for (var i = 0; i < 4; i++)
            sb.Append(bytes[i].ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
        return sb.ToString();
    }

    /// <summary>
    /// The distinct JSON payload types of <paramref name="operations"/>, in order of first use, as the endpoint
    /// mapping names them.
    /// </summary>
    public static IReadOnlyList<string> CollectPayloadTypes(
        IEnumerable<Abstractions.Models.OpenApiOperation> operations,
        string rootNamespace,
        string specName,
        string contractsNamespace,
        SchemaDirectionalityAnalysis directionality,
        SchemaUnionAnalysis unions,
        IReadOnlyDictionary<string, Abstractions.Models.OpenApiSchema> schemas,
        IReadOnlyDictionary<string, MappedClrType> mappedTypes)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<string>();
        foreach (var operation in operations)
        {
            foreach (var (typeName, schema) in EndpointMappingGenerator.GetJsonPayloadTypes(operation, rootNamespace, specName, contractsNamespace, directionality, unions))
            {
                var type = TypeOfOperand(typeName, schema, schemas, mappedTypes);
                if (seen.Add(type))
                    result.Add(type);
            }
        }

        return result;
    }

    /// <summary>
    /// The type to name in <c>typeof</c>. A nullable value type stays nullable (its metadata is that of
    /// <c>Nullable&lt;T&gt;</c>); a nullable reference type loses the annotation, which <c>typeof</c> rejects and
    /// which does not change its metadata.
    /// </summary>
    private static string TypeOfOperand(
        string typeName,
        Abstractions.Models.OpenApiSchema? schema,
        IReadOnlyDictionary<string, Abstractions.Models.OpenApiSchema> schemas,
        IReadOnlyDictionary<string, MappedClrType> mappedTypes)
    {
        if (!typeName.EndsWith("?", StringComparison.Ordinal))
            return typeName;

        var bare = typeName.Substring(0, typeName.Length - 1);
        return IsValueType(bare, schema, schemas, mappedTypes) ? typeName : bare;
    }

    private static readonly HashSet<string> ValueTypeNames = new(StringComparer.Ordinal)
    {
        "bool", "byte", "sbyte", "char", "decimal", "double", "float", "short", "ushort", "int", "uint", "long", "ulong",
        "global::System.Guid", "global::System.DateTime", "global::System.DateTimeOffset", "global::System.DateOnly",
        "global::System.TimeOnly", "global::System.TimeSpan", "global::System.Text.Json.JsonElement",
        "global::System.Int128", "global::System.UInt128", "global::System.Half",
    };

    /// <summary>
    /// Whether the C# type a payload schema maps to is a value type: a well-known struct or keyword, a mapped value
    /// type, a generated enum or a generated union (C# unions are structs).
    /// </summary>
    private static bool IsValueType(
        string typeName,
        Abstractions.Models.OpenApiSchema? schema,
        IReadOnlyDictionary<string, Abstractions.Models.OpenApiSchema> schemas,
        IReadOnlyDictionary<string, MappedClrType> mappedTypes)
    {
        if (ValueTypeNames.Contains(typeName))
            return true;
        if (typeName.EndsWith("[]", StringComparison.Ordinal) || typeName.IndexOf('<') >= 0 || typeName is "string" or "object")
            return false;

        var visited = new HashSet<string>(StringComparer.Ordinal);
        for (var current = schema; current is not null;)
        {
            if (current.Enum is not null || TypeMapper.IsUnionSchema(current))
                return true;
            if (current.Type is "integer" or "number" or "boolean")
                return true;
            if (current.Reference is not { } reference || !visited.Add(reference))
                return false;
            if (mappedTypes.TryGetValue(reference, out var mapped))
                return mapped.IsValueType;
            schemas.TryGetValue(reference, out current);
        }

        return false;
    }

    public static string Generate(string rootNamespace, string specName, IReadOnlyList<string> payloadTypes)
    {
        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated/>");
        sb.AppendLine("#nullable enable");
        sb.AppendLine();
        sb.AppendLine($"namespace {rootNamespace}.{specName}.Endpoints;");
        sb.AppendLine();
        sb.AppendLine("/// <summary>");
        sb.AppendLine("/// Source-generated System.Text.Json metadata of the JSON request and response payloads of this document's");
        sb.AppendLine("/// endpoints. Registered in the HTTP JSON options by the generated service registration.");
        sb.AppendLine("/// </summary>");
        var names = new HashSet<string>(ReservedMemberNames, StringComparer.Ordinal);
        foreach (var type in payloadTypes)
        {
            var name = UniqueName(PropertyName(type), names);
            sb.AppendLine($"[global::System.Text.Json.Serialization.JsonSerializable(typeof({type}), TypeInfoPropertyName = \"{name}\")]");
        }

        sb.AppendLine($"internal sealed partial class {ContextClassName(rootNamespace, specName)} : global::System.Text.Json.Serialization.JsonSerializerContext");
        sb.AppendLine("{");
        sb.AppendLine("}");
        return sb.ToString();
    }

    /// <summary>Members of a generated context that a <c>TypeInfoPropertyName</c> must not repeat.</summary>
    private static readonly string[] ReservedMemberNames = ["Default", "Options", "GeneratedSerializerOptions", "GetTypeInfo"];

    private static readonly Dictionary<string, string> KeywordTypes = new(StringComparer.Ordinal)
    {
        ["bool"] = "Boolean",
        ["byte"] = "Byte",
        ["sbyte"] = "SByte",
        ["char"] = "Char",
        ["decimal"] = "Decimal",
        ["double"] = "Double",
        ["float"] = "Single",
        ["short"] = "Int16",
        ["ushort"] = "UInt16",
        ["int"] = "Int32",
        ["uint"] = "UInt32",
        ["long"] = "Int64",
        ["ulong"] = "UInt64",
        ["string"] = "String",
        ["object"] = "Object",
    };

    /// <summary>
    /// A valid, non-keyword identifier derived from the full type name, for example
    /// <c>global::App.Contracts.Pet[]</c> → <c>App_Contracts_PetArray</c>.
    /// </summary>
    internal static string PropertyName(string typeName)
    {
        // System.Text.Json's generator names its built-in converters after the TypeInfoPropertyName
        // (JsonMetadataServices.GuidConverter), so built-in types keep their default, simple name.
        if (BuiltInSimpleName(typeName) is { } builtIn)
            return builtIn;

        // '[]' and '?' become suffixes of the preceding segment, after keyword types are named by their CLR names.
        var text = typeName.Replace("global::", string.Empty).Replace("[]", "\u0001").Replace("?", "\u0002");
        var sb = new StringBuilder();
        var token = new StringBuilder();
        foreach (var c in text + " ")
        {
            if (char.IsLetterOrDigit(c) || c == '_' || c == '@')
            {
                if (c != '@')
                    token.Append(c);
                continue;
            }

            if (token.Length > 0)
            {
                var segment = token.ToString();
                AppendSegment(KeywordTypes.TryGetValue(segment, out var clrName) ? clrName : segment);
                token.Clear();
            }

            if (c == '\u0001')
                sb.Append("Array");
            else if (c == '\u0002')
                sb.Append("Nullable");
        }

        var name = sb.Length == 0 ? "Type" : sb.ToString();
        if (char.IsDigit(name[0]))
            name = "_" + name;
        if (SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None)
            name = "_" + name;
        return name;

        void AppendSegment(string segment)
        {
            if (sb.Length > 0)
                sb.Append('_');
            sb.Append(segment);
        }
    }

    private static readonly string[] BuiltInNamespaces = ["System.", "System.Text.Json.", "System.Text.Json.Nodes."];

    /// <summary>
    /// The simple name of a non-generic, non-array, non-nullable type declared directly in a namespace whose types
    /// System.Text.Json may serialize with a built-in converter (<c>System.Guid</c> → <c>Guid</c>), or <see langword="null"/>.
    /// </summary>
    private static string? BuiltInSimpleName(string typeName)
    {
        var name = typeName.Replace("global::", string.Empty);
        if (name.IndexOfAny(['<', '[', '?', ',', ' ']) >= 0)
            return null;

        foreach (var ns in BuiltInNamespaces)
        {
            if (name.StartsWith(ns, StringComparison.Ordinal) && name.IndexOf('.', ns.Length) < 0)
                return name.Substring(ns.Length);
        }

        return null;
    }

    private static string UniqueName(string name, HashSet<string> used)
    {
        var candidate = name;
        for (var i = 2; !used.Add(candidate); i++)
            candidate = name + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return candidate;
    }
}