using System.CodeDom.Compiler;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

namespace MinimalOpenAPI.ConsumerTests.ApiBaseline;

/// <summary>
/// Describes the handler-facing public API that MinimalOpenAPI generates into compiled assemblies, as a
/// deterministic text listing that can be compared with a checked-in baseline.
/// <para>
/// <b>Handler-facing</b> types are the generated handler bases and endpoint configuration bases (the roots),
/// and every generated type reachable from their public or protected members, transitively: request and
/// parameter records, DTOs, enums, unions, problem and file result wrappers. These are the types an
/// application's handlers and their unit tests use, and their shape must not depend on the target framework,
/// the SDK, the compiler's capabilities or the generator pipeline for the same contract.
/// </para>
/// <para>
/// Every other public generated type is <b>not handler-facing</b>: infrastructure that may need to be public
/// for framework interoperability (enum codecs, union classifiers, registration and entry points), and
/// component DTOs that no handler uses. Handlers and their tests must not depend on infrastructure, and the
/// runtime's binding adapters (<c>MinimalOpenAPI.Enums</c>) must never appear in a handler-facing signature;
/// see <see cref="GetNonHandlerFacingTypes"/> and <see cref="GetReferencedExternalTypes"/>.
/// </para>
/// <para>
/// The listing is built from metadata, never from source, so it works for the output of any generator
/// pipeline. Types that MinimalOpenAPI did not generate (framework types, mapped consumer types) appear only
/// as references.
/// </para>
/// </summary>
public static class HandlerFacingApi
{
    private const string GeneratorName = "MinimalOpenAPI.Generator";

    private static readonly string[] RootAttributeNames =
    [
        "MinimalOpenAPI.MinimalOpenApiHandlerBaseAttribute",
        "MinimalOpenAPI.MinimalOpenApiEndpointConfigurationBaseAttribute",
    ];

    /// <summary>
    /// The full name of the only interface the listing leaves out: the union marker interface that the C#
    /// compiler adds to every <c>union</c>.
    /// <para>
    /// On net11.0 it is the framework's public <c>System.Runtime.CompilerServices.IUnion</c>. On net10.0 the
    /// framework has none, and each assembly that generates unions declares its own <b>internal</b> copy
    /// (MinimalOpenAPI's union polyfill), so generated unions expose no public <c>IUnion</c> there. This is a
    /// deliberate, framework-dependent difference: one public identity on net10.0 would collide with any
    /// other library that publishes the polyfill. Handlers and tests use the concrete union (<c>Value</c> and
    /// pattern matching) instead.
    /// </para>
    /// <para>
    /// The difference is not hidden: <c>HandlerFacingApiBaselineTests.GeneratedUnions_ImplementTheFrameworkSpecificIUnion</c>
    /// asserts the exact interface each framework must produce, and fails if either side changes.
    /// </para>
    /// </summary>
    public const string FrameworkDependentUnionInterface = "System.Runtime.CompilerServices.IUnion";

    private static readonly BindingFlags DeclaredMembers =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    /// <summary>Returns the handler-facing types generated into <paramref name="assemblies"/>.</summary>
    public static IReadOnlyList<Type> GetHandlerFacingTypes(IEnumerable<Assembly> assemblies)
    {
        var scope = assemblies.Distinct().ToArray();
        var pending = new Queue<Type>(scope.SelectMany(GetGeneratedTypes).Where(IsRoot));
        var visited = new HashSet<Type>();

        while (pending.TryDequeue(out var type))
        {
            if (!visited.Add(type))
                continue;

            foreach (var referenced in GetReferencedTypes(type).SelectMany(Flatten).Where(IsGenerated))
            {
                if (!visited.Contains(referenced))
                    pending.Enqueue(referenced);
            }
        }

        return visited.OrderBy(Name, StringComparer.Ordinal).ToArray();
    }

    /// <summary>
    /// Returns the public generated types of <paramref name="assemblies"/> that are not handler-facing:
    /// infrastructure, and component DTOs that no handler uses.
    /// </summary>
    public static IReadOnlyList<Type> GetNonHandlerFacingTypes(IEnumerable<Assembly> assemblies)
    {
        var scope = assemblies.Distinct().ToArray();
        var handlerFacing = GetHandlerFacingTypes(scope).ToHashSet();
        return scope.SelectMany(GetGeneratedTypes)
            .Where(type => !handlerFacing.Contains(type))
            .OrderBy(Name, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>
    /// Returns the types that the handler-facing types use but MinimalOpenAPI did not generate into
    /// <paramref name="assemblies"/>: framework types, mapped consumer types and MinimalOpenAPI runtime types.
    /// </summary>
    public static IReadOnlyList<Type> GetReferencedExternalTypes(IEnumerable<Assembly> assemblies)
        => GetHandlerFacingTypes(assemblies)
            .SelectMany(GetReferencedTypes)
            .SelectMany(Flatten)
            .Where(type => !type.IsGenericParameter && !IsGenerated(type))
            .Distinct()
            .OrderBy(Name, StringComparer.Ordinal)
            .ToArray();

    /// <summary>
    /// Describes the handler-facing types of <paramref name="assemblies"/>, grouped by the assembly that
    /// declares them, one block per type.
    /// </summary>
    public static string Describe(IEnumerable<Assembly> assemblies)
    {
        var builder = new StringBuilder();
        foreach (var group in GetHandlerFacingTypes(assemblies).GroupBy(type => type.Assembly.GetName().Name).OrderBy(group => group.Key, StringComparer.Ordinal))
        {
            builder.Append("// assembly ").Append(group.Key).Append("\n\n");
            foreach (var type in group)
            {
                builder.Append(DescribeDeclaration(type)).Append('\n');
                foreach (var (_, member) in DescribeMembers(type).OrderBy(member => member.SortKey, StringComparer.Ordinal))
                    builder.Append("  ").Append(member).Append('\n');
                builder.Append('\n');
            }
        }

        return builder.ToString();
    }

    private static IEnumerable<Type> GetGeneratedTypes(Assembly assembly)
        => assembly.GetExportedTypes().Where(IsGenerated);

    /// <summary>A public type generated by MinimalOpenAPI, or nested in one.</summary>
    private static bool IsGenerated(Type type)
        => IsVisible(type)
            && (type.GetCustomAttribute<GeneratedCodeAttribute>()?.Tool == GeneratorName
                || type.DeclaringType is { } declaring && IsGenerated(declaring));

    private static bool IsVisible(Type type)
        => type.IsPublic || (type.IsNestedPublic && IsVisible(type.DeclaringType!));

    private static bool IsRoot(Type type)
        => type.CustomAttributes.Any(attribute => attribute.AttributeType.FullName is { } name && RootAttributeNames.Contains(name));

    /// <summary>Whether <paramref name="type"/> is a native C# union (it carries the compiler's <c>UnionAttribute</c>).</summary>
    public static bool IsUnion(Type type)
        => type.CustomAttributes.Any(attribute => attribute.AttributeType.FullName == "System.Runtime.CompilerServices.UnionAttribute");

    private static bool IsRecord(Type type)
        => type.GetMethod("<Clone>$", BindingFlags.Public | BindingFlags.Instance) is not null;

    private static bool IsAccessible(MethodBase method)
        => method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly;

    private static IEnumerable<Type> PublicInterfaces(Type type)
        => type.GetInterfaces()
            .Where(i => IsVisible(i) && i.FullName != FrameworkDependentUnionInterface)
            .Except(type.BaseType?.GetInterfaces() ?? []);

    private static IEnumerable<MethodBase> AccessibleMethods(Type type)
    {
        var record = IsRecord(type);
        foreach (var member in type.GetMembers(DeclaredMembers))
        {
            switch (member)
            {
                case ConstructorInfo { IsStatic: false } constructor when IsAccessible(constructor):
                    // The record copy constructor is synthesized; union constructors are synthesized but are the union's API.
                    if (!(record && constructor.GetParameters() is [{ ParameterType: var copied }] && copied == type))
                        yield return constructor;
                    break;
                case MethodInfo method when IsAccessible(method) && (!method.IsSpecialName || method.Name.StartsWith("op_", StringComparison.Ordinal)):
                    // Accessors are described with their properties; operators (op_Implicit, op_Equality, …) are API.
                    // Members the compiler synthesizes (record equality and its operators, ToString, Deconstruct, <Clone>$)
                    // depend on the compiler. A union's case conversion is not an operator: the compiler derives it from
                    // [Union] and the public single-parameter constructors, which the listing includes.
                    if (!method.IsDefined(typeof(CompilerGeneratedAttribute)) && !method.Name.Contains('<'))
                        yield return method;
                    break;
            }
        }
    }

    private static IEnumerable<PropertyInfo> AccessibleProperties(Type type)
        => type.GetProperties(DeclaredMembers)
            .Where(property => property.GetMethod is { } getter && IsAccessible(getter))
            .Where(property => !property.IsDefined(typeof(CompilerGeneratedAttribute)) && property.GetIndexParameters().Length == 0);

    private static IEnumerable<Type> GetReferencedTypes(Type type)
    {
        if (type.BaseType is { } baseType)
            yield return baseType;
        foreach (var @interface in PublicInterfaces(type))
            yield return @interface;
        foreach (var method in AccessibleMethods(type))
        {
            if (method is MethodInfo info)
                yield return info.ReturnType;
            foreach (var parameter in method.GetParameters())
                yield return parameter.ParameterType;
        }

        foreach (var property in AccessibleProperties(type))
            yield return property.PropertyType;
        foreach (var field in type.GetFields(DeclaredMembers).Where(field => field.IsPublic || field.IsFamily))
            yield return field.FieldType;
    }

    private static IEnumerable<Type> Flatten(Type type)
    {
        if (type.IsByRef || type.IsArray || type.IsPointer)
        {
            foreach (var inner in Flatten(type.GetElementType()!))
                yield return inner;
            yield break;
        }

        yield return type.IsGenericType ? type.GetGenericTypeDefinition() : type;
        foreach (var argument in type.IsGenericType ? type.GetGenericArguments() : [])
        {
            foreach (var inner in Flatten(argument))
                yield return inner;
        }
    }

    private static string DescribeDeclaration(Type type)
    {
        string kind;
        if (type.IsEnum)
            kind = "enum";
        else if (type.IsInterface)
            kind = "interface";
        else if (IsUnion(type))
            kind = "union";
        else if (type.IsValueType)
            kind = "struct";
        else if (type.IsAbstract && type.IsSealed)
            kind = "static class";
        else
            kind = (type.IsAbstract ? "abstract " : type.IsSealed ? "sealed " : "") + (IsRecord(type) ? "record" : "class");

        var bases = new List<string>();
        if (type.BaseType is { } baseType && baseType != typeof(object) && baseType != typeof(ValueType) && baseType != typeof(Enum))
            bases.Add(Name(baseType));
        bases.AddRange(PublicInterfaces(type).Select(i => Name(i)).Order(StringComparer.Ordinal));

        return $"public {kind} {Name(type)}" + (bases.Count > 0 ? " : " + string.Join(", ", bases) : "");
    }

    /// <summary>Describes the members of <paramref name="type"/>, keyed so they sort by kind and then name.</summary>
    private static IEnumerable<(string SortKey, string Text)> DescribeMembers(Type type)
    {
        var nullability = new NullabilityInfoContext();

        if (type.IsEnum)
        {
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                var value = Convert.ToInt64(field.GetRawConstantValue(), System.Globalization.CultureInfo.InvariantCulture);
                yield return ($"{value:D20} {field.Name}", $"{field.Name} = {value}");
            }
            yield break;
        }

        foreach (var method in AccessibleMethods(type))
        {
            var parameters = string.Join(", ", method.GetParameters().Select(parameter => DescribeParameter(parameter, nullability)));
            if (method is ConstructorInfo)
            {
                yield return ($"0 {parameters}", $"{Accessibility(method)} .ctor({parameters})");
                continue;
            }

            var info = (MethodInfo)method;
            yield return ($"1 {info.Name}({parameters})", $"{Accessibility(method)}{Modifiers(info)} {Name(info.ReturnType, nullability.Create(info.ReturnParameter))} {info.Name}({parameters})");
        }

        foreach (var property in AccessibleProperties(type))
        {
            var required = property.IsDefined(typeof(RequiredMemberAttribute)) ? " required" : "";
            var getter = property.GetMethod!;
            var accessors = "get;";
            if (property.SetMethod is { } setter && IsAccessible(setter))
            {
                var init = setter.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit));
                accessors += init ? " init;" : " set;";
            }

            yield return ($"2 {property.Name}", $"{Accessibility(getter)}{Modifiers(getter)}{required} {Name(property.PropertyType, nullability.Create(property))} {property.Name} {{ {accessors} }}");
        }

        foreach (var field in type.GetFields(DeclaredMembers).Where(field => field.IsPublic || field.IsFamily))
            yield return ($"3 {field.Name}", $"{(field.IsPublic ? "public" : "protected")}{(field.IsStatic ? " static" : "")}{(field.IsInitOnly ? " readonly" : "")} {Name(field.FieldType, nullability.Create(field))} {field.Name}");
    }

    private static string DescribeParameter(ParameterInfo parameter, NullabilityInfoContext nullability)
    {
        var text = $"{Name(parameter.ParameterType, nullability.Create(parameter))} {parameter.Name}";
        if (parameter.HasDefaultValue)
            text += " = " + (parameter.DefaultValue switch
            {
                null => "null",
                string value => $"\"{value}\"",
                bool value => value ? "true" : "false",
                var value => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture),
            });
        return text;
    }

    private static string Accessibility(MethodBase method)
        => method.IsPublic ? "public" : "protected";

    private static string Modifiers(MethodInfo method)
    {
        if (method.IsStatic)
            return " static";
        if (method.IsAbstract)
            return " abstract";
        if (!method.IsVirtual || method.IsFinal && method.GetBaseDefinition() == method)
            return "";
        var modifier = method.GetBaseDefinition() == method ? " virtual" : " override";
        return method.IsFinal ? " sealed" + modifier : modifier;
    }

    /// <summary>A C#-like, namespace-qualified name for <paramref name="type"/>, with nullable annotations when known.</summary>
    private static string Name(Type type) => Name(type, null);

    private static string Name(Type type, NullabilityInfo? nullability)
    {
        if (Nullable.GetUnderlyingType(type) is { } underlying)
            return Name(underlying, nullability?.GenericTypeArguments.FirstOrDefault()) + "?";

        var annotation = !type.IsValueType && nullability?.ReadState == NullabilityState.Nullable ? "?" : "";

        if (type.IsArray)
            return Name(type.GetElementType()!, nullability?.ElementType) + "[]" + annotation;

        if (Keywords.TryGetValue(type, out var keyword))
            return keyword + annotation;

        if (type.IsGenericParameter)
            return type.Name + annotation;

        var name = type.IsNested ? Name(type.DeclaringType!) + "." + type.Name : type.Namespace + "." + type.Name;
        if (type.IsGenericType)
        {
            name = name[..name.IndexOf('`', StringComparison.Ordinal)];
            var arguments = type.GetGenericArguments();
            var argumentNullability = nullability?.GenericTypeArguments;
            name += "<" + string.Join(", ", arguments.Select((argument, index) =>
                Name(argument, argumentNullability is { Length: > 0 } infos && index < infos.Length ? infos[index] : null))) + ">";
        }

        return name + annotation;
    }

    private static readonly Dictionary<Type, string> Keywords = new()
    {
        [typeof(void)] = "void",
        [typeof(object)] = "object",
        [typeof(string)] = "string",
        [typeof(bool)] = "bool",
        [typeof(byte)] = "byte",
        [typeof(sbyte)] = "sbyte",
        [typeof(short)] = "short",
        [typeof(ushort)] = "ushort",
        [typeof(int)] = "int",
        [typeof(uint)] = "uint",
        [typeof(long)] = "long",
        [typeof(ulong)] = "ulong",
        [typeof(float)] = "float",
        [typeof(double)] = "double",
        [typeof(decimal)] = "decimal",
        [typeof(char)] = "char",
    };
}