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
/// </para>
/// <para>
/// Components mapped to existing CLR types (<c>&lt;MinimalOpenApiType&gt;</c>) are bound field by field too, from
/// their authored properties (objects) or items (primitive collections), and constructed by a method the regular
/// compilation phase implements after inspecting the CLR type (see <see cref="MappedFormConstruction"/>). The
/// constructed value is cached, so it is built at most once per request and form path. Forms containing shapes
/// that cannot be bound field by field (arrays of objects, dictionaries, <c>allOf</c>), and forms whose mapped types
/// cannot be constructed, retain the framework's complex form mapper (<see cref="MultipartBindingMode.Runtime"/>),
/// mapped in the regular phase where the Request Delegate Generator does not see it.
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
    private readonly SchemaDirectionalityAnalysis? _directionality;
    private readonly string? _contractsNamespace;
    private readonly string _typePrefix;
    private readonly string _bindingClass;
    private readonly Dictionary<string, MappedNode> _nodes = new(StringComparer.Ordinal);
    private readonly List<MappedNode> _orderedNodes = new();

    /// <summary>Creates the binding of a multipart form.</summary>
    /// <param name="enums">The enum adapters of the document.</param>
    /// <param name="handlerType">The handler base type.</param>
    /// <param name="records">The form records, the request record last.</param>
    /// <param name="schemas">The document's component schemas.</param>
    /// <param name="isMapped">Whether a component is mapped to an existing CLR type.</param>
    /// <param name="directionality">
    /// The document's directionality analysis, to bind mapped components field by field; <see langword="null"/> binds
    /// them through the framework's complex form mapper.
    /// </param>
    /// <param name="contractsNamespace">The contracts namespace.</param>
    /// <param name="typePrefix">The prefix of the binding model types (the complex runtime binding of a constructed form).</param>
    /// <param name="bindingClass">The operation's binding class, which names the generated construction methods.</param>
    public MultipartFormBinding(EnumBindingEmitter enums, string handlerType, IReadOnlyList<MultipartFormRecord> records,
        IReadOnlyDictionary<string, OpenApiSchema> schemas, Func<string, bool> isMapped,
        SchemaDirectionalityAnalysis? directionality = null, string? contractsNamespace = null, string typePrefix = "", string bindingClass = "")
    {
        _enums = enums;
        _handlerType = handlerType;
        _records = records.ToDictionary(static r => r.TypeName, StringComparer.Ordinal);
        _root = records[records.Count - 1];
        _schemas = schemas;
        _isMapped = isMapped;
        _directionality = directionality;
        _contractsNamespace = contractsNamespace;
        _typePrefix = typePrefix;
        _bindingClass = bindingClass;

        // Property names are derived from the C# names along the path; the binding model's own type name,
        // its IFormCollection property and the helper class its projections call are reserved.
        var names = new HashSet<string>(StringComparer.Ordinal) { FormProperty, TypeMapper.GetInlineRequestBodyTypeName(), Helpers };
        CollectLeaves(_root, string.Empty, string.Empty, names);
    }

    /// <summary>The request record.</summary>
    public MultipartFormRecord Root => _root;

    /// <summary>The name of the bound model of the request record.</summary>
    public string RootTypeName => _typePrefix + _root.TypeName;

    /// <summary>The operation's binding class.</summary>
    public string BindingClass => _bindingClass;

    /// <summary>Whether a component schema that is not mapped to a CLR type generates a type named <paramref name="name"/>.</summary>
    public bool GeneratesSchemaType(string name)
        => _schemas.Any(entry => !_isMapped(entry.Key)
                                 && (TypeMapper.NormalizeSchemaTypeName(entry.Key) ?? entry.Key) == name
                                 && DtoGenerator.GeneratesType(entry.Key, entry.Value, _schemas));

    /// <summary>The contracts namespace the form's generated types are declared in.</summary>
    public string? ContractsNamespace => _contractsNamespace;

    /// <summary>How the form is bound.</summary>
    public MultipartBindingMode Mode => RequiresComplexBinding
        ? MultipartBindingMode.Runtime
        : _orderedNodes.Count > 0 ? MultipartBindingMode.Constructed : MultipartBindingMode.Fields;

    /// <summary>The mapped components bound field by field, outermost first.</summary>
    public IReadOnlyList<MappedNode> Nodes => _orderedNodes;

    /// <summary>
    /// Shapes that cannot be bound field by field need the framework's complex form mapper. Putting them in an
    /// AsParameters model crashes RequestDelegateFactory when it builds the endpoint.
    /// </summary>
    public bool RequiresComplexBinding => _orderedLeaves.Any(static leaf => leaf.Kind == LeafKind.Complex);

    /// <summary>The fields bound through the framework's complex form mapper, by wire path.</summary>
    public IEnumerable<string> ComplexFields => _orderedLeaves.Where(static leaf => leaf.Kind == LeafKind.Complex).Select(static leaf => leaf.Path);

    /// <summary>
    /// The fields whose shapes made the whole form bind through the framework's complex form mapper, when its mapped
    /// components could otherwise be bound field by field; <see langword="null"/> means <see cref="ComplexFields"/>.
    /// </summary>
    public IReadOnlyList<string>? RuntimeCauseFields { get; init; }

    /// <summary>Whether a required field is bound through the complex form mapper.</summary>
    public bool HasRequiredComplexField => _orderedLeaves.Any(static leaf => leaf.Kind == LeafKind.Complex && leaf.Field.IsRequired);

    /// <summary>The form record named <paramref name="typeName"/>.</summary>
    public MultipartFormRecord Record(string typeName) => _records[typeName];

    /// <summary>The leaf bound from the dotted wire name <paramref name="path"/>.</summary>
    public Leaf LeafAt(string path) => _leaves[path];

    /// <summary>The mapped component bound from the dotted wire name <paramref name="path"/>, or <see langword="null"/>.</summary>
    public MappedNode? NodeAt(string path) => _nodes.TryGetValue(path, out var node) ? node : null;

    private static string Unique(string name, HashSet<string> names)
    {
        var unique = name;
        for (var i = 2; !names.Add(unique); i++)
            unique = name + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return unique;
    }

    // A mapped node's name, whose every member name in the binding model is free: the validated property, the
    // construction method, the cached value and its state.
    private static string UniqueNode(string name, HashSet<string> names)
    {
        var unique = name;
        for (var i = 2; NodeMembers(unique).Any(names.Contains); i++)
            unique = name + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
        foreach (var member in NodeMembers(unique))
            names.Add(member);
        return unique;
    }

    private static string[] NodeMembers(string property) => [property, "Construct" + property, CacheField(property), CacheField(property) + "Constructed"];

    private static string CacheField(string property) => "__" + property;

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

            if (CollectNode(field, path, name, names, topLevel: true) is not null)
                continue;

            AddLeaf(CreateLeaf(path, Unique(name, names), field), field, names);
        }
    }

    private void AddLeaf(Leaf leaf, MultipartFormField field, HashSet<string> names)
    {
        if (leaf.Kind is LeafKind.ScalarArray or LeafKind.EnumArray
            && !leaf.Opaque
            && Validations(field.Schema, string.Empty).Any())
        {
            var bound = leaf.Property + "Bound";
            for (var i = 2; !names.Add(bound); i++)
                bound = leaf.Property + "Bound" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
            leaf = leaf with { BoundProperty = bound };
        }

        _leaves[leaf.Path] = leaf;
        _orderedLeaves.Add(leaf);
    }

    /// <summary>
    /// Binds a field referencing a component mapped to an existing CLR type field by field, when its shape allows it:
    /// an object whose properties are scalars, enums, strings, files, arrays of those, or other such mapped components;
    /// or an array of scalars, enums or strings. Returns <see langword="null"/> otherwise (the field is then bound
    /// through the framework's complex form mapper).
    /// </summary>
    private MappedNode? CollectNode(MultipartFormField field, string path, string name, HashSet<string> names, bool topLevel)
    {
        if (_directionality is null
            || field.Schema.Reference is not { } reference
            || !_isMapped(reference)
            || !IsConstructibleShape(reference, new HashSet<string>(StringComparer.Ordinal))
            || _directionality.ResolveMapped(reference) is not { } mapped)
            return null;

        var resolved = _schemas[reference];
        var property = UniqueNode(name, names);
        if (TypeMapper.IsInlineObject(resolved))
        {
            var record = MultipartFormModel.CreateMappedRecord(mapped.TypeName, resolved, _directionality, _schemas, _contractsNamespace);
            var node = new MappedNode(path, property, field, mapped.TypeName, reference, MappedNodeKind.Object, record.Fields, Items: null, topLevel);
            _nodes[path] = node;
            _orderedNodes.Add(node);
            foreach (var member in record.Fields)
            {
                var memberPath = path + "." + member.Name;
                var memberName = property + "_" + member.CSharpName;
                if (CollectNode(member, memberPath, memberName, names, topLevel: false) is null)
                    AddLeaf(CreateLeaf(memberPath, Unique(memberName, names), member) with { Opaque = true }, member, names);
            }
            return node;
        }

        // A primitive collection: bound as an array of its items, then constructed.
        var items = TypeMapper.MapFormFieldSchema(
            new OpenApiSchema { Type = "array", Items = resolved.Items },
            nullable: field.Nullable,
            contractsNamespace: _contractsNamespace,
            resolveReference: _directionality.References(SchemaGenerationScope.Neutral));
        var itemsField = field with { CSharpType = items, Schema = new OpenApiSchema { Type = "array", Items = resolved.Items } };
        var leaf = CreateLeaf(path, Unique(property + "Items", names), itemsField) with { Opaque = true };
        AddLeaf(leaf, itemsField, names);
        var collection = new MappedNode(path, property, field, mapped.TypeName, reference, MappedNodeKind.Collection, [], leaf, topLevel);
        _nodes[path] = collection;
        _orderedNodes.Add(collection);
        return collection;
    }

    // Whether a mapped component can be bound field by field: see CollectNode.
    private bool IsConstructibleShape(string reference, HashSet<string> visiting)
    {
        if (!visiting.Add(reference) || !_schemas.TryGetValue(reference, out var resolved))
            return false;

        try
        {
            // A collection of files binds as a file list, not as an array of its items: it is not constructed.
            if (resolved.Items is { } items)
                return items.Items is null && !TypeMapper.IsFormFileSchema(items)
                       && !IsComplex(items, new HashSet<string>(StringComparer.Ordinal)) && !IsArrayReference(items);

            if (!TypeMapper.IsInlineObject(resolved) || resolved.AllOf.Count > 0)
                return false;

            foreach (var property in resolved.Properties.Values)
            {
                if (_directionality is not null && !_directionality.ShouldIncludeProperty(property, SchemaGenerationScope.Request))
                    continue;
                if (TypeMapper.IsFormFileSchema(property) || TypeMapper.IsFormFileArraySchema(property))
                    continue;
                if (property.Reference is { } nested && _isMapped(nested) && _schemas.TryGetValue(nested, out var nestedSchema)
                    && (TypeMapper.IsInlineObject(nestedSchema) || nestedSchema.Items is not null))
                {
                    if (!IsConstructibleShape(nested, visiting))
                        return false;
                    continue;
                }

                if (IsComplex(property, new HashSet<string>(StringComparer.Ordinal)) || IsArrayReference(property)
                    || (property.Items is { } propertyItems && (propertyItems.Items is not null || IsArrayReference(propertyItems))))
                    return false;
            }

            return true;
        }
        finally
        {
            visiting.Remove(reference);
        }
    }

    // An unmapped component that is itself an array: it is not a form leaf.
    private bool IsArrayReference(OpenApiSchema schema)
        => schema.Reference is { } reference && !_isMapped(reference)
           && _schemas.TryGetValue(reference, out var resolved) && resolved.Items is not null;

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
            // Fields of mapped components are opaque: the consumer's type owns their validation.
            var validations = leaf.Opaque ? [] : Validations(leaf.Field.Schema, indent).ToList();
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

        foreach (var node in _orderedNodes)
            EmitNode(sb, node, indent);

        sb.AppendLine();
        sb.AppendLine($"{indent}{handlerRequest} global::MinimalOpenAPI.IHandlerArgument<{handlerRequest}>.ToHandlerArgument()");
        sb.AppendLine($"{indent}    => {Construct(_root, string.Empty, indent + "    ")};");
        sb.AppendLine("        }");
    }

    // A mapped component is constructed at most once per request and form path. The outermost ones are also exposed
    // as properties, so that ASP.NET Core validation (AddValidation()) validates the constructed values with the
    // validation metadata of the consumer's types.
    private void EmitNode(StringBuilder sb, MappedNode node, string indent)
    {
        var field = CacheField(node.Property);
        sb.AppendLine();
        sb.AppendLine($"{indent}private {node.ClrType} {field} = default!;");
        sb.AppendLine($"{indent}private bool {field}Constructed;");
        sb.AppendLine();
        sb.AppendLine($"{indent}internal {node.ClrType} Construct{node.Property}()");
        sb.AppendLine($"{indent}{{");
        sb.AppendLine($"{indent}    if (!{field}Constructed)");
        sb.AppendLine($"{indent}    {{");
        sb.AppendLine($"{indent}        {field} = {Helpers}.{ConstructMethod(node)}(this);");
        sb.AppendLine($"{indent}        {field}Constructed = true;");
        sb.AppendLine($"{indent}    }}");
        sb.AppendLine();
        sb.AppendLine($"{indent}    return {field};");
        sb.AppendLine($"{indent}}}");
        if (!node.TopLevel)
            return;

        sb.AppendLine();
        sb.AppendLine($"{indent}/// <summary>The constructed <c>{Literal(node.Path).Trim('"')}</c> field, validated as the consumer's type.</summary>");
        sb.AppendLine($"{indent}public {node.ClrType}? {node.Property} => {Presence(node, FormProperty)} && {Helpers}.{CanConstructMethod(node)}(this) ? Construct{node.Property}() : null;");
    }

    /// <summary>The generated method constructing <paramref name="node"/>, declared in the mapping class.</summary>
    public string ConstructMethod(MappedNode node) => $"Construct{_bindingClass}_{node.Property}";

    /// <summary>
    /// The generated method telling whether <paramref name="node"/> can be constructed: when the form contains every
    /// property its schema requires, and its form is bound field by field.
    /// </summary>
    public string CanConstructMethod(MappedNode node) => $"CanConstruct{_bindingClass}_{node.Property}";

    /// <summary>
    /// The expression testing whether the form contains a value of <paramref name="node"/>: one of the fields of a
    /// mapped object binds (not merely a key with its prefix), or the collection's field is present.
    /// </summary>
    public string Presence(MappedNode node, string form)
    {
        var tests = new List<string>();
        if (node.Items is { } items)
        {
            tests.Add(LeafPresence(items, form));
        }
        else
        {
            foreach (var member in node.Members)
            {
                var memberPath = node.Path + "." + member.Name;
                tests.Add(NodeAt(memberPath) is { } nested ? Presence(nested, form) : LeafPresence(LeafAt(memberPath), form));
            }
        }

        return tests.Count switch
        {
            0 => "false",
            1 => tests[0],
            _ => "(" + string.Join(" || ", tests) + ")",
        };
    }

    /// <summary>The expression testing whether the form contains <paramref name="leaf"/>.</summary>
    public static string LeafPresence(Leaf leaf, string form) => leaf.Kind switch
    {
        LeafKind.File => $"{form}.Files.GetFile({Literal(leaf.Path)}) is not null",
        LeafKind.FileArray => $"{form}.Files.GetFiles({Literal(leaf.Path)}).Count > 0",
        _ => $"{form}.ContainsKey({Literal(leaf.Path)})",
    };

    // Keep the pre-existing complex-form path for opaque mapped objects, including enum adapters and
    // nested records. Do not infer the CLR object's members from the authored schema.
    private void EmitComplexRecord(StringBuilder sb, MultipartFormRecord record)
    {
        const string indent = "            ";
        var handlerRequest = $"{_handlerType}.{record.TypeName}";
        sb.AppendLine($"        /// <summary>Binds <see cref=\"{handlerRequest}\"/> through the framework's complex form mapper.</summary>");
        sb.AppendLine($"        {OperationBinding.EditorBrowsableNever}");
        sb.AppendLine($"        public sealed class {_typePrefix}{record.TypeName} : global::MinimalOpenAPI.IHandlerArgument<{handlerRequest}>");
        sb.AppendLine("        {");
        foreach (var field in record.Fields)
        {
            var type = field.NestedRecord is { } nested
                ? _typePrefix + nested + "?"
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
        if (NodeAt(pathPrefix + field.Name) is { } node)
            return $"{Presence(node, FormProperty)} && {Helpers}.{CanConstructMethod(node)}(this) ? Construct{node.Property}() : {(field.Nullable ? "null" : "default!")}";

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

    /// <summary>
    /// The expression projecting <paramref name="leaf"/> to the handler record's field type, reading the binding model
    /// through <paramref name="receiver"/> (empty inside the model, <c>model.</c> from the construction methods).
    /// </summary>
    public static string ProjectLeaf(Leaf leaf, string receiver = "")
    {
        var field = leaf.Field;
        var forgive = field.Nullable ? string.Empty : "!";
        var path = Literal(leaf.Path);
        var form = receiver + FormProperty;
        var property = receiver + leaf.Property;
        var bound = receiver + leaf.BoundProperty;
        var present = $"{form}.ContainsKey({path})";
        return leaf.Kind switch
        {
            LeafKind.File or LeafKind.String => property + forgive,
            LeafKind.FileArray => $"{form}.Files.GetFiles({path})",
            LeafKind.StringArray => $"{Helpers}.{StringArrayHelperName}({form}, {path}){forgive}",
            LeafKind.ScalarArray => $"({present} ? {bound} : null){forgive}",
            LeafKind.EnumArray => $"({present} ? global::MinimalOpenAPI.Enums.EnumParameter.Unwrap({bound}) : null){forgive}",
            LeafKind.Enum => field.Nullable ? EnumValue(leaf, path, receiver) : $"({EnumValue(leaf, path, receiver)}).GetValueOrDefault()",
            _ => field.Nullable ? property : $"{property} ?? default!",
        };
    }

    // The Request Delegate Generator binds an empty value of a nullable parameter to null without parsing
    // it, so an authored empty member is parsed from the form when nothing was bound.
    private static string EnumValue(Leaf leaf, string path, string receiver)
    {
        var property = receiver + leaf.Property;
        if (!leaf.AcceptsEmpty)
            return $"{property}?.Value";

        var adapter = leaf.BoundType!.Substring(0, leaf.BoundType.Length - 1);
        return $"({property} ?? ({Helpers}.{MultipartRequiredFieldsFilterEmitter.HasEmptyValueHelperName}({receiver}{FormProperty}, {path}) ? ({leaf.BoundType}){adapter}.Parse(string.Empty, null) : null))?.Value";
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

        /// <summary>Whether the leaf is a field of a mapped component, whose constraints the consumer's type owns.</summary>
        public bool Opaque { get; init; }
    }
}

/// <summary>How a multipart form is bound.</summary>
internal enum MultipartBindingMode
{
    /// <summary>Field by field, with generated records only.</summary>
    Fields,

    /// <summary>
    /// Field by field, with components mapped to existing CLR types constructed by methods the regular phase
    /// implements; the regular phase falls back to <see cref="Runtime"/> binding when they cannot be constructed.
    /// </summary>
    Constructed,

    /// <summary>Through the framework's complex form mapper, mapped in the regular phase.</summary>
    Runtime,
}

/// <summary>What a mapped component bound field by field is.</summary>
internal enum MappedNodeKind
{
    /// <summary>An object constructed from its authored properties.</summary>
    Object,

    /// <summary>A collection constructed from the items of an array field.</summary>
    Collection,
}

/// <summary>A form field referencing a component mapped to an existing CLR type, bound field by field.</summary>
/// <param name="Path">The dotted wire name.</param>
/// <param name="Property">The binding model's name for it (its construction method, cache and validated property).</param>
/// <param name="Field">The field, as the handler record (or the enclosing mapped object) declares it.</param>
/// <param name="ClrType">The fully qualified mapped CLR type.</param>
/// <param name="Schema">The mapped component's name.</param>
/// <param name="Kind">Whether it is an object or a collection.</param>
/// <param name="Members">The authored properties of an object.</param>
/// <param name="Items">The array leaf of a collection.</param>
/// <param name="TopLevel">Whether it is not a member of another mapped object.</param>
internal sealed record MappedNode(
    string Path,
    string Property,
    MultipartFormField Field,
    string ClrType,
    string Schema,
    MappedNodeKind Kind,
    IReadOnlyList<MultipartFormField> Members,
    MultipartFormBinding.Leaf? Items,
    bool TopLevel);