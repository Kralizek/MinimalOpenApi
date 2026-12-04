using System.Text;

using MinimalOpenAPI.Abstractions.Models;

namespace MinimalOpenAPI.Generator.CodeGen;

/// <summary>
/// Binds a <c>multipart/form-data</c> request body field by field and reconstructs the handler's
/// <c>Request</c> record from the bound values (#128).
/// <para>
/// ASP.NET Core binds a complex <c>[FromForm]</c> record through a reflection-based mapper that the
/// Request Delegate Generator does not support (RDG003), and that ignores <c>[FromForm(Name)]</c> on the
/// record's properties. The generated mapping instead binds an <c>[AsParameters]</c> binding model with
/// one nullable <c>[FromForm(Name = "path")]</c> property per scalar, enum, array and file leaf of the
/// form (nested objects flattened with dotted names), so that ASP.NET Core performs every conversion
/// itself, with or without the generator. The model also binds the <c>IFormCollection</c>, which it
/// reads for what the framework cannot bind consistently: string arrays (.NET 10 fails to bind
/// <c>string[]</c> from forms), file lists (the framework cannot bind a named file collection) and the
/// presence of fields (the framework binds an absent array as empty, and has no notion of a nested
/// object). It implements <c>IHandlerArgument&lt;Request&gt;</c> to reconstruct the handler's record.
/// Forms containing opaque mapped complex CLR types retain the framework's complex form mapper instead.
/// </para>
/// </summary>
internal sealed class MultipartFormBinding
{
    /// <summary>Name of the <c>IFormCollection</c> property of the binding model.</summary>
    public const string FormProperty = "Form";

    private readonly EnumBindingEmitter _enums;
    private readonly string _handlerType;
    private readonly Dictionary<string, MultipartFormRecord> _records;
    private readonly MultipartFormRecord _root;
    // Keyed by wire path: a nested record may be shared by several fields (a component reused under
    // different names), and each occurrence binds its own values.
    private readonly Dictionary<string, Leaf> _leaves = new(StringComparer.Ordinal);
    private readonly List<Leaf> _orderedLeaves = new();
    private readonly IReadOnlyDictionary<string, OpenApiSchema> _schemas;
    private readonly Func<string, bool> _isMapped;

    public MultipartFormBinding(EnumBindingEmitter enums, string handlerType, IReadOnlyList<MultipartFormRecord> records,
        IReadOnlyDictionary<string, OpenApiSchema> schemas, Func<string, bool> isMapped)
    {
        _enums = enums;
        _handlerType = handlerType;
        _records = records.ToDictionary(static r => r.TypeName, StringComparer.Ordinal);
        _root = records[records.Count - 1];
        _schemas = schemas;
        _isMapped = isMapped;

        // Property names are derived from the C# names along the path; the binding model's own type name,
        // its IFormCollection property and the helper class its projections call are reserved.
        var names = new HashSet<string>(StringComparer.Ordinal) { FormProperty, TypeMapper.GetInlineRequestBodyTypeName(), Helpers };
        CollectLeaves(_root, string.Empty, string.Empty, names);
    }

    /// <summary>The request record.</summary>
    public MultipartFormRecord Root => _root;

    /// <summary>
    /// Mapped complex CLR types remain opaque to generation and need the framework's complex form mapper.
    /// Putting them in an AsParameters model crashes RequestDelegateFactory when it builds the endpoint.
    /// </summary>
    public bool RequiresComplexBinding => _orderedLeaves.Any(static leaf => leaf.Kind == LeafKind.Complex);

    /// <summary>Whether a required field is bound through the complex form mapper.</summary>
    public bool HasRequiredComplexField => _orderedLeaves.Any(static leaf => leaf.Kind == LeafKind.Complex && leaf.Field.IsRequired);

    /// <summary>The form record named <paramref name="typeName"/>.</summary>
    public MultipartFormRecord Record(string typeName) => _records[typeName];

    /// <summary>The leaf bound from the dotted wire name <paramref name="path"/>.</summary>
    public Leaf LeafAt(string path) => _leaves[path];

    private void CollectLeaves(MultipartFormRecord record, string pathPrefix, string namePrefix, HashSet<string> names)
    {
        foreach (var field in record.Fields)
        {
            var path = pathPrefix + field.Name;
            var name = namePrefix + field.CSharpName;
            if (field.NestedRecord is { } nested)
            {
                CollectLeaves(_records[nested], path + ".", name + "_", names);
                continue;
            }

            var unique = name;
            for (var i = 2; !names.Add(unique); i++)
                unique = name + i.ToString(System.Globalization.CultureInfo.InvariantCulture);

            var leaf = CreateLeaf(path, unique, field);
            if (leaf.Kind is LeafKind.ScalarArray or LeafKind.EnumArray
                && Validations(field.Schema, string.Empty).Any())
            {
                var bound = unique + "Bound";
                for (var i = 2; !names.Add(bound); i++)
                    bound = unique + "Bound" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
                leaf = leaf with { BoundProperty = bound };
            }
            _leaves[path] = leaf;
            _orderedLeaves.Add(leaf);
        }
    }

    private Leaf CreateLeaf(string path, string property, MultipartFormField field)
    {
        if (TypeMapper.IsFormFileSchema(field.Schema))
            return new Leaf(path, property, field, LeafKind.File, "global::Microsoft.AspNetCore.Http.IFormFile?", AcceptsEmpty: true);
        if (TypeMapper.IsFormFileArraySchema(field.Schema))
            return new Leaf(path, property, field, LeafKind.FileArray, BoundType: null, AcceptsEmpty: true);
        if (IsComplex(field.Schema, new HashSet<string>(StringComparer.Ordinal)))
            return new Leaf(path, property, field, LeafKind.Complex, field.CSharpType, AcceptsEmpty: true);

        var core = field.CSharpType.EndsWith("?", StringComparison.Ordinal)
            ? field.CSharpType.Substring(0, field.CSharpType.Length - 1)
            : field.CSharpType;
        if (core == "string")
            return new Leaf(path, property, field, LeafKind.String, "string?", AcceptsEmpty: true);
        if (core == "string[]")
            return new Leaf(path, property, field, LeafKind.StringArray, BoundType: null, AcceptsEmpty: true);

        var isArray = core.EndsWith("[]", StringComparison.Ordinal);
        if (isArray && _enums.Resolve(core + "?", optionalForm: false) is { } arrayBinding)
            return new Leaf(path, property, field, LeafKind.EnumArray, arrayBinding.Type, _enums.AcceptsEmpty(core.Substring(0, core.Length - 2)));
        // A nullable adapter keeps a missing field optional: [AsParameters] treats a non-nullable struct as required.
        if (!isArray && _enums.Resolve(core + "?", optionalForm: true) is { } binding)
            return new Leaf(path, property, field, LeafKind.Enum, binding.Type + "?", _enums.AcceptsEmpty(core));

        // Other scalars and arrays of them: bound nullable, so that the filter (not the binder) decides
        // what a missing field means.
        return new Leaf(path, property, field, isArray ? LeafKind.ScalarArray : LeafKind.Scalar, core + "?", AcceptsEmpty: false);
    }

    private bool IsComplex(OpenApiSchema schema, HashSet<string> visited)
    {
        if (schema.Reference is { } reference)
        {
            if (!visited.Add(reference) || !_schemas.TryGetValue(reference, out var resolved))
                return false;
            // A collection mapped to an existing CLR type is not an array the binder can parse element by element.
            return (_isMapped(reference) && resolved.Items is not null) || IsComplex(resolved, visited);
        }
        return TypeMapper.IsInlineObject(schema) || TypeMapper.IsDictionarySchema(schema) || schema.AllOf.Count > 0
            || (schema.Items is { } items && IsComplex(items, visited));
    }

    // Constraints of a field declared as a reference are those of the referenced component. A component mapped
    // to an existing CLR type is opaque: its schema does not describe the bound value.
    private IEnumerable<string> Validations(OpenApiSchema schema, string indent)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        while (schema.Reference is { } reference)
        {
            if (!visited.Add(reference) || _isMapped(reference) || !_schemas.TryGetValue(reference, out var resolved))
                return [];
            schema = resolved;
        }
        return ValidationAttributeEmitter.GetAttributes(schema, indent);
    }

    /// <summary>Emits the binding model, nested in the operation's binding class.</summary>
    public void Emit(StringBuilder sb)
    {
        if (RequiresComplexBinding)
        {
            foreach (var record in _records.Values)
                EmitComplexRecord(sb, record);
            return;
        }

        const string indent = "            ";
        var handlerRequest = $"{_handlerType}.{_root.TypeName}";
        sb.AppendLine($"        /// <summary>Binds <see cref=\"{handlerRequest}\"/> field by field.</summary>");
        sb.AppendLine($"        {OperationBinding.EditorBrowsableNever}");
        sb.AppendLine($"        public sealed class {_root.TypeName} : global::MinimalOpenAPI.IHandlerArgument<{handlerRequest}>");
        sb.AppendLine("        {");
        sb.AppendLine($"{indent}public global::Microsoft.AspNetCore.Http.IFormCollection {FormProperty} {{ get; init; }} = default!;");
        foreach (var leaf in _orderedLeaves)
        {
            // Constraints are enforced by ASP.NET Core validation when the application opts in with AddValidation().
            var validations = Validations(leaf.Field.Schema, indent).ToList();
            if (leaf.BoundType is null || leaf.BoundProperty != leaf.Property)
            {
                // Validate presence-aware projections, not the empty arrays the framework binds for missing fields.
                if (validations.Count == 0)
                    continue;

                sb.AppendLine();
                foreach (var validation in validations)
                    sb.AppendLine(validation);
                var type = leaf.Kind == LeafKind.FileArray
                    ? "global::System.Collections.Generic.IReadOnlyList<global::Microsoft.AspNetCore.Http.IFormFile>?"
                    : leaf.Field.CSharpType;
                var value = leaf.Kind == LeafKind.FileArray
                    ? $"{FormProperty}.Files.GetFiles({Literal(leaf.Path)}) is {{ Count: > 0 }} files ? files : null"
                    : ProjectLeaf(leaf);
                sb.AppendLine($"{indent}public {type} {leaf.Property} => {value};");
                if (leaf.BoundType is null)
                    continue;
            }

            sb.AppendLine();
            sb.AppendLine($"{indent}[global::Microsoft.AspNetCore.Mvc.FromForm(Name = {Literal(leaf.Path)})]");
            if (leaf.BoundProperty == leaf.Property)
                foreach (var validation in validations)
                    sb.AppendLine(validation);
            sb.AppendLine($"{indent}public {leaf.BoundType} {leaf.BoundProperty} {{ get; init; }}");
        }

        sb.AppendLine();
        sb.AppendLine($"{indent}{handlerRequest} global::MinimalOpenAPI.IHandlerArgument<{handlerRequest}>.ToHandlerArgument()");
        sb.AppendLine($"{indent}    => {Construct(_root, string.Empty, indent + "    ")};");
        sb.AppendLine("        }");
    }

    // Keep the pre-existing complex-form path for opaque mapped objects, including enum adapters and
    // nested records. Do not infer the CLR object's members from the authored schema.
    private void EmitComplexRecord(StringBuilder sb, MultipartFormRecord record)
    {
        const string indent = "            ";
        var handlerRequest = $"{_handlerType}.{record.TypeName}";
        sb.AppendLine($"        /// <summary>Binds <see cref=\"{handlerRequest}\"/> through the framework's complex form mapper.</summary>");
        sb.AppendLine($"        {OperationBinding.EditorBrowsableNever}");
        sb.AppendLine($"        public sealed class {record.TypeName} : global::MinimalOpenAPI.IHandlerArgument<{handlerRequest}>");
        sb.AppendLine("        {");
        foreach (var field in record.Fields)
        {
            var type = field.NestedRecord is { } nested
                ? nested + "?"
                : _enums.Resolve(field.CSharpType, optionalForm: field.Nullable)?.Type ?? field.CSharpType;
            sb.AppendLine($"{indent}[global::Microsoft.AspNetCore.Mvc.FromForm(Name = {Literal(field.Name)})]");
            foreach (var validation in Validations(field.Schema, indent))
                sb.AppendLine(validation);
            sb.AppendLine($"{indent}public {type} {field.CSharpName} {{ get; init; }} = default!;");
        }

        sb.AppendLine();
        sb.AppendLine($"{indent}{handlerRequest} global::MinimalOpenAPI.IHandlerArgument<{handlerRequest}>.ToHandlerArgument() => new()");
        sb.AppendLine($"{indent}{{");
        foreach (var field in record.Fields)
        {
            var value = field.NestedRecord is { } nested
                ? $"((global::MinimalOpenAPI.IHandlerArgument<{_handlerType}.{nested}>?){field.CSharpName})?.ToHandlerArgument(){(field.Nullable ? string.Empty : "!")}"
                : _enums.Resolve(field.CSharpType, optionalForm: field.Nullable)?.Project(field.CSharpName) ?? field.CSharpName;
            sb.AppendLine($"{indent}    {field.CSharpName} = {value},");
        }
        sb.AppendLine($"{indent}}};");
        sb.AppendLine("        }");
    }

    private string Construct(MultipartFormRecord record, string pathPrefix, string indent)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"new {_handlerType}.{record.TypeName}");
        sb.AppendLine($"{indent}{{");
        foreach (var field in record.Fields)
            sb.AppendLine($"{indent}    {field.CSharpName} = {Project(field, pathPrefix, indent + "    ")},");
        sb.Append($"{indent}}}");
        return sb.ToString();
    }

    private string Project(MultipartFormField field, string pathPrefix, string indent)
    {
        var forgive = field.Nullable ? string.Empty : "!";
        if (field.NestedRecord is { } nested)
        {
            var prefix = pathPrefix + field.Name + ".";
            var nestedSb = new StringBuilder();
            nestedSb.AppendLine($"{Helpers}.{MultipartRequiredFieldsFilterEmitter.HasFieldsWithPrefixHelperName}({FormProperty}, {Literal(prefix)})");
            nestedSb.AppendLine($"{indent}    ? {Construct(_records[nested], prefix, indent + "    ")}");
            nestedSb.Append($"{indent}    : null{forgive}");
            return nestedSb.ToString();
        }

        return ProjectLeaf(LeafAt(pathPrefix + field.Name));
    }

    private static string ProjectLeaf(Leaf leaf)
    {
        var field = leaf.Field;
        var forgive = field.Nullable ? string.Empty : "!";
        var path = Literal(leaf.Path);
        var present = $"{FormProperty}.ContainsKey({path})";
        return leaf.Kind switch
        {
            LeafKind.File or LeafKind.String => leaf.Property + forgive,
            LeafKind.FileArray => $"{FormProperty}.Files.GetFiles({path})",
            LeafKind.StringArray => $"{Helpers}.{StringArrayHelperName}({FormProperty}, {path}){forgive}",
            LeafKind.ScalarArray => $"({present} ? {leaf.BoundProperty} : null){forgive}",
            LeafKind.EnumArray => $"({present} ? global::MinimalOpenAPI.Enums.EnumParameter.Unwrap({leaf.BoundProperty}) : null){forgive}",
            LeafKind.Enum => field.Nullable ? EnumValue(leaf, path) : $"({EnumValue(leaf, path)}).GetValueOrDefault()",
            _ => field.Nullable ? leaf.Property : $"{leaf.Property} ?? default!",
        };
    }

    // The Request Delegate Generator binds an empty value of a nullable parameter to null without parsing
    // it, so an authored empty member is parsed from the form when nothing was bound.
    private static string EnumValue(Leaf leaf, string path)
    {
        if (!leaf.AcceptsEmpty)
            return $"{leaf.Property}?.Value";

        var adapter = leaf.BoundType!.Substring(0, leaf.BoundType.Length - 1);
        return $"({leaf.Property} ?? ({Helpers}.{MultipartRequiredFieldsFilterEmitter.HasEmptyValueHelperName}({FormProperty}, {path}) ? ({leaf.BoundType}){adapter}.Parse(string.Empty, null) : null))?.Value";
    }

    /// <summary>The class holding the generated helpers (the endpoint mapping class).</summary>
    public const string Helpers = "MinimalOpenApiGeneratedEndpointRouteBuilderExtensions";

    /// <summary>Name of the generated helper that reads a string array from a form.</summary>
    public const string StringArrayHelperName = "GetFormStrings";

    /// <summary>Emits the helpers shared by the binding models and filters of the mapping class.</summary>
    public static void EmitHelpers(StringBuilder sb)
    {
        sb.AppendLine();
        sb.AppendLine($"    internal static string[]? {StringArrayHelperName}(global::Microsoft.AspNetCore.Http.IFormCollection form, string name)");
        sb.AppendLine("    {");
        sb.AppendLine("        if (!form.TryGetValue(name, out var values))");
        sb.AppendLine("            return null;");
        sb.AppendLine();
        sb.AppendLine("        var result = new string[values.Count];");
        sb.AppendLine("        for (var i = 0; i < result.Length; i++)");
        sb.AppendLine("            result[i] = values[i] ?? string.Empty;");
        sb.AppendLine("        return result;");
        sb.AppendLine("    }");
    }

    private static string Literal(string value)
        => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    /// <summary>How a form leaf is bound.</summary>
    public enum LeafKind
    {
        /// <summary>A string, bound as <c>string?</c>.</summary>
        String,

        /// <summary>A string array, read from the form.</summary>
        StringArray,

        /// <summary>Another scalar (number, boolean, date, uuid, ...), bound nullable.</summary>
        Scalar,

        /// <summary>An array of other scalars, bound as a nullable array.</summary>
        ScalarArray,

        /// <summary>A generated enum, bound with an <c>OptionalEnumParameter</c>.</summary>
        Enum,

        /// <summary>An array of a generated enum, bound as an <c>EnumParameter</c> array.</summary>
        EnumArray,

        /// <summary>A file, bound as <c>IFormFile?</c>.</summary>
        File,

        /// <summary>A file list, read from the form's files.</summary>
        FileArray,

        /// <summary>An opaque mapped object or collection, bound through the complex form mapper.</summary>
        Complex,
    }

    /// <summary>A scalar, enum, array or file field of the form.</summary>
    /// <param name="Path">The dotted wire name.</param>
    /// <param name="Property">The binding model's property name.</param>
    /// <param name="Field">The handler record's field.</param>
    /// <param name="Kind">How the leaf is bound.</param>
    /// <param name="BoundType">The binding model's property type, or <see langword="null"/> when the leaf is read from the form.</param>
    /// <param name="AcceptsEmpty">Whether an empty value is a value of the field (strings, files, enums with an authored empty member).</param>
    public sealed record Leaf(string Path, string Property, MultipartFormField Field, LeafKind Kind, string? BoundType, bool AcceptsEmpty)
    {
        /// <summary>The property the framework binds; constrained arrays validate a separate projection.</summary>
        public string BoundProperty { get; init; } = Property;
    }
}