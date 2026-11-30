using System.Text;

using MinimalOpenAPI.Abstractions.Models;

namespace MinimalOpenAPI.Generator.CodeGen;

/// <summary>
/// Binds generated enums in route, query, header, cookie and form inputs with their codecs (#141).
/// <para>
/// Minimal APIs parse enums with <c>Enum.TryParse</c>, which reads C# member names and numbers but
/// not the authored OpenAPI values. For an operation with such inputs, the generated mapping binds
/// <c>EnumParameter&lt;TEnum, TCodec&gt;</c> adapters instead (an <c>IParsable</c> type, so binding,
/// required/optional handling and 400 responses stay with the framework), through internal binding
/// models that mirror the handler's <c>Parameters</c> and multipart <c>Request</c> records (same
/// names, binding attributes, defaults and validation attributes), and projects them to the handler's
/// types before invoking it. Handlers are unchanged; endpoint filters and endpoint metadata observe
/// the binding types. Operations without enum inputs are mapped as before.
/// </para>
/// </summary>
internal sealed class EnumBindingEmitter
{
    private const string Adapter = "global::MinimalOpenAPI.Enums.EnumParameter";
    private const string OptionalAdapter = "global::MinimalOpenAPI.Enums.OptionalEnumParameter";

    private readonly HashSet<string> _generatedEnums;
    private readonly string _contractsNamespace;

    private EnumBindingEmitter(HashSet<string> generatedEnums, string contractsNamespace)
    {
        _generatedEnums = generatedEnums;
        _contractsNamespace = contractsNamespace;
    }

    /// <summary>Collects the generated enums of the document (component enums that are not mapped to existing types).</summary>
    public static EnumBindingEmitter Create(
        IReadOnlyDictionary<string, OpenApiSchema> schemas,
        SchemaDirectionalityAnalysis directionality,
        string contractsNamespace)
    {
        var references = directionality.References(SchemaGenerationScope.Neutral);
        var generated = new HashSet<string>(StringComparer.Ordinal);
        foreach (var schema in schemas)
        {
            if (schema.Value.Enum is not null && !directionality.IsMapped(schema.Key))
                generated.Add($"global::{contractsNamespace}.{references.ResolveTypeName(schema.Key)}");
        }

        return new EnumBindingEmitter(generated, contractsNamespace);
    }

    /// <summary>The binding plan of one operation, or <see langword="null"/> when it binds no generated enum.</summary>
    public OperationEnumBinding? Plan(
        OpenApiOperation operation,
        string handlerType,
        SchemaDirectionalityAnalysis directionality,
        IReadOnlyDictionary<string, OpenApiSchema> schemas)
    {
        var references = directionality.References(SchemaGenerationScope.Neutral);

        var path = new Dictionary<string, BindingType>(StringComparer.Ordinal);
        foreach (var parameter in operation.Parameters.Where(static p => p.Location == ParameterLocation.Path))
        {
            var type = TypeMapper.MapSchema(parameter.Schema, contractsNamespace: _contractsNamespace, resolveReference: references);
            if (Resolve(type, optionalForm: false) is { IsArray: false } binding)
                path[parameter.Name] = binding;
        }

        var nonPath = operation.Parameters.Where(static p => p.Location != ParameterLocation.Path).ToList();
        var parameters = nonPath
            .Select(p => (Parameter: p, Type: TypeMapper.MapSchema(p.Schema, nullable: !p.Required, contractsNamespace: _contractsNamespace, resolveReference: references)))
            .Select(entry => (entry.Parameter, entry.Type, Binding: Resolve(entry.Type, optionalForm: false)))
            .ToList();
        var bindParameters = parameters.Any(static entry => entry.Binding is not null);

        IReadOnlyList<MultipartFormRecord>? formRecords = null;
        HashSet<string>? twins = null;
        if (TypeMapper.ShouldGenerateMultipartFormBody(operation.RequestBody))
        {
            formRecords = MultipartFormModel.Create(
                TypeMapper.GetInlineRequestBodyTypeName(), operation.RequestBody!.Schema!, directionality, schemas, [], _contractsNamespace);

            // Records listing an enum field, and the records containing them, are bound through twins.
            twins = new HashSet<string>(StringComparer.Ordinal);
            foreach (var record in formRecords)
            {
                if (record.Fields.Any(field => field.NestedRecord is { } nested ? twins.Contains(nested) : Resolve(field.CSharpType, optionalForm: field.Nullable) is not null))
                    twins.Add(record.TypeName);
            }

            if (twins.Count == 0)
            {
                formRecords = null;
                twins = null;
            }
        }

        if (path.Count == 0 && !bindParameters && formRecords is null)
            return null;

        return new OperationEnumBinding(
            this,
            TypeMapper.ToPascalCase(operation.OperationId) + "EndpointBinding",
            handlerType,
            operation.OperationId,
            path,
            bindParameters ? parameters.Select(static entry => (entry.Parameter, entry.Type, entry.Binding)).ToList() : null,
            formRecords,
            twins);
    }

    /// <summary>The adapter that binds a value of C# type <paramref name="type"/>, or <see langword="null"/> when it is not a generated enum.</summary>
    internal BindingType? Resolve(string type, bool optionalForm)
    {
        var nullable = type.EndsWith("?", StringComparison.Ordinal);
        var core = nullable ? type.Substring(0, type.Length - 1) : type;
        var isArray = core.EndsWith("[]", StringComparison.Ordinal);
        var element = isArray ? core.Substring(0, core.Length - 2) : core;
        if (!_generatedEnums.Contains(element))
            return null;

        var codec = EnumCodecEmitter.CodecTypeName(_contractsNamespace, element.Substring($"global::{_contractsNamespace}.".Length));
        if (isArray)
            return new BindingType($"{Adapter}<{element}, {codec}>[]{(nullable ? "?" : string.Empty)}", IsArray: true);

        // An optional form field binds a non-nullable OptionalEnumParameter: a missing field leaves the
        // default adapter, an empty one binds an adapter without value, and both convert to null.
        if (nullable && optionalForm)
            return new BindingType($"{OptionalAdapter}<{element}, {codec}>", IsArray: false);

        return new BindingType($"{Adapter}<{element}, {codec}>{(nullable ? "?" : string.Empty)}", IsArray: false);
    }
}

/// <summary>The adapter type bound for a generated enum input.</summary>
/// <param name="Type">The C# type the mapping binds (an adapter, an adapter array, nullable or not).</param>
/// <param name="IsArray">Whether the input is an array of the enum.</param>
internal sealed record BindingType(string Type, bool IsArray)
{
    /// <summary>
    /// The expression projecting the bound <paramref name="value"/> to the handler's enum type: the
    /// adapters convert implicitly (lifted for nullable adapters); arrays are projected element by element.
    /// </summary>
    public string Project(string value)
        => IsArray ? $"global::MinimalOpenAPI.Enums.EnumParameter.Unwrap({value})" : value;
}

/// <summary>How one operation binds its generated enum inputs.</summary>
internal sealed class OperationEnumBinding
{
    private readonly EnumBindingEmitter _emitter;
    private readonly string _handlerType;
    private readonly string _operationId;
    private readonly IReadOnlyDictionary<string, BindingType> _path;
    private readonly IReadOnlyList<(OpenApiParameter Parameter, string Type, BindingType? Binding)>? _parameters;
    private readonly IReadOnlyList<MultipartFormRecord>? _formRecords;
    private readonly HashSet<string>? _twins;

    public OperationEnumBinding(
        EnumBindingEmitter emitter,
        string className,
        string handlerType,
        string operationId,
        IReadOnlyDictionary<string, BindingType> path,
        IReadOnlyList<(OpenApiParameter Parameter, string Type, BindingType? Binding)>? parameters,
        IReadOnlyList<MultipartFormRecord>? formRecords,
        HashSet<string>? twins)
    {
        _emitter = emitter;
        ClassName = className;
        _handlerType = handlerType;
        _operationId = operationId;
        _path = path;
        _parameters = parameters;
        _formRecords = formRecords;
        _twins = twins;
    }

    /// <summary>The generated static class holding the operation's binding models.</summary>
    public string ClassName { get; }

    /// <summary>The adapter bound for the path parameter <paramref name="name"/>, if it is a generated enum.</summary>
    public BindingType? PathBinding(string name) => _path.TryGetValue(name, out var binding) ? binding : null;

    /// <summary>Whether the <c>[AsParameters]</c> record is bound through a binding model.</summary>
    public bool BindsParameters => _parameters is not null;

    /// <summary>Whether the multipart request record is bound through a binding model.</summary>
    public bool BindsForm => _formRecords is not null;

    /// <summary>The type of the bound <c>[AsParameters]</c> binding model.</summary>
    public string ParametersType => $"{ClassName}.Parameters";

    /// <summary>The type of the bound multipart binding model.</summary>
    public string FormType => $"{ClassName}.{TypeMapper.GetInlineRequestBodyTypeName()}";

    /// <summary>The expression projecting the bound <c>[AsParameters]</c> model <paramref name="variable"/> to the handler's record.</summary>
    public string ProjectParameters(string variable) => Project(variable, $"{_handlerType}.Parameters", nullable: false);

    /// <summary>The expression projecting the bound multipart model <paramref name="variable"/> to the handler's record.</summary>
    public string ProjectForm(string variable) => Project(variable, $"{_handlerType}.{TypeMapper.GetInlineRequestBodyTypeName()}", nullable: true) + "!";

    // Binding models implement IHandlerArgument<T>.ToHandlerArgument explicitly: their properties are named
    // after authored parameters and fields, so a public method could collide with one of them.
    private static string HandlerArgument(string handlerType) => $"global::MinimalOpenAPI.IHandlerArgument<{handlerType}>";

    private static string Project(string variable, string handlerType, bool nullable)
        => nullable
            ? $"(({HandlerArgument(handlerType)}?){variable})?.ToHandlerArgument()"
            : $"(({HandlerArgument(handlerType)}){variable}).ToHandlerArgument()";

    /// <summary>Emits the operation's binding models.</summary>
    public void Emit(StringBuilder sb)
    {
        sb.AppendLine();
        sb.AppendLine($"    /// <summary>Binding models of the <c>{_operationId}</c> operation: generated enums are bound with their codecs and projected to the handler's types.</summary>");
        sb.AppendLine($"    internal static class {ClassName}");
        sb.AppendLine("    {");
        var first = true;
        if (_parameters is not null)
        {
            EmitParameters(sb);
            first = false;
        }

        if (_formRecords is not null)
        {
            foreach (var record in _formRecords.Where(r => _twins!.Contains(r.TypeName)))
            {
                if (!first)
                    sb.AppendLine();
                EmitFormRecord(sb, record);
                first = false;
            }
        }

        sb.AppendLine("    }");
    }

    private void EmitParameters(StringBuilder sb)
    {
        const string indent = "            ";
        sb.AppendLine($"        /// <summary>Binds <see cref=\"{_handlerType}.Parameters\"/>.</summary>");
        sb.AppendLine($"        internal sealed class Parameters : global::MinimalOpenAPI.IHandlerArgument<{_handlerType}.Parameters>");
        sb.AppendLine("        {");
        foreach (var (parameter, type, binding) in _parameters!)
        {
            var name = TypeMapper.ToPascalCase(parameter.Name);
            if (HandlerBaseGenerator.GetBindingAttribute(parameter) is { } attribute)
                sb.AppendLine($"{indent}{attribute}");
            foreach (var validation in ValidationAttributeEmitter.GetAttributes(parameter.Schema, indent))
                sb.AppendLine(validation);

            var boundType = binding?.Type ?? type;
            var initializer = HandlerBaseGenerator.GetDefaultInitializer(parameter.Schema);
            if (initializer is not null)
                sb.AppendLine($"{indent}public {boundType} {name} {{ get; init; }} = {initializer};");
            else if (parameter.Required && !type.EndsWith("?", StringComparison.Ordinal))
                sb.AppendLine($"{indent}public {boundType} {name} {{ get; init; }} = default!;");
            else
                sb.AppendLine($"{indent}public {boundType} {name} {{ get; init; }}");
            sb.AppendLine();
        }

        sb.AppendLine($"{indent}{_handlerType}.Parameters {HandlerArgument($"{_handlerType}.Parameters")}.ToHandlerArgument() => new()");
        sb.AppendLine($"{indent}{{");
        foreach (var (parameter, _, binding) in _parameters!)
        {
            var name = TypeMapper.ToPascalCase(parameter.Name);
            sb.AppendLine($"{indent}    {name} = {binding?.Project(name) ?? name},");
        }

        sb.AppendLine($"{indent}}};");
        sb.AppendLine("        }");
    }

    private void EmitFormRecord(StringBuilder sb, MultipartFormRecord record)
    {
        const string indent = "            ";
        sb.AppendLine($"        /// <summary>Binds <see cref=\"{_handlerType}.{record.TypeName}\"/>.</summary>");
        sb.AppendLine($"        internal sealed class {record.TypeName} : global::MinimalOpenAPI.IHandlerArgument<{_handlerType}.{record.TypeName}>");
        sb.AppendLine("        {");
        var projections = new List<string>(record.Fields.Count);
        foreach (var field in record.Fields)
        {
            string boundType;
            string projection;
            if (field.NestedRecord is { } nested)
            {
                var twin = _twins!.Contains(nested);
                boundType = (twin ? nested : $"{_handlerType}.{nested}") + (field.Nullable ? "?" : string.Empty);
                projection = !twin ? field.CSharpName
                    : Project(field.CSharpName, $"{_handlerType}.{nested}", field.Nullable);
            }
            else if (_emitter.Resolve(field.CSharpType, optionalForm: field.Nullable) is { } binding)
            {
                boundType = binding.Type;
                projection = binding.Project(field.CSharpName);
            }
            else
            {
                boundType = field.CSharpType;
                projection = field.CSharpName;
            }

            sb.AppendLine($"{indent}[global::Microsoft.AspNetCore.Mvc.FromForm(Name = \"{field.Name}\")]");
            sb.AppendLine($"{indent}public {(field.IsRequiredMember ? "required " : string.Empty)}{boundType} {field.CSharpName} {{ get; init; }}");
            sb.AppendLine();
            projections.Add($"{indent}    {field.CSharpName} = {projection},");
        }

        sb.AppendLine($"{indent}{_handlerType}.{record.TypeName} {HandlerArgument($"{_handlerType}.{record.TypeName}")}.ToHandlerArgument() => new()");
        sb.AppendLine($"{indent}{{");
        foreach (var projection in projections)
            sb.AppendLine(projection);
        sb.AppendLine($"{indent}}};");
        sb.AppendLine("        }");
    }
}