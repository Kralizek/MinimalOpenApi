using System.Text;

using MinimalOpenAPI.Abstractions.Models;

namespace MinimalOpenAPI.Generator.CodeGen;

/// <summary>
/// Binds generated enums in route, query, header, cookie and form inputs with their codecs (#141).
/// <para>
/// Minimal APIs parse enums with <c>Enum.TryParse</c>, which reads C# member names and numbers but
/// not the authored OpenAPI values. For an operation with such inputs, the generated mapping binds
/// <c>EnumParameter&lt;TEnum, TCodec&gt;</c> adapters instead (an <c>IParsable</c> type, so binding,
/// required/optional handling and 400 responses stay with the framework), through a binding
/// model that mirrors the handler's <c>Parameters</c> record (same names, binding attributes, defaults
/// and validation attributes), and projects it to the handler's types before invoking it. Multipart
/// bodies are always bound through a binding model, field by field, with or without enums (see
/// <see cref="MultipartFormBinding"/>). Handlers are unchanged; endpoint filters and endpoint metadata
/// observe the binding types. Other operations are mapped with the handler's own types.
/// </para>
/// </summary>
internal sealed class EnumBindingEmitter
{
    private const string Adapter = "global::MinimalOpenAPI.Enums.EnumParameter";
    private const string OptionalAdapter = "global::MinimalOpenAPI.Enums.OptionalEnumParameter";

    private readonly HashSet<string> _generatedEnums;
    private readonly HashSet<string> _enumsWithEmptyMember;
    private readonly string _contractsNamespace;

    private EnumBindingEmitter(HashSet<string> generatedEnums, HashSet<string> enumsWithEmptyMember, string contractsNamespace)
    {
        _generatedEnums = generatedEnums;
        _enumsWithEmptyMember = enumsWithEmptyMember;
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
        var withEmptyMember = new HashSet<string>(StringComparer.Ordinal);
        foreach (var schema in schemas)
        {
            if (schema.Value.Enum is null || directionality.IsMapped(schema.Key))
                continue;

            var type = $"global::{contractsNamespace}.{references.ResolveTypeName(schema.Key)}";
            generated.Add(type);
            if (schema.Value.Enum.Contains(string.Empty))
                withEmptyMember.Add(type);
        }

        return new EnumBindingEmitter(generated, withEmptyMember, contractsNamespace);
    }

    /// <summary>Whether the generated enum <paramref name="enumType"/> has an authored empty value.</summary>
    internal bool AcceptsEmpty(string enumType) => _enumsWithEmptyMember.Contains(enumType);

    internal bool CanBindCookie(OpenApiSchema schema, SchemaReferenceResolver references)
    {
        if (references.Resolve(schema).Mapping is { } mapped)
            return mapped.SupportsCookieBinding is not false;

        var type = TypeMapper.MapSchema(schema, contractsNamespace: _contractsNamespace, resolveReference: references).TrimEnd('?');
        return _generatedEnums.Contains(type)
            || type is "string" or "int" or "long" or "bool" or "float" or "double"
                or "global::System.Guid" or "global::System.DateOnly" or "global::System.DateTimeOffset";
    }

    /// <summary>
    /// The binding plan of one operation, or <see langword="null"/> when its inputs are bound as the
    /// handler declares them (no generated enum and no multipart body).
    /// </summary>
    public OperationBinding? Plan(
        OpenApiOperation operation,
        string handlerType,
        SchemaDirectionalityAnalysis directionality,
        IReadOnlyDictionary<string, OpenApiSchema> schemas,
        bool markComplexFormsForValidation)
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
            .Select(entry => (entry.Parameter, entry.Type, Binding: ResolveParameter(entry.Parameter, entry.Type),
                ReferencedDefault: HandlerBaseGenerator.GetReferencedParameterDefault(entry.Parameter, entry.Type, references).Expression))
            .ToList();
        var bindParameters = parameters.Any(static entry => entry.Binding is not null
            || entry.ReferencedDefault is not null || entry.Parameter.Location == ParameterLocation.Cookie);

        // A multipart body is always bound field by field (see MultipartFormBinding).
        var className = TypeMapper.ToPascalCase(operation.OperationId) + "EndpointBinding";
        MultipartFormBinding? form = null;
        MultipartFormBinding? runtimeForm = null;
        if (TypeMapper.ShouldGenerateMultipartFormBody(operation.RequestBody))
        {
            var formRecords = MultipartFormModel.Create(
                TypeMapper.GetInlineRequestBodyTypeName(), operation.RequestBody!.Schema!, directionality, schemas, [], _contractsNamespace);
            form = new MultipartFormBinding(this, handlerType, formRecords, schemas, directionality.IsMapped, references,
                directionality, _contractsNamespace, bindingClass: className);
            // A form with a shape that needs the framework's complex form mapper binds all its mapped components with it.
            if (form.Mode == MultipartBindingMode.Runtime && form.Nodes.Count > 0)
            {
                var cause = form.ComplexFields.ToArray();
                form = new MultipartFormBinding(this, handlerType, formRecords, schemas, directionality.IsMapped, references, bindingClass: className)
                {
                    RuntimeCauseFields = cause,
                };
            }
            // A form constructing mapped components falls back to the framework's complex form mapper when the
            // regular phase finds that they cannot be constructed: both bindings are generated.
            if (form.Mode == MultipartBindingMode.Constructed)
                runtimeForm = new MultipartFormBinding(this, handlerType, formRecords, schemas, directionality.IsMapped, references, typePrefix: "Runtime", bindingClass: className);
        }

        if (path.Count == 0 && !bindParameters && form is null)
            return null;

        return new OperationBinding(
            className,
            handlerType,
            operation.OperationId,
            path,
            bindParameters || (markComplexFormsForValidation && form?.Mode == MultipartBindingMode.Runtime && parameters.Count != 0)
                ? parameters : null,
            references,
            form,
            runtimeForm);
    }

    private BindingType? ResolveParameter(OpenApiParameter parameter, string type)
    {
        var binding = Resolve(type, optionalForm: false);
        // Query and header enums have no wire value for null. Keep required presence distinct from CLR nullability.
        return parameter.Required && parameter.Location is ParameterLocation.Query or ParameterLocation.Header
            && binding is { IsArray: false }
            ? binding with { Type = binding.Type.TrimEnd('?') }
            : binding;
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
        var acceptsEmpty = AcceptsEmpty(element);
        if (isArray)
            return new BindingType($"{Adapter}<{element}, {codec}>[]{(nullable ? "?" : string.Empty)}", IsArray: true, acceptsEmpty);

        // An optional form field binds a non-nullable OptionalEnumParameter: a missing field leaves the
        // default adapter, an empty one binds an adapter without value, and both convert to null.
        if (nullable && optionalForm)
            return new BindingType($"{OptionalAdapter}<{element}, {codec}>", IsArray: false, AcceptsEmpty: true);

        return new BindingType($"{Adapter}<{element}, {codec}>{(nullable ? "?" : string.Empty)}", IsArray: false, acceptsEmpty);
    }
}

/// <summary>The adapter type bound for a generated enum input.</summary>
/// <param name="Type">The C# type the mapping binds (an adapter, an adapter array, nullable or not).</param>
/// <param name="IsArray">Whether the input is an array of the enum.</param>
/// <param name="AcceptsEmpty">Whether the adapter parses an empty scalar or array element successfully.</param>
internal sealed record BindingType(string Type, bool IsArray, bool AcceptsEmpty)
{
    /// <summary>
    /// The expression projecting the bound <paramref name="value"/> to the handler's enum type: the
    /// adapters convert implicitly (lifted for nullable adapters); arrays are projected element by element.
    /// </summary>
    public string Project(string value)
        => IsArray ? $"global::MinimalOpenAPI.Enums.EnumParameter.Unwrap({value})" : value;
}

/// <summary>How one operation binds its generated enum inputs and its multipart body.</summary>
internal sealed class OperationBinding
{
    private readonly string _handlerType;
    private readonly string _operationId;
    private readonly IReadOnlyDictionary<string, BindingType> _path;
    private readonly IReadOnlyList<(OpenApiParameter Parameter, string Type, BindingType? Binding, string? ReferencedDefault)>? _parameters;
    private readonly SchemaReferenceResolver _references;

    public OperationBinding(
        string className,
        string handlerType,
        string operationId,
        IReadOnlyDictionary<string, BindingType> path,
        IReadOnlyList<(OpenApiParameter Parameter, string Type, BindingType? Binding, string? ReferencedDefault)>? parameters,
        SchemaReferenceResolver references,
        MultipartFormBinding? form,
        MultipartFormBinding? runtimeForm = null)
    {
        ClassName = className;
        _handlerType = handlerType;
        _operationId = operationId;
        _path = path;
        _parameters = parameters;
        _references = references;
        Form = form;
        RuntimeForm = runtimeForm;
    }

    /// <summary>The field-by-field binding of the multipart body, or <see langword="null"/> without one.</summary>
    public MultipartFormBinding? Form { get; }

    /// <summary>
    /// The complex form binding a <see cref="MultipartBindingMode.Constructed"/> form falls back to, or <see langword="null"/>.
    /// </summary>
    public MultipartFormBinding? RuntimeForm { get; }

    /// <summary>The operation id.</summary>
    public string OperationId => _operationId;

    /// <summary>The generated static class holding the operation's binding models.</summary>
    public string ClassName { get; }

    /// <summary>The adapter bound for the path parameter <paramref name="name"/>, if it is a generated enum.</summary>
    public BindingType? PathBinding(string name) => _path.TryGetValue(name, out var binding) ? binding : null;

    /// <summary>Whether the <c>[AsParameters]</c> record is bound through a binding model.</summary>
    public bool BindsParameters => _parameters is not null;

    internal IEnumerable<OpenApiParameter> EnumParametersRejectingEmpty()
    {
        if (_parameters is null)
            yield break;

        foreach (var entry in _parameters)
        {
            if (entry.Parameter.Location is ParameterLocation.Query or ParameterLocation.Header
                && entry.Binding is { AcceptsEmpty: false } binding
                && (!binding.IsArray || entry.Parameter.Location == ParameterLocation.Query))
                yield return entry.Parameter;
        }
    }

    /// <summary>
    /// The generated static class, in the endpoints namespace, that holds the binding models of every operation.
    /// </summary>
    /// <remarks>
    /// Binding models are public (and hidden from IntelliSense) on every target framework and generation path:
    /// ASP.NET Core's validation generator only validates <c>[AsParameters]</c> types it can access, and the
    /// .NET 10 generator skips internal ones. Handler signatures never reference them.
    /// </remarks>
    public const string ContainerName = "MinimalOpenApiEndpointBindings";

    /// <summary>The type of the bound <c>[AsParameters]</c> binding model.</summary>
    public string ParametersType => $"{ContainerName}.{ClassName}.Parameters";

    /// <summary>The type of the bound multipart binding model.</summary>
    public string FormType => $"{ContainerName}.{ClassName}.{Form?.RootTypeName ?? TypeMapper.GetInlineRequestBodyTypeName()}";

    /// <summary>The type of the complex binding model a constructed form falls back to.</summary>
    public string RuntimeFormType => $"{ContainerName}.{ClassName}.{RuntimeForm!.RootTypeName}";

    /// <summary>The expression projecting the bound <c>[AsParameters]</c> model <paramref name="variable"/> to the handler's record.</summary>
    public string ProjectParameters(string variable) => Project(variable, $"{_handlerType}.Parameters", nullable: false);

    /// <summary>The expression projecting the bound multipart model <paramref name="variable"/> to the handler's record.</summary>
    public string ProjectForm(string variable) => Project(
        Form is { RequiresComplexBinding: true } ? $"({variable} ?? new {FormType}())" : variable,
        $"{_handlerType}.{TypeMapper.GetInlineRequestBodyTypeName()}", nullable: false);

    /// <summary>The expression projecting the bound complex fallback model <paramref name="variable"/> to the handler's record.</summary>
    public string ProjectRuntimeForm(string variable) => Project(
        $"({variable} ?? new {RuntimeFormType}())",
        $"{_handlerType}.{TypeMapper.GetInlineRequestBodyTypeName()}", nullable: false);

    // Binding models implement IHandlerArgument<T>.ToHandlerArgument explicitly: their properties are named
    // after authored parameters and fields, so a public method could collide with one of them.
    internal const string EditorBrowsableNever = "[global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]";

    /// <summary>Emits the container class holding the binding models of <paramref name="bindings"/>.</summary>
    public static void EmitContainer(StringBuilder sb, IReadOnlyList<OperationBinding> bindings, bool markComplexFormsForValidation)
    {
        if (bindings.Count == 0)
            return;

        sb.AppendLine();
        sb.AppendLine("/// <summary>Binding models of the generated endpoints (MinimalOpenAPI infrastructure, not for direct use).</summary>");
        sb.AppendLine(EditorBrowsableNever);
        TypeMapper.AppendGeneratedAttributes(sb);
        sb.AppendLine($"public static class {ContainerName}");
        sb.AppendLine("{");
        foreach (var binding in bindings)
            binding.Emit(sb, markComplexFormsForValidation);
        sb.AppendLine("}");
    }

    private static string HandlerArgument(string handlerType) => $"global::MinimalOpenAPI.IHandlerArgument<{handlerType}>";

    private static string Project(string variable, string handlerType, bool nullable)
        => nullable
            ? $"(({HandlerArgument(handlerType)}?){variable})?.ToHandlerArgument()"
            : $"(({HandlerArgument(handlerType)}){variable}).ToHandlerArgument()";

    /// <summary>Emits the operation's binding models.</summary>
    private void Emit(StringBuilder sb, bool markComplexFormsForValidation)
    {
        sb.AppendLine();
        sb.AppendLine($"    /// <summary>Binding models of the <c>{_operationId}</c> operation, projected to the handler's types.</summary>");
        sb.AppendLine($"    {EditorBrowsableNever}");
        sb.AppendLine($"    public static class {ClassName}");
        sb.AppendLine("    {");
        var first = true;
        if (_parameters is not null)
        {
            EmitParameters(sb, markComplexFormsForValidation && Form?.Mode == MultipartBindingMode.Runtime);
            first = false;
        }

        if (Form is not null)
        {
            if (!first)
                sb.AppendLine();
            Form.Emit(sb, markComplexFormsForValidation);
        }

        if (RuntimeForm is not null)
        {
            sb.AppendLine();
            RuntimeForm.Emit(sb, markComplexFormsForValidation);
        }

        sb.AppendLine("    }");
    }

    private void EmitParameters(StringBuilder sb, bool markForValidation)
    {
        const string indent = "            ";
        sb.AppendLine($"        /// <summary>Binds <see cref=\"{_handlerType}.Parameters\"/>.</summary>");
        if (markForValidation)
            ValidationAttributeEmitter.MarkValidatableType(sb);
        sb.AppendLine($"        {EditorBrowsableNever}");
        sb.AppendLine($"        public sealed class Parameters : global::MinimalOpenAPI.IHandlerArgument<{_handlerType}.Parameters>");
        sb.AppendLine("        {");
        if (markForValidation)
            ValidationAttributeEmitter.RestoreValidatableTypeWarnings(sb);
        foreach (var (parameter, type, binding, _) in _parameters!)
        {
            var name = TypeMapper.ToPascalCase(parameter.Name);
            if (parameter.Location == ParameterLocation.Cookie)
            {
                sb.AppendLine($"{indent}public Cookie_{name} {name} {{ get; init; }} = default!;");
                sb.AppendLine();
                continue;
            }

            if (HandlerBaseGenerator.GetBindingAttribute(parameter) is { } attribute)
                sb.AppendLine($"{indent}{attribute}");
            var boundType = binding?.Type ?? type;
            foreach (var validation in ValidationAttributeEmitter.GetParameterAttributes(parameter, _references, boundType, indent))
                sb.AppendLine(validation);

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
        foreach (var (parameter, type, binding, referencedDefault) in _parameters!)
        {
            var name = TypeMapper.ToPascalCase(parameter.Name);
            var source = parameter.Location == ParameterLocation.Cookie ? $"{name}.Value" : name;
            var value = binding?.Project(source) ?? source;
            if (referencedDefault is not null)
                value = $"({type}){value} ?? {referencedDefault}";
            sb.AppendLine($"{indent}    {name} = {value},");
        }

        sb.AppendLine($"{indent}}};");
        sb.AppendLine("        }");

        foreach (var (parameter, type, binding, _) in _parameters!)
        {
            if (parameter.Location == ParameterLocation.Cookie)
                EmitCookie(sb, parameter, binding?.Type ?? type);
        }
    }

    private void EmitCookie(StringBuilder sb, OpenApiParameter parameter, string boundType)
    {
        var className = "Cookie_" + TypeMapper.ToPascalCase(parameter.Name);
        var valueTask = $"global::System.Threading.Tasks.ValueTask<{className}?>";
        var cookieName = CSharpStringLiteral.Quote(parameter.Name);
        var missing = parameter.Required ? $"({className}?)null" : $"new {className}({HandlerBaseGenerator.GetDefaultInitializer(parameter.Schema) ?? "default"})";
        sb.AppendLine();
        sb.AppendLine($"        {EditorBrowsableNever}");
        sb.AppendLine($"        public sealed class {className}({boundType} value)");
        sb.AppendLine("        {");
        foreach (var validation in ValidationAttributeEmitter.GetPropertyAttributes(parameter.Schema, _references, boundType, "            "))
            sb.AppendLine(validation);
        sb.AppendLine($"            public {boundType} Value {{ get; }} = value;");
        sb.AppendLine();
        sb.AppendLine($"            public static {valueTask} BindAsync(global::Microsoft.AspNetCore.Http.HttpContext context)");
        sb.AppendLine("            {");
        sb.AppendLine($"                if (!context.Request.Cookies.TryGetValue({cookieName}, out var raw))");
        sb.AppendLine($"                    return new {valueTask}({missing});");
        var parseType = boundType.TrimEnd('?');
        if (parseType is "string" or "global::System.String")
            sb.AppendLine($"                return new {valueTask}(new {className}(raw));");
        else
        {
            var provider = parseType is "bool" or "global::System.Boolean" ? string.Empty : "global::System.Globalization.CultureInfo.InvariantCulture, ";
            sb.AppendLine($"                return {parseType}.TryParse(raw, {provider}out {parseType} parsed) ? new {valueTask}(new {className}(parsed)) : new {valueTask}(({className}?)null);");
        }
        sb.AppendLine("            }");
        sb.AppendLine("        }");
    }
}