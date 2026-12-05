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
/// <param name="Parameters">Its parameters.</param>
/// <param name="SetsRequiredMembers">Whether it is marked <c>[SetsRequiredMembers]</c>.</param>
/// <param name="ByReference">Whether a parameter is passed by reference (<c>ref</c>, <c>out</c>, <c>in</c>, <c>ref readonly</c>), which the construction does not call.</param>
internal sealed record ClrConstructor(EquatableArray<ClrParameter> Parameters, bool SetsRequiredMembers, bool ByReference = false);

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
/// <param name="FactoryInputs">
/// The inputs of its <c>IMinimalOpenApiFactory&lt;TSelf, TInput&gt;</c> implementations, in metadata order (an
/// unresolved type when it is the input this generator emits in the same pass).
/// </param>
internal sealed record ClrConstructionShape(
    string TypeName,
    bool IsValueType,
    string? CannotInstantiate,
    EquatableArray<ClrConstructor> Constructors,
    EquatableArray<ClrMember> Members,
    string? ArrayElement,
    EquatableArray<string> AddElements,
    EquatableArray<ClrTypeRef> FactoryInputs = default)
{
    /// <summary>Whether it implements <c>IMinimalOpenApiFactory&lt;TSelf, TInput&gt;</c> with itself as <c>TSelf</c>.</summary>
    public bool HasFactory => FactoryInputs.Items.Length > 0;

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
            var byReference = constructor.Parameters.Any(static p => p.RefKind != RefKind.None);
            constructors.Add(new ClrConstructor(new EquatableArray<ClrParameter>(parameters), setsRequired, byReference));
        }

        // A member of a more derived type hides the base members of its name, whatever its kind: value.Name must bind
        // to the member selected here, so a base property hidden by a method, a static member or a nested type of a
        // derived type is not used (the schema's field then matches no member and the form falls back).
        var members = new Dictionary<string, ClrMember>(StringComparer.Ordinal);
        var hidden = new HashSet<string>(StringComparer.Ordinal);
        for (var current = named; current is not null; current = current.BaseType)
        {
            var declared = new HashSet<string>(StringComparer.Ordinal);
            foreach (var member in current.GetMembers())
            {
                if (member is IMethodSymbol { MethodKind: MethodKind.Constructor or MethodKind.StaticConstructor })
                    continue;
                if (!member.IsImplicitlyDeclared || member is IPropertySymbol)
                    declared.Add(member.Name);
                if (member.IsStatic || members.ContainsKey(member.Name) || hidden.Contains(member.Name) || member.IsImplicitlyDeclared && member is not IPropertySymbol)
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

            hidden.UnionWith(declared);
        }

        var adds = ImmutableArray.CreateBuilder<string>();
        if (named.AllInterfaces.Any(static i => i.SpecialType == SpecialType.System_Collections_IEnumerable)
            || named.SpecialType == SpecialType.System_Collections_IEnumerable)
        {
            for (var current = named; current is not null; current = current.BaseType)
            {
                // A member named Add that is not a method (a property, field, event or nested type) hides the Add
                // methods of the base types, and value.Add(item) would not call them.
                var declaredAdd = current.GetMembers("Add");
                if (declaredAdd.Any(static m => m is not IMethodSymbol))
                    break;
                foreach (var add in declaredAdd.OfType<IMethodSymbol>())
                {
                    // value.Add(item) must bind to it as written: no type argument to infer, no by-reference argument.
                    if (!add.IsStatic && !add.IsGenericMethod && add.Parameters.Length == 1
                        && add.Parameters[0].RefKind == RefKind.None && Accessible(add))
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
            Factories(named));
    }

    // The TInputs of the IMinimalOpenApiFactory<TSelf, TInput> implementations with TSelf = type.
    private static EquatableArray<ClrTypeRef> Factories(INamedTypeSymbol type)
    {
        var inputs = ImmutableArray.CreateBuilder<ClrTypeRef>();
        foreach (var candidate in type.AllInterfaces)
        {
            var definition = candidate.OriginalDefinition;
            if (definition.MetadataName == "IMinimalOpenApiFactory`2"
                && definition.ContainingNamespace?.ToDisplayString() == "MinimalOpenAPI"
                && candidate.TypeArguments.Length == 2
                && SymbolEqualityComparer.Default.Equals(candidate.TypeArguments[0], type))
                inputs.Add(ClrTypeRef.From(candidate.TypeArguments[1]));
        }

        return new EquatableArray<ClrTypeRef>(inputs.ToImmutable());
    }

    private static string? DefaultValue(IParameterSymbol parameter)
    {
        if (!parameter.HasExplicitDefaultValue)
            return null;

        var value = parameter.ExplicitDefaultValue;
        var type = ClrTypeRef.Display(parameter.Type);
        if (value is null)
            return $"default({(parameter.Type.IsValueType ? type : type + "?")})";

        var literal = Literal(value);
        return literal is null ? null : $"({type})({literal})";
    }

    // A C# expression of a constant: suffixed numeric literals, so that every value of the type is representable
    // (decimal.MaxValue, ulong.MaxValue), and the framework's constants for non-finite floating-point values.
    internal static string? Literal(object value) => value switch
    {
        string text => SymbolDisplay.FormatLiteral(text, quote: true),
        char character => SymbolDisplay.FormatLiteral(character, quote: true),
        bool flag => flag ? "true" : "false",
        double number when double.IsNaN(number) => "double.NaN",
        double number when double.IsPositiveInfinity(number) => "double.PositiveInfinity",
        double number when double.IsNegativeInfinity(number) => "double.NegativeInfinity",
        double number when number == 0 && 1 / number < 0 => "-0.0D",
        double number => number.ToString("R", CultureInfo.InvariantCulture) + "D",
        float number when float.IsNaN(number) => "float.NaN",
        float number when float.IsPositiveInfinity(number) => "float.PositiveInfinity",
        float number when float.IsNegativeInfinity(number) => "float.NegativeInfinity",
        float number when number == 0 && 1 / number < 0 => "-0.0F",
        float number => number.ToString("R", CultureInfo.InvariantCulture) + "F",
        decimal number => number.ToString(CultureInfo.InvariantCulture) + "M",
        long number => number.ToString(CultureInfo.InvariantCulture) + "L",
        ulong number => number.ToString(CultureInfo.InvariantCulture) + "UL",
        uint number => number.ToString(CultureInfo.InvariantCulture) + "U",
        int or short or ushort or byte or sbyte => ((IFormattable)value).ToString(null, CultureInfo.InvariantCulture),
        _ => null,
    };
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
    /// <param name="Guards">
    /// By node, the expression testing that the form contains every property its schema requires (<c>true</c> when it
    /// requires none): a node is never constructed, and its factory never called, without them.
    /// </param>
    /// <param name="UsesFactory">Whether a node is created by its type's <c>IMinimalOpenApiFactory</c> implementation.</param>
    internal sealed record Plan(string? RuntimeReason, IReadOnlyDictionary<MappedNode, string> Bodies, IReadOnlyDictionary<MappedNode, string>? Guards = null, bool UsesFactory = false);

    /// <summary>Plans the construction of <paramref name="form"/>'s mapped components with the inspected CLR types.</summary>
    public static Plan PlanForm(MultipartFormBinding form, IReadOnlyDictionary<string, ClrConstructionShape> shapes)
    {
        if (form.Mode == MultipartBindingMode.Runtime)
        {
            var fields = string.Join("', '", form.RuntimeCauseFields ?? form.ComplexFields);
            return new Plan($"the form field(s) '{fields}' cannot be bound field by field (arrays of objects, dictionaries and allOf are bound by the framework's complex form mapper)", new Dictionary<MappedNode, string>());
        }

        var bodies = new Dictionary<MappedNode, string>();
        var guards = new Dictionary<MappedNode, string>();
        var usesFactory = false;
        foreach (var node in form.Nodes)
        {
            if (!shapes.TryGetValue(node.ClrType, out var shape))
                return new Plan($"the type '{Strip(node.ClrType)}' of form field '{node.Path}' could not be inspected", bodies);

            string reason;
            var body = shape.HasFactory
                ? PlanFactory(form, node, shape.FactoryInputs.Items, out reason)
                : node.Kind == MappedNodeKind.Collection
                    ? PlanCollection(form, node, shape, out reason)
                    : PlanObject(form, node, shape, out reason);
            if (body is null)
                return new Plan($"'{Strip(node.ClrType)}' (form field '{node.Path}') cannot be constructed from its schema: {reason}", bodies);
            bodies[node] = body;
            guards[node] = Guard(form, node);
            usesFactory |= shape.HasFactory;
        }

        return new Plan(null, bodies, guards, usesFactory);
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
            schemas.Where(entry => !mappedTypes.ContainsKey(entry.Key) && DtoGenerator.GeneratesType(entry.Key, entry.Value, schemas))
                .Select(static entry => TypeMapper.NormalizeSchemaTypeName(entry.Key) ?? entry.Key),
            StringComparer.Ordinal);
        var sb = new StringBuilder();
        foreach (var entry in mappedTypes.OrderBy(static m => m.Key, StringComparer.Ordinal))
        {
            var (schemaName, mapped) = (entry.Key, entry.Value);
            var name = FactoryInputName(schemaName);
            // A schema generating a type of that name makes the input resolve to it (with pre-compilation output).
            // The implemented input must name this project's input, namespace included, as PlanFactory matches it:
            // an input of another document (or project) of the same simple name is not this one.
            var qualified = contractsNamespace is { Length: > 0 } ns ? $"global::{ns}.{name}" : $"global::{name}";
            if (!shapes.TryGetValue(mapped.TypeName, out var shape)
                || !shape.FactoryInputs.Any(input => NamesInput(input, qualified))
                || !schemas.TryGetValue(schemaName, out var schema)
                || !TypeMapper.IsInlineObject(schema))
                continue;

            // An inline union has no type of its own an input property could be declared as: no input is generated,
            // and a form using the mapping falls back (PlanFactory).
            if (schema.Properties.Values.Any(static p => ContainsInlineUnion(p)))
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

    // Whether a property schema is, or holds as items or values, an inline oneOf/anyOf: those types are generated
    // only for the DTOs and handler records that use them, not for a factory input.
    private static bool ContainsInlineUnion(OpenApiSchema schema)
        => schema.Reference is null
           && (TypeMapper.IsUnionSchema(schema)
               || (schema.Items is { } items && ContainsInlineUnion(items))
               || (schema.AdditionalProperties is { } values && ContainsInlineUnion(values)));

    private static string SecurityElementEscape(string text)
        => text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    // IMinimalOpenApiFactory<TSelf, TInput>: TInput is the generated input of an object schema, or the item array of a
    // primitive collection. Of several implementations, the one with that input is used: exactly the generated input,
    // or the array type itself before a type an array converts to. None, or several equally good, fall back.
    private static string? PlanFactory(MultipartFormBinding form, MappedNode node, ImmutableArray<ClrTypeRef> inputs, out string reason)
    {
        var implemented = string.Join("', '", inputs.Select(static i => Strip(i.Core)));
        if (node.Kind == MappedNodeKind.Collection)
        {
            var leaf = node.Items!;
            var items = MultipartFormBinding.ProjectLeaf(leaf with { Field = leaf.Field with { Nullable = true } }, "model.");
            var arrayType = leaf.Field.CSharpType.TrimEnd('?');
            var element = arrayType.Substring(0, arrayType.Length - 2);
            var exact = inputs.Where(i => i.Core == arrayType).ToList();
            var candidates = exact.Count > 0 ? exact : inputs.Where(i => Compatible(i, arrayType)).ToList();
            if (candidates.Count != 1)
            {
                reason = candidates.Count == 0
                    ? $"it implements IMinimalOpenApiFactory with the input(s) '{implemented}', none assignable from the schema's items '{Strip(arrayType)}'"
                    : $"it implements IMinimalOpenApiFactory with several inputs assignable from the schema's items '{Strip(arrayType)}' ('{implemented}')";
                return null;
            }

            reason = string.Empty;
            return $"        return {FactoryHelper}<{node.ClrType}, {candidates[0].Core}>({items} ?? global::System.Array.Empty<{element}>());";
        }

        if (node.Members.FirstOrDefault(static f => ContainsInlineUnion(f.Schema)) is { } union)
        {
            reason = $"the schema's field '{union.Name}' is an inline union, which its generated input cannot declare";
            return null;
        }

        var expected = FactoryInputName(node.Schema);
        var qualified = form.ContractsNamespace is { Length: > 0 } ns ? $"global::{ns}.{expected}" : $"global::{expected}";
        var matches = inputs.Where(i => NamesInput(i, qualified)).ToList();
        if (matches.Count != 1)
        {
            reason = matches.Count == 0
                ? $"it implements IMinimalOpenApiFactory with the input(s) '{implemented}', but the generated input of schema '{node.Schema}' is '{Strip(qualified)}'"
                : $"it implements IMinimalOpenApiFactory with several inputs that may name the generated input of schema '{node.Schema}' ('{implemented}')";
            return null;
        }

        // Checked once the implemented input names this project's input: an input of another namespace falls back
        // as a mismatch, without a collision.
        if (form.GeneratesSchemaType(expected))
        {
            reason = $"a schema generates the type '{expected}', which is the name of its generated input (MOA014)";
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

    // Whether an implemented factory input is the generated input of the qualified name.
    private static bool NamesInput(ClrTypeRef input, string qualified)
        => input.Unresolved ? UnresolvedNames(input.Core, qualified) : input.Core == qualified;

    // Whether a type name written in source, which the compilation could not resolve yet (the input this generator
    // emits in the same pass), names the qualified generated input: as written, with as many qualifiers as it has.
    private static bool UnresolvedNames(string written, string qualified)
    {
        var name = Strip(written);
        var target = Strip(qualified);
        return target == name || target.EndsWith("." + name, StringComparison.Ordinal);
    }

    // Whether the form holds a constructible value of a node: every property its schema requires, no value the wire
    // checks of the required-field filter reject (an empty value of a field that does not accept one, a repeated
    // value of a single-valued field), and no present nested component that cannot be constructed itself, even an
    // optional one. A route-group filter or ASP.NET Core validation can read the argument before the required-field
    // filter rejects the request, so the construction (or a factory) never sees a value the filter would reject.
    private static string Guard(MultipartFormBinding form, MappedNode node)
    {
        const string formAccess = "model." + MultipartFormBinding.FormProperty;
        var tests = new List<string>();
        if (node.Kind == MappedNodeKind.Collection)
        {
            if (LeafValidity(node.Items!, formAccess) is { } itemsValid)
                tests.Add(itemsValid);
        }
        else
        {
            foreach (var field in node.Members)
            {
                var path = node.Path + "." + field.Name;
                if (form.NodeAt(path) is { } nested)
                {
                    var constructible = $"{form.CanConstructMethod(nested)}(model)";
                    tests.Add(field.IsRequired
                        ? $"({form.Presence(nested, formAccess)} && {constructible})"
                        : $"(!({form.Presence(nested, formAccess)}) || {constructible})");
                    continue;
                }

                var leaf = form.LeafAt(path);
                if (field.IsRequired)
                    tests.Add(MultipartFormBinding.LeafPresence(leaf, formAccess));
                if (LeafValidity(leaf, formAccess) is { } valid)
                    tests.Add(valid);
            }
        }

        return tests.Count == 0 ? "true" : string.Join(" && ", tests);
    }

    // The wire checks of the required-field filter for a leaf (MultipartRequiredFieldsFilterEmitter), true when the
    // leaf is absent: no empty value unless the field accepts one, and a single value of a single-valued field.
    private static string? LeafValidity(MultipartFormBinding.Leaf leaf, string form)
    {
        var path = "\"" + leaf.Path.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        var tests = new List<string>();
        if (leaf.Kind is MultipartFormBinding.LeafKind.Scalar or MultipartFormBinding.LeafKind.Enum
                or MultipartFormBinding.LeafKind.ScalarArray or MultipartFormBinding.LeafKind.EnumArray
            && !leaf.AcceptsEmpty)
            tests.Add($"!{MultipartRequiredFieldsFilterEmitter.HasEmptyValueHelperName}({form}, {path})");
        if (leaf.Kind is MultipartFormBinding.LeafKind.Scalar or MultipartFormBinding.LeafKind.Enum)
            tests.Add($"{form}[{path}].Count <= 1");
        return tests.Count == 0 ? null : string.Join(" && ", tests);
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
        var parameterless = shape.Constructors.FirstOrDefault(static c => c.Parameters.Items.Length == 0);
        if (!shape.IsValueType && parameterless is null)
        {
            reason = "it has no accessible parameterless constructor";
            return null;
        }
        if (parameterless is not { SetsRequiredMembers: true }
            && shape.Members.Where(static m => m.IsRequired).Select(static m => m.Name).ToList() is { Count: > 0 } requiredMembers)
        {
            reason = $"it has required member(s) '{string.Join("', '", requiredMembers)}', which a collection's items do not assign";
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

        // Constructor: a parameterless one (always available for structs), else the only accessible one. Constructors
        // with by-reference parameters are not called.
        var callable = shape.Constructors.Where(static c => !c.ByReference).ToList();
        ClrConstructor? constructor = callable.FirstOrDefault(static c => c.Parameters.Items.Length == 0);
        if (constructor is null && !shape.IsValueType)
        {
            if (callable.Count != 1)
            {
                reason = callable.Count switch
                {
                    0 when shape.Constructors.Items.Length > 0 => "its accessible constructors take parameters by reference",
                    0 => "it has no accessible constructor",
                    _ => "it has several accessible constructors and none without parameters",
                };
                return null;
            }
            constructor = callable[0];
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

            // A C# required member must be assigned in the object initializer, unless the constructor sets it.
            var mustInitialize = member.IsRequired && constructor is not { SetsRequiredMembers: true };
            var identifier = Identifier(member.Name);
            if (mustInitialize && !field.IsRequired)
            {
                reason = $"'{member.Name}' is a required member and the schema's field '{field.Name}' is optional, so assigning it would replace its initial value when the field is absent";
                return null;
            }
            if (mustInitialize || (member.Write == ClrMemberWrite.Init && field.IsRequired))
            {
                if (member.Write == ClrMemberWrite.None)
                {
                    reason = $"'{member.Name}' is not assignable";
                    return null;
                }
                initializers.Add($"{identifier} = {value},");
            }
            else if (member.Write == ClrMemberWrite.Set)
            {
                conditional.Add($"        if ({Presence(form, node, field)})");
                conditional.Add($"            value.{identifier} = {value};");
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

    // A member name as a C# identifier: keywords are escaped (@class).
    private static string Identifier(string name)
        => SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None ? "@" + name : name;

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
            // The null branch is typed: an untyped null and a struct have no common type.
            return $"{Presence(form, node, field)} ? model.Construct{nested.Property}() : {(field.Nullable ? $"({nested.ClrType}?)null" : "default!")}";
        }

        source = field.CSharpType.TrimEnd('?');
        var leaf = form.LeafAt(path);
        // An absent optional file list is null, as for every other optional value, not an empty list.
        if (leaf.Kind == MultipartFormBinding.LeafKind.FileArray && field.Nullable)
            return $"({MultipartFormBinding.LeafPresence(leaf, "model." + MultipartFormBinding.FormProperty)} ? {MultipartFormBinding.ProjectLeaf(leaf, "model.")} : null)";
        return MultipartFormBinding.ProjectLeaf(leaf, "model.");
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
    public static string? Generate(string rootNamespace, string specName, IReadOnlyList<(OperationBinding Binding, RuntimeMapping Runtime, Plan Plan)> forms, bool mapRuntimeFormsEarly = false)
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

            if (mapRuntimeFormsEarly)
            {
                // Mapped with the other endpoints (the Request Delegate Generator does not run).
            }
            else if (usesRuntime)
            {
                sb.AppendLine($"    internal static partial global::Microsoft.AspNetCore.Builder.RouteHandlerBuilder {MapWithRuntimeBindingMethod(binding)}(global::Microsoft.AspNetCore.Routing.RouteGroupBuilder group)");
                sb.AppendLine($"        => global::Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions.Map{runtime.HttpMethod}(");
                sb.AppendLine("            group,");
                sb.AppendLine($"            \"{runtime.Route}\",");
                sb.AppendLine($"            static ({runtime.LambdaParameters})");
                sb.AppendLine($"                => handler.HandleAsync({runtime.Invocation}));");
            }
            else
            {
                sb.AppendLine($"    internal static partial global::Microsoft.AspNetCore.Builder.RouteHandlerBuilder {MapWithRuntimeBindingMethod(binding)}(global::Microsoft.AspNetCore.Routing.RouteGroupBuilder group)");
                sb.AppendLine("        => throw new global::System.NotSupportedException();");
            }

            foreach (var node in form.Nodes)
            {
                var canConstruct = usesRuntime ? "false" : plan.Guards is { } g && g.TryGetValue(node, out var required) ? required : "true";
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

            sb.AppendLine();
        }

        if (forms.Any(static f => f.Plan.RuntimeReason is null && f.Plan.UsesFactory))
        {
            sb.AppendLine("    // Calls IMinimalOpenApiFactory<TSelf, TInput>.Create, also when it is implemented explicitly.");
            sb.AppendLine($"    private static TSelf {FactoryHelper}<TSelf, TInput>(TInput input)");
            sb.AppendLine("        where TSelf : global::MinimalOpenAPI.IMinimalOpenApiFactory<TSelf, TInput>");
            sb.AppendLine("        => TSelf.Create(input);");
        }

        sb.AppendLine("}");
        return sb.ToString();
    }

    /// <summary>The partial method selecting the runtime binding of a constructed form.</summary>
    public static string UseRuntimeBindingMethod(OperationBinding binding) => $"UseRuntimeBinding{binding.ClassName}";

    /// <summary>The partial method mapping an operation with the framework's complex form mapper.</summary>
    public static string MapWithRuntimeBindingMethod(OperationBinding binding) => $"MapWithRuntimeBinding{binding.ClassName}";

    /// <summary>Emits the early declarations of the mapping class's partial methods for <paramref name="binding"/>.</summary>
    public static void EmitDeclarations(StringBuilder sb, OperationBinding binding, bool mapRuntimeFormsEarly = false)
    {
        var form = binding.Form!;
        sb.AppendLine();
        if (form.Mode == MultipartBindingMode.Constructed)
            sb.AppendLine($"    internal static partial bool {UseRuntimeBindingMethod(binding)}();");
        if (!mapRuntimeFormsEarly)
            sb.AppendLine($"    internal static partial global::Microsoft.AspNetCore.Builder.RouteHandlerBuilder {MapWithRuntimeBindingMethod(binding)}(global::Microsoft.AspNetCore.Routing.RouteGroupBuilder group);");
        foreach (var node in form.Nodes)
        {
            sb.AppendLine($"    internal static partial bool {form.CanConstructMethod(node)}({binding.FormType} model);");
            sb.AppendLine($"    internal static partial {node.ClrType} {form.ConstructMethod(node)}({binding.FormType} model);");
        }
    }
}

/// <summary>The endpoint mapping of an operation bound by the framework's complex form mapper.</summary>
internal sealed record RuntimeMapping(string HttpMethod, string Route, string LambdaParameters, string Invocation);