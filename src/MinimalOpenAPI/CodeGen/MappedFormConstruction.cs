using System.Collections;
using System.Collections.Immutable;
using System.Globalization;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using MinimalOpenAPI.Abstractions.Models;

namespace MinimalOpenAPI.Generator.CodeGen;

/// <summary>An immutable array compared by its elements, for incremental generator models.</summary>
internal readonly struct EquatableArray<T>(ImmutableArray<T> items) : IEquatable<EquatableArray<T>>, IEnumerable<T>
    where T : IEquatable<T>
{
    private readonly ImmutableArray<T> _items = items;

    public ImmutableArray<T> Items => _items.IsDefault ? ImmutableArray<T>.Empty : _items;

    public bool Equals(EquatableArray<T> other) => Items.SequenceEqual(other.Items);

    public override bool Equals(object? obj) => obj is EquatableArray<T> other && Equals(other);

    public override int GetHashCode()
    {
        var hash = 17;
        foreach (var item in Items)
            hash = unchecked((hash * 31) + item.GetHashCode());
        return hash;
    }

    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)Items).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>A CLR type as the construction of a mapped component needs it.</summary>
/// <param name="Core">The fully qualified type, without nullability.</param>
/// <param name="IsValueType">Whether <paramref name="Core"/> is a value type.</param>
/// <param name="IsNullable">Whether it is <c>Nullable&lt;T&gt;</c>, an annotated or a nullable-oblivious reference type.</param>
/// <param name="GenericDefinition">The metadata name of a constructed generic type's definition (<c>System.Collections.Generic.IEnumerable`1</c>).</param>
/// <param name="TypeArgument">The fully qualified type argument of a single-argument generic type.</param>
/// <param name="Unresolved">
/// Whether it names a type the compilation does not have yet: one this generator emits in the same pass, without
/// pre-compilation output. Such names are not qualified, so they are compared by simple names.
/// </param>
internal sealed record ClrTypeRef(string Core, bool IsValueType, bool IsNullable, string? GenericDefinition, string? TypeArgument, bool Unresolved = false)
{
    private static readonly SymbolDisplayFormat Format = SymbolDisplayFormat.FullyQualifiedFormat
        .WithMiscellaneousOptions(SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions | SymbolDisplayMiscellaneousOptions.UseSpecialTypes);

    public static string Display(ITypeSymbol type) => type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString(Format);

    public static ClrTypeRef From(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
            return From(nullable.TypeArguments[0]) with { IsNullable = true };

        string? definition = null;
        string? argument = null;
        if (type is INamedTypeSymbol { IsGenericType: true, TypeArguments.Length: 1 } generic)
        {
            var original = generic.OriginalDefinition;
            definition = original.ContainingNamespace is { IsGlobalNamespace: false } ns
                ? ns.ToDisplayString() + "." + original.MetadataName
                : original.MetadataName;
            argument = Display(generic.TypeArguments[0]);
        }

        return new ClrTypeRef(
            Display(type),
            type.IsValueType,
            !type.IsValueType && type.NullableAnnotation != NullableAnnotation.NotAnnotated,
            definition,
            argument,
            ContainsErrorType(type));
    }

    private static bool ContainsErrorType(ITypeSymbol type) => type switch
    {
        { TypeKind: TypeKind.Error } => true,
        IArrayTypeSymbol array => ContainsErrorType(array.ElementType),
        INamedTypeSymbol named => named.TypeArguments.Any(ContainsErrorType),
        _ => false,
    };
}

/// <summary>A constructor parameter of a mapped type.</summary>
/// <param name="Name">The parameter name.</param>
/// <param name="Type">The parameter type.</param>
/// <param name="DefaultValue">The C# expression of an explicit default value, or <see langword="null"/>.</param>
internal sealed record ClrParameter(string Name, ClrTypeRef Type, string? DefaultValue);

/// <summary>An accessible instance constructor of a mapped type.</summary>
internal sealed record ClrConstructor(EquatableArray<ClrParameter> Parameters, bool SetsRequiredMembers);

/// <summary>How a member of a mapped type can be assigned from the generated assembly.</summary>
internal enum ClrMemberWrite
{
    /// <summary>Not assignable (no accessible setter, or a read-only field).</summary>
    None,

    /// <summary>An accessible setter or a writable field.</summary>
    Set,

    /// <summary>An accessible <c>init</c> accessor.</summary>
    Init,
}

/// <summary>An instance property or field of a mapped type, declared or inherited.</summary>
internal sealed record ClrMember(string Name, ClrTypeRef Type, ClrMemberWrite Write, bool IsRequired);

/// <summary>What the construction of a component mapped to an existing CLR type needs to know about that type.</summary>
/// <param name="TypeName">The fully qualified type.</param>
/// <param name="IsValueType">Whether it is a value type.</param>
/// <param name="CannotInstantiate">Why it cannot be instantiated at all, or <see langword="null"/>.</param>
/// <param name="Constructors">Its instance constructors accessible from the generated assembly, copy constructors excluded.</param>
/// <param name="Members">Its instance properties and fields, the most derived declaration of each name.</param>
/// <param name="ArrayElement">The element of an array type.</param>
/// <param name="AddElements">The parameter types of its accessible single-parameter <c>Add</c> methods, when it is enumerable.</param>
/// <param name="FactoryInput">
/// The input of its <c>IMinimalOpenApiFactory&lt;TSelf, TInput&gt;</c> implementation (an unresolved type when it is
/// the input this generator emits in the same pass), or <see langword="null"/>.
/// </param>
internal sealed record ClrConstructionShape(
    string TypeName,
    bool IsValueType,
    string? CannotInstantiate,
    EquatableArray<ClrConstructor> Constructors,
    EquatableArray<ClrMember> Members,
    string? ArrayElement,
    EquatableArray<string> AddElements,
    ClrTypeRef? FactoryInput = null)
{
    private const string SetsRequiredMembersAttribute = "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute";

    /// <summary>Inspects <paramref name="type"/> from the point of view of <paramref name="compilation"/>'s assembly.</summary>
    public static ClrConstructionShape FromSymbol(ITypeSymbol type, Compilation compilation)
    {
        var within = compilation.Assembly;
        bool Accessible(ISymbol symbol) => compilation.IsSymbolAccessibleWithin(symbol, within);

        if (type is IArrayTypeSymbol array)
        {
            return new ClrConstructionShape(ClrTypeRef.Display(type), false, null, default, default,
                array.Rank == 1 ? ClrTypeRef.Display(array.ElementType) : null, default);
        }

        if (type is not INamedTypeSymbol named)
            return new ClrConstructionShape(ClrTypeRef.Display(type), type.IsValueType, "it is not a class or struct", default, default, null, default);

        string? cannot = named switch
        {
            { TypeKind: TypeKind.Interface } => "it is an interface",
            { IsAbstract: true } => "it is abstract",
            { IsStatic: true } => "it is static",
            { TypeKind: not (TypeKind.Class or TypeKind.Struct) } => "it is not a class or struct",
            _ => null,
        };

        var constructors = ImmutableArray.CreateBuilder<ClrConstructor>();
        foreach (var constructor in named.InstanceConstructors)
        {
            if (!Accessible(constructor))
                continue;
            // A record's copy constructor is not a construction strategy.
            if (constructor.Parameters.Length == 1 && SymbolEqualityComparer.Default.Equals(constructor.Parameters[0].Type, named))
                continue;

            var parameters = constructor.Parameters
                .Select(static p => new ClrParameter(p.Name, ClrTypeRef.From(p.Type), DefaultValue(p)))
                .ToImmutableArray();
            var setsRequired = constructor.GetAttributes().Any(static a => a.AttributeClass?.ToDisplayString() == SetsRequiredMembersAttribute);
            constructors.Add(new ClrConstructor(new EquatableArray<ClrParameter>(parameters), setsRequired));
        }

        var members = new Dictionary<string, ClrMember>(StringComparer.Ordinal);
        for (var current = named; current is not null; current = current.BaseType)
        {
            foreach (var member in current.GetMembers())
            {
                if (member.IsStatic || members.ContainsKey(member.Name) || member.IsImplicitlyDeclared && member is not IPropertySymbol)
                    continue;

                switch (member)
                {
                    case IPropertySymbol { IsIndexer: false } property:
                        var write = property.SetMethod is { } setter && Accessible(setter)
                            ? setter.IsInitOnly ? ClrMemberWrite.Init : ClrMemberWrite.Set
                            : ClrMemberWrite.None;
                        members[property.Name] = new ClrMember(property.Name, ClrTypeRef.From(property.Type), write, property.IsRequired);
                        break;
                    case IFieldSymbol { AssociatedSymbol: null } field:
                        var fieldWrite = !field.IsReadOnly && !field.IsConst && Accessible(field) ? ClrMemberWrite.Set : ClrMemberWrite.None;
                        members[field.Name] = new ClrMember(field.Name, ClrTypeRef.From(field.Type), fieldWrite, field.IsRequired);
                        break;
                }
            }
        }

        var adds = ImmutableArray.CreateBuilder<string>();
        if (named.AllInterfaces.Any(static i => i.SpecialType == SpecialType.System_Collections_IEnumerable)
            || named.SpecialType == SpecialType.System_Collections_IEnumerable)
        {
            for (var current = named; current is not null; current = current.BaseType)
            {
                foreach (var add in current.GetMembers("Add").OfType<IMethodSymbol>())
                {
                    if (!add.IsStatic && add.Parameters.Length == 1 && Accessible(add))
                        adds.Add(ClrTypeRef.Display(add.Parameters[0].Type));
                }
            }
        }

        return new ClrConstructionShape(
            ClrTypeRef.Display(named),
            named.IsValueType,
            cannot,
            new EquatableArray<ClrConstructor>(constructors.ToImmutable()),
            new EquatableArray<ClrMember>(members.Values.OrderBy(static m => m.Name, StringComparer.Ordinal).ToImmutableArray()),
            null,
            new EquatableArray<string>(adds.Distinct().ToImmutableArray()),
            Factory(named));
    }

    // The TInput of IMinimalOpenApiFactory<TSelf, TInput> implemented with TSelf = type.
    private static ClrTypeRef? Factory(INamedTypeSymbol type)
    {
        foreach (var candidate in type.AllInterfaces)
        {
            var definition = candidate.OriginalDefinition;
            if (definition.MetadataName == "IMinimalOpenApiFactory`2"
                && definition.ContainingNamespace?.ToDisplayString() == "MinimalOpenAPI"
                && candidate.TypeArguments.Length == 2
                && SymbolEqualityComparer.Default.Equals(candidate.TypeArguments[0], type))
                return ClrTypeRef.From(candidate.TypeArguments[1]);
        }

        return null;
    }

    private static string? DefaultValue(IParameterSymbol parameter)
    {
        if (!parameter.HasExplicitDefaultValue)
            return null;

        var value = parameter.ExplicitDefaultValue;
        var type = ClrTypeRef.Display(parameter.Type);
        if (value is null)
            return $"default({(parameter.Type.IsValueType ? type : type + "?")})";

        var literal = value switch
        {
            string text => SymbolDisplay.FormatLiteral(text, quote: true),
            char character => SymbolDisplay.FormatLiteral(character, quote: true),
            bool flag => flag ? "true" : "false",
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => null,
        };
        return literal is null ? null : $"({type})({literal})";
    }
}

/// <summary>
/// Plans and emits, in the regular compilation phase, the construction of the components mapped to existing CLR types
/// that a multipart form binds field by field (see <see cref="MultipartFormBinding"/>), and the operation's fallback
/// to the framework's complex form mapper when they cannot be constructed.
/// <para>
/// Construction is conventional and checked: an accessible parameterless constructor, or the only accessible
/// constructor whose parameters all match authored fields; then every remaining authored field assigned to a member
/// of the same name (case-insensitively) and a compatible type. Optional fields are assigned only when the form
/// contains them, so that the type's initializers keep their values; C# <c>required</c> members are always assigned.
/// The construction does not guess: an authored field without a member, an incompatible type, an unassignable member,
/// an optional field of an <c>init</c>-only member, or an unassigned <c>required</c> member make the operation fall back.
/// </para>
/// </summary>
internal static class MappedFormConstruction
{
    private static readonly HashSet<string> ArrayInterfaces = new(StringComparer.Ordinal)
    {
        "System.Collections.Generic.IEnumerable`1",
        "System.Collections.Generic.IReadOnlyList`1",
        "System.Collections.Generic.IReadOnlyCollection`1",
        "System.Collections.Generic.IList`1",
        "System.Collections.Generic.ICollection`1",
    };

    private static readonly HashSet<string> FileListInterfaces = new(StringComparer.Ordinal)
    {
        "System.Collections.Generic.IEnumerable`1",
        "System.Collections.Generic.IReadOnlyList`1",
        "System.Collections.Generic.IReadOnlyCollection`1",
    };

    private const string FileList = "global::System.Collections.Generic.IReadOnlyList<global::Microsoft.AspNetCore.Http.IFormFile>";

    /// <summary>The construction of a form's mapped components, or why the form falls back to runtime binding.</summary>
    /// <param name="RuntimeReason">Why the operation binds through the framework's complex form mapper, or <see langword="null"/>.</param>
    /// <param name="Bodies">The construction method bodies, by node, when <paramref name="RuntimeReason"/> is <see langword="null"/>.</param>
    /// <param name="Factories">
    /// The nodes created by the mapped type's <c>IMinimalOpenApiFactory</c> implementation, with the expression testing
    /// that the form contains every property their schema requires (<c>true</c> when it requires none).
    /// </param>
    internal sealed record Plan(string? RuntimeReason, IReadOnlyDictionary<MappedNode, string> Bodies, IReadOnlyDictionary<MappedNode, string>? Factories = null);

    /// <summary>Plans the construction of <paramref name="form"/>'s mapped components with the inspected CLR types.</summary>
    public static Plan PlanForm(MultipartFormBinding form, IReadOnlyDictionary<string, ClrConstructionShape> shapes)
    {
        if (form.Mode == MultipartBindingMode.Runtime)
        {
            var fields = string.Join("', '", form.RuntimeCauseFields ?? form.ComplexFields);
            return new Plan($"the form field(s) '{fields}' cannot be bound field by field (arrays of objects, dictionaries and allOf are bound by the framework's complex form mapper)", new Dictionary<MappedNode, string>());
        }

        var bodies = new Dictionary<MappedNode, string>();
        var factories = new Dictionary<MappedNode, string>();
        foreach (var node in form.Nodes)
        {
            if (!shapes.TryGetValue(node.ClrType, out var shape))
                return new Plan($"the type '{Strip(node.ClrType)}' of form field '{node.Path}' could not be inspected", bodies);

            string reason;
            var body = shape.FactoryInput is { } input
                ? PlanFactory(form, node, input, out reason)
                : node.Kind == MappedNodeKind.Collection
                    ? PlanCollection(form, node, shape, out reason)
                    : PlanObject(form, node, shape, out reason);
            if (body is null)
                return new Plan($"'{Strip(node.ClrType)}' (form field '{node.Path}') cannot be constructed from its schema: {reason}", bodies);
            bodies[node] = body;
            if (shape.FactoryInput is not null)
                factories[node] = RequiredPresence(form, node);
        }

        return new Plan(null, bodies, factories);
    }

    /// <summary>The generated input record of a mapped object schema whose CLR type implements the factory interface.</summary>
    public static string FactoryInputName(string schema) => (TypeMapper.NormalizeSchemaTypeName(schema) ?? schema) + "FactoryInput";

    /// <summary>
    /// Emits the input records of the mapped object schemas whose CLR types implement
    /// <c>IMinimalOpenApiFactory&lt;TSelf, TInput&gt;</c> with an input this project has not got yet: the authored
    /// properties, typed as the multipart transport binds them, <c>required</c> as the schema requires them.
    /// </summary>
    public static string? GenerateFactoryInputs(
        string? contractsNamespace,
        IReadOnlyDictionary<string, OpenApiSchema> schemas,
        SchemaDirectionalityAnalysis directionality,
        IReadOnlyDictionary<string, MappedClrType> mappedTypes,
        IReadOnlyDictionary<string, ClrConstructionShape> shapes,
        List<string> collisions)
    {
        var generatedNames = new HashSet<string>(
            schemas.Keys.Where(name => !mappedTypes.ContainsKey(name)).Select(static name => TypeMapper.NormalizeSchemaTypeName(name) ?? name),
            StringComparer.Ordinal);
        var sb = new StringBuilder();
        foreach (var entry in mappedTypes.OrderBy(static m => m.Key, StringComparer.Ordinal))
        {
            var (schemaName, mapped) = (entry.Key, entry.Value);
            var name = FactoryInputName(schemaName);
            // A schema generating a type of that name makes the input resolve to it (with pre-compilation output).
            if (!shapes.TryGetValue(mapped.TypeName, out var shape)
                || shape.FactoryInput is not { } input
                || !(input.Unresolved || SimpleNames(input.Core) == name)
                || !schemas.TryGetValue(schemaName, out var schema)
                || !TypeMapper.IsInlineObject(schema))
                continue;

            if (!generatedNames.Add(name))
            {
                collisions.Add(name);
                continue;
            }

            var record = MultipartFormModel.CreateMappedRecord(mapped.TypeName, schema, directionality, schemas, contractsNamespace);
            sb.AppendLine();
            sb.AppendLine("/// <summary>");
            sb.AppendLine($"/// The authored values of the <c>{SecurityElementEscape(schemaName)}</c> schema, passed to the");
            sb.AppendLine($"/// <c>IMinimalOpenApiFactory</c> implementation of <see cref=\"{mapped.TypeName.Replace("global::", string.Empty)}\"/>.");
            sb.AppendLine("/// Absent optional values are <see langword=\"null\"/>.");
            sb.AppendLine("/// </summary>");
            TypeMapper.AppendGeneratedAttributes(sb);
            sb.AppendLine($"public sealed record {name}");
            sb.AppendLine("{");
            foreach (var field in record.Fields.Where(static f => f.NestedRecord is null))
            {
                sb.AppendLine($"    /// <summary>The <c>{SecurityElementEscape(field.Name)}</c> property.</summary>");
                sb.AppendLine($"    public {(field.IsRequired ? "required " : string.Empty)}{field.CSharpType} {field.CSharpName} {{ get; init; }}");
            }
            sb.AppendLine("}");
        }

        if (sb.Length == 0)
            return null;

        var header = new StringBuilder();
        header.AppendLine("// <auto-generated/>");
        header.AppendLine("#nullable enable");
        header.AppendLine();
        if (contractsNamespace is { Length: > 0 })
            header.AppendLine($"namespace {contractsNamespace};");
        return header.Append(sb).ToString();
    }

    private static string SecurityElementEscape(string text)
        => text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    // IMinimalOpenApiFactory<TSelf, TInput>: TInput is the generated input of an object schema, or the item array of a
    // primitive collection.
    private static string? PlanFactory(MultipartFormBinding form, MappedNode node, ClrTypeRef input, out string reason)
    {
        if (node.Kind == MappedNodeKind.Collection)
        {
            var leaf = node.Items!;
            var items = MultipartFormBinding.ProjectLeaf(leaf with { Field = leaf.Field with { Nullable = true } }, "model.");
            var arrayType = leaf.Field.CSharpType.TrimEnd('?');
            var element = arrayType.Substring(0, arrayType.Length - 2);
            if (!Compatible(input, arrayType))
            {
                reason = $"it implements IMinimalOpenApiFactory with the input '{Strip(input.Core)}', which is not assignable from the schema's items '{Strip(arrayType)}'";
                return null;
            }

            reason = string.Empty;
            return $"        return {FactoryHelper}<{node.ClrType}, {input.Core}>({items} ?? global::System.Array.Empty<{element}>());";
        }

        var expected = FactoryInputName(node.Schema);
        if (form.GeneratesSchemaType(expected))
        {
            reason = $"a schema generates the type '{expected}', which is the name of its generated input (MOA014)";
            return null;
        }

        var qualified = form.ContractsNamespace is { Length: > 0 } ns ? $"global::{ns}.{expected}" : $"global::{expected}";
        if (input.Unresolved ? SimpleNames(input.Core) != expected : input.Core != qualified)
        {
            reason = $"it implements IMinimalOpenApiFactory with the input '{Strip(input.Core)}', but the generated input of schema '{node.Schema}' is '{Strip(qualified)}'";
            return null;
        }

        var sb = new StringBuilder();
        sb.AppendLine($"        return {FactoryHelper}<{node.ClrType}, {qualified}>(new {qualified}");
        sb.AppendLine("        {");
        foreach (var field in node.Members)
            sb.AppendLine($"            {field.CSharpName} = {Expression(form, node, field, out _)},");
        sb.Append("        });");
        reason = string.Empty;
        return sb.ToString();
    }

    // Whether the form contains every property the schema of a factory node requires.
    private static string RequiredPresence(MultipartFormBinding form, MappedNode node)
    {
        if (node.Kind == MappedNodeKind.Collection)
            return "true";
        var tests = node.Members.Where(static f => f.IsRequired).Select(f => Presence(form, node, f)).ToList();
        return tests.Count == 0 ? "true" : string.Join(" && ", tests);
    }

    private const string FactoryHelper = "CreateWithFactory";

    private static string Strip(string type) => type.Replace("global::", string.Empty);

    private static string? PlanCollection(MultipartFormBinding form, MappedNode node, ClrConstructionShape shape, out string reason)
    {
        var leaf = node.Items!;
        var items = MultipartFormBinding.ProjectLeaf(leaf with { Field = leaf.Field with { Nullable = true } }, "model.");
        var arrayType = leaf.Field.CSharpType.TrimEnd('?');
        var element = arrayType.Substring(0, arrayType.Length - 2);
        if (shape.ArrayElement is { } arrayElement)
        {
            reason = $"its element type '{Strip(arrayElement)}' is not the schema's item type '{Strip(element)}'";
            return arrayElement == element ? $"        return {items} ?? global::System.Array.Empty<{element}>();" : null;
        }

        reason = shape.CannotInstantiate ?? string.Empty;
        if (shape.CannotInstantiate is not null)
            return null;
        if (!shape.IsValueType && !shape.Constructors.Any(static c => c.Parameters.Items.Length == 0))
        {
            reason = "it has no accessible parameterless constructor";
            return null;
        }
        if (!shape.AddElements.Contains(element))
        {
            reason = $"it is not an enumerable type with an accessible Add({Strip(element)}) method";
            return null;
        }

        var sb = new StringBuilder();
        sb.AppendLine($"        var value = new {shape.TypeName}();");
        sb.AppendLine($"        foreach (var item in {items} ?? global::System.Array.Empty<{element}>())");
        sb.AppendLine("            value.Add(item);");
        sb.Append("        return value;");
        reason = string.Empty;
        return sb.ToString();
    }

    private static string? PlanObject(MultipartFormBinding form, MappedNode node, ClrConstructionShape shape, out string reason)
    {
        reason = shape.CannotInstantiate ?? string.Empty;
        if (shape.CannotInstantiate is not null)
            return null;

        // Constructor: a parameterless one (always available for structs), else the only accessible one.
        ClrConstructor? constructor = shape.Constructors.FirstOrDefault(static c => c.Parameters.Items.Length == 0);
        if (constructor is null && !shape.IsValueType)
        {
            if (shape.Constructors.Items.Length != 1)
            {
                reason = shape.Constructors.Items.Length == 0
                    ? "it has no accessible constructor"
                    : "it has several accessible constructors and none without parameters";
                return null;
            }
            constructor = shape.Constructors.Items[0];
        }

        var remaining = node.Members.ToList();
        var arguments = new List<string>();
        foreach (var parameter in constructor?.Parameters ?? default)
        {
            var match = Match(remaining, parameter.Name);
            if (match is null)
            {
                if (parameter.DefaultValue is null)
                {
                    reason = $"constructor parameter '{parameter.Name}' matches no field of the schema";
                    return null;
                }
                arguments.Add(parameter.DefaultValue);
                continue;
            }

            remaining.Remove(match);
            if (Value(form, node, match, parameter.Type, out reason) is not { } value)
                return null;
            var presence = Presence(form, node, match);
            arguments.Add(!match.IsRequired && parameter.DefaultValue is { } defaultValue ? $"{presence} ? {value} : {defaultValue}" : value);
        }

        var initializers = new List<string>();
        var conditional = new List<string>();
        var assigned = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in remaining)
        {
            var member = MatchMember(shape, field);
            if (member is null)
            {
                reason = $"the schema's field '{field.Name}' matches no property, field or constructor parameter";
                return null;
            }

            assigned.Add(member.Name);
            if (Value(form, node, field, member.Type, out reason) is not { } value)
                return null;

            if (member.IsRequired || (member.Write == ClrMemberWrite.Init && field.IsRequired))
            {
                if (member.Write == ClrMemberWrite.None)
                {
                    reason = $"'{member.Name}' is not assignable";
                    return null;
                }
                initializers.Add($"{member.Name} = {value},");
            }
            else if (member.Write == ClrMemberWrite.Set)
            {
                conditional.Add($"        if ({Presence(form, node, field)})");
                conditional.Add($"            value.{member.Name} = {value};");
            }
            else
            {
                reason = member.Write == ClrMemberWrite.Init
                    ? $"'{member.Name}' is init-only and the schema's field '{field.Name}' is optional, so assigning it would replace its initial value when the field is absent"
                    : $"'{member.Name}' has no setter accessible from this assembly";
                return null;
            }
        }

        if (constructor is not { SetsRequiredMembers: true })
        {
            var unassigned = shape.Members.Where(m => m.IsRequired && !assigned.Contains(m.Name)).Select(static m => m.Name).ToList();
            if (unassigned.Count > 0)
            {
                reason = $"its required member(s) '{string.Join("', '", unassigned)}' match no field of the schema";
                return null;
            }
        }

        var sb = new StringBuilder();
        sb.Append($"        var value = new {shape.TypeName}({string.Join(", ", arguments)})");
        if (initializers.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("        {");
            foreach (var initializer in initializers)
                sb.AppendLine("            " + initializer);
            sb.Append("        }");
        }
        sb.AppendLine(";");
        foreach (var line in conditional)
            sb.AppendLine(line);
        sb.Append("        return value;");
        reason = string.Empty;
        return sb.ToString();
    }

    private static MultipartFormField? Match(List<MultipartFormField> fields, string name)
    {
        var matches = fields.Where(f => string.Equals(f.CSharpName, name, StringComparison.OrdinalIgnoreCase)
                                        || string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)).ToList();
        return matches.Count == 1 ? matches[0] : null;
    }

    private static ClrMember? MatchMember(ClrConstructionShape shape, MultipartFormField field)
    {
        var exact = shape.Members.Where(m => m.Name == field.CSharpName).ToList();
        if (exact.Count == 1)
            return exact[0];

        var matches = shape.Members.Where(m => string.Equals(m.Name, field.CSharpName, StringComparison.OrdinalIgnoreCase)
                                              || string.Equals(m.Name, field.Name, StringComparison.OrdinalIgnoreCase)).ToList();
        return matches.Count == 1 ? matches[0] : null;
    }

    private static string Presence(MultipartFormBinding form, MappedNode node, MultipartFormField field)
    {
        var path = node.Path + "." + field.Name;
        return form.NodeAt(path) is { } nested
            ? $"({form.Presence(nested, "model." + MultipartFormBinding.FormProperty)} && {form.CanConstructMethod(nested)}(model))"
            : MultipartFormBinding.LeafPresence(form.LeafAt(path), "model." + MultipartFormBinding.FormProperty);
    }

    // The value of a field of a mapped object, typed as the field (the nested value constructed when present), and the
    // type of the field without nullability.
    private static string Expression(MultipartFormBinding form, MappedNode node, MultipartFormField field, out string source)
    {
        var path = node.Path + "." + field.Name;
        if (form.NodeAt(path) is { } nested)
        {
            source = nested.ClrType;
            return $"{Presence(form, node, field)} ? model.Construct{nested.Property}() : {(field.Nullable ? "null" : "default!")}";
        }

        source = field.CSharpType.TrimEnd('?');
        return MultipartFormBinding.ProjectLeaf(form.LeafAt(path), "model.");
    }

    // The value of a field of a mapped object, converted to the member's type, or null with the reason.
    private static string? Value(MultipartFormBinding form, MappedNode node, MultipartFormField field, ClrTypeRef target, out string reason)
    {
        var expression = Expression(form, node, field, out var source);

        if (!Compatible(target, source))
        {
            reason = $"the schema's field '{field.Name}' binds '{Strip(source)}', which is not assignable to '{Strip(target.Core)}'";
            return null;
        }

        reason = string.Empty;
        if (!field.Nullable || target.IsNullable)
            return expression;
        // An absent value of a field the type declares non-nullable is its default, as the framework's mapper leaves it.
        return $"(({expression}) ?? default!)";
    }

    private static bool Compatible(ClrTypeRef target, string source)
    {
        if (target.Core == source)
            return true;
        // A type generated in the same pass (no pre-compilation output) is not in the compilation yet; the generated
        // code does not compile if the simple names match but the types differ.
        if (target.Unresolved)
            return SimpleNames(target.Core) == SimpleNames(source);
        if (source.EndsWith("[]", StringComparison.Ordinal))
        {
            var element = source.Substring(0, source.Length - 2);
            return target.GenericDefinition is { } definition && ArrayInterfaces.Contains(definition) && target.TypeArgument == element;
        }
        if (source == FileList)
        {
            return target.GenericDefinition is { } definition && FileListInterfaces.Contains(definition)
                && target.TypeArgument == "global::Microsoft.AspNetCore.Http.IFormFile";
        }
        return false;
    }

    private static string SimpleNames(string type)
        => System.Text.RegularExpressions.Regex.Replace(type, @"(global::)?([A-Za-z_][A-Za-z0-9_]*\.)+", string.Empty);

    /// <summary>
    /// Emits the regular-phase source of a document's mapping class: the construction methods of every form bound with
    /// mapped components, and the runtime binding of the forms that need the framework's complex form mapper.
    /// </summary>
    public static string? Generate(string rootNamespace, string specName, IReadOnlyList<(OperationBinding Binding, RuntimeMapping Runtime, Plan Plan)> forms)
    {
        if (forms.Count == 0)
            return null;

        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated/>");
        sb.AppendLine("#nullable enable");
        sb.AppendLine();
        sb.AppendLine($"namespace {rootNamespace}.{specName}.Endpoints;");
        sb.AppendLine();
        sb.AppendLine($"internal static partial class {MultipartFormBinding.Helpers}");
        sb.AppendLine("{");
        foreach (var (binding, runtime, plan) in forms)
        {
            var form = binding.Form!;
            var usesRuntime = plan.RuntimeReason is not null;
            sb.AppendLine($"    // {binding.OperationId}: {(usesRuntime ? "bound by the framework's complex form mapper, because " + plan.RuntimeReason : "bound field by field")}.");
            if (form.Mode == MultipartBindingMode.Constructed)
                sb.AppendLine($"    internal static partial bool {UseRuntimeBindingMethod(binding)}() => {(usesRuntime ? "true" : "false")};");

            sb.AppendLine($"    internal static partial global::Microsoft.AspNetCore.Builder.RouteHandlerBuilder {MapWithRuntimeBindingMethod(binding)}(global::Microsoft.AspNetCore.Routing.RouteGroupBuilder group)");
            if (usesRuntime)
            {
                sb.AppendLine($"        => global::Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions.Map{runtime.HttpMethod}(");
                sb.AppendLine("            group,");
                sb.AppendLine($"            \"{runtime.Route}\",");
                sb.AppendLine($"            static ({runtime.LambdaParameters})");
                sb.AppendLine($"                => handler.HandleAsync({runtime.Invocation}));");
            }
            else
            {
                sb.AppendLine("        => throw new global::System.NotSupportedException();");
            }

            foreach (var node in form.Nodes)
            {
                var canConstruct = usesRuntime ? "false" : plan.Factories is { } f && f.TryGetValue(node, out var required) ? required : "true";
                sb.AppendLine();
                sb.AppendLine($"    internal static partial bool {form.CanConstructMethod(node)}({binding.FormType} model)");
                sb.AppendLine($"        => {canConstruct};");
                sb.AppendLine();
                sb.AppendLine($"    internal static partial {node.ClrType} {form.ConstructMethod(node)}({binding.FormType} model)");
                if (usesRuntime || !plan.Bodies.TryGetValue(node, out var body))
                {
                    sb.AppendLine("        => throw new global::System.NotSupportedException();");
                    continue;
                }

                sb.AppendLine("    {");
                sb.AppendLine(body);
                sb.AppendLine("    }");
            }

            if (!usesRuntime && plan.Factories is { Count: > 0 } factories)
                EmitCheckMapped(sb, form, factories);

            sb.AppendLine();
        }

        if (forms.Any(static f => f.Plan.RuntimeReason is null && f.Plan.Factories is { Count: > 0 }))
        {
            sb.AppendLine("    // Calls IMinimalOpenApiFactory<TSelf, TInput>.Create, also when it is implemented explicitly.");
            sb.AppendLine($"    private static TSelf {FactoryHelper}<TSelf, TInput>(TInput input)");
            sb.AppendLine("        where TSelf : global::MinimalOpenAPI.IMinimalOpenApiFactory<TSelf, TInput>");
            sb.AppendLine("        => TSelf.Create(input);");
        }

        sb.AppendLine("}");
        return sb.ToString();
    }

    // Reports the missing required properties of factory inputs whose field the form contains, before the handler runs:
    // the factory is not called with them (see CanConstruct).
    private static void EmitCheckMapped(StringBuilder sb, MultipartFormBinding form, IReadOnlyDictionary<MappedNode, string> factories)
    {
        const string formExpression = "form";
        sb.AppendLine();
        sb.AppendLine($"    static partial void {form.CheckMappedMethod}(global::Microsoft.AspNetCore.Http.IFormCollection form, global::System.Collections.Generic.Dictionary<string, string[]> errors)");
        sb.AppendLine("    {");
        foreach (var node in form.Nodes.Where(factories.ContainsKey))
        {
            var required = node.Members.Where(static f => f.IsRequired).ToList();
            if (node.Kind == MappedNodeKind.Collection || required.Count == 0)
                continue;

            sb.AppendLine($"        if ({form.Presence(node, formExpression)})");
            sb.AppendLine("        {");
            foreach (var field in required)
            {
                var path = node.Path + "." + field.Name;
                var present = form.NodeAt(path) is { } nested
                    ? form.Presence(nested, formExpression)
                    : MultipartFormBinding.LeafPresence(form.LeafAt(path), formExpression);
                var key = SymbolDisplay.FormatLiteral(path, quote: true);
                var message = SymbolDisplay.FormatLiteral($"The {path} field is required.", quote: true);
                sb.AppendLine($"            if (!({present}) && !errors.ContainsKey({key}))");
                sb.AppendLine($"                errors[{key}] = new[] {{ {message} }};");
            }
            sb.AppendLine("        }");
        }
        sb.AppendLine("    }");
    }

    /// <summary>The partial method selecting the runtime binding of a constructed form.</summary>
    public static string UseRuntimeBindingMethod(OperationBinding binding) => $"UseRuntimeBinding{binding.ClassName}";

    /// <summary>The partial method mapping an operation with the framework's complex form mapper.</summary>
    public static string MapWithRuntimeBindingMethod(OperationBinding binding) => $"MapWithRuntimeBinding{binding.ClassName}";

    /// <summary>Emits the early declarations of the mapping class's partial methods for <paramref name="binding"/>.</summary>
    public static void EmitDeclarations(StringBuilder sb, OperationBinding binding)
    {
        var form = binding.Form!;
        sb.AppendLine();
        if (form.Mode == MultipartBindingMode.Constructed)
            sb.AppendLine($"    internal static partial bool {UseRuntimeBindingMethod(binding)}();");
        sb.AppendLine($"    internal static partial global::Microsoft.AspNetCore.Builder.RouteHandlerBuilder {MapWithRuntimeBindingMethod(binding)}(global::Microsoft.AspNetCore.Routing.RouteGroupBuilder group);");
        if (form.Mode == MultipartBindingMode.Constructed)
            sb.AppendLine($"    static partial void {form.CheckMappedMethod}(global::Microsoft.AspNetCore.Http.IFormCollection form, global::System.Collections.Generic.Dictionary<string, string[]> errors);");
        foreach (var node in form.Nodes)
        {
            sb.AppendLine($"    internal static partial bool {form.CanConstructMethod(node)}({binding.FormType} model);");
            sb.AppendLine($"    internal static partial {node.ClrType} {form.ConstructMethod(node)}({binding.FormType} model);");
        }
    }
}

/// <summary>The endpoint mapping of an operation bound by the framework's complex form mapper.</summary>
internal sealed record RuntimeMapping(string HttpMethod, string Route, string LambdaParameters, string Invocation);