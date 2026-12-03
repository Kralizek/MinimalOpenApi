using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Runtime.CompilerServices;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using MinimalOpenAPI.Generator.CodeGen;

namespace MinimalOpenAPI.Generator.Engine;

/// <summary>
/// Reads, from metadata references only, the facts that the contract-driven stages need before the consumer's
/// compilation exists: contracts generated in referenced assemblies, <c>&lt;MinimalOpenApiType&gt;</c>
/// mappings, and System.Text.Json union support.
/// </summary>
/// <remarks>
/// <para>
/// A <see cref="PortableExecutableReference"/> (file-backed or in memory) is read with
/// <see cref="PortableExecutableReference.GetMetadata"/> and System.Reflection.Metadata, without file I/O. A
/// <see cref="CompilationReference"/>, which IDEs and the Roslyn workspace pass for project references, is read
/// through the referenced compilation's symbols: only the consumer's own compilation is unavailable before
/// compilation, not the compilations it references. Nothing depends on <see cref="PortableExecutableReference.FilePath"/>.
/// </para>
/// <para>
/// For referenced types the facts equal what the compilation-based path derives from symbols. A mapped type
/// declared in the consumer's own project cannot be seen yet; its name is taken from the declaration and the
/// rest is assumed valid. The regular phase resolves every mapping against the compilation and reports
/// MOA024/MOA025 as before, so an invalid mapping still fails the build.
/// </para>
/// </remarks>
internal static class ReferenceMetadataReader
{
    private const string RuntimeAssemblyName = "MinimalOpenAPI";
    private const string ContractsAttributeName = "MinimalOpenAPI.MinimalOpenApiContractsAttribute";
    private const string JsonConverterAttributeName = "System.Text.Json.Serialization.JsonConverterAttribute";
    private const string JsonStringEnumConverterName = "System.Text.Json.Serialization.JsonStringEnumConverter";
    private const string JsonUnionAttributeName = "System.Text.Json.Serialization.JsonUnionAttribute";
    private const string SystemTextJsonAssemblyName = "System.Text.Json";

    /// <summary>The System.Text.Json source generator's context base class.</summary>
    internal const string JsonSerializerContextName = "System.Text.Json.Serialization.JsonSerializerContext";

    /// <summary>
    /// The contracts generated in referenced assemblies, as <see cref="ReferencedDocumentsGenerator.Collect"/>
    /// reports them. The other members of the result are empty: only contracts are needed before compilation.
    /// </summary>
    public static ReferencedMetadata ReadContracts(ImmutableArray<MetadataReference> references, CancellationToken cancellationToken)
    {
        var contracts = new SortedSet<ReferencedContracts>();
        foreach (var reference in references)
        {
            cancellationToken.ThrowIfCancellationRequested();
            switch (reference)
            {
                case CompilationReference compilation:
                    ReadContracts(compilation.Compilation, contracts);
                    break;
                case PortableExecutableReference pe:
                    ReadContracts(pe, references, contracts);
                    break;
            }
        }

        return new ReferencedMetadata([], [], [], [], [], [], [], contracts.ToArray());
    }

    /// <summary>
    /// Resolves <c>&lt;MinimalOpenApiType&gt;</c> items against the metadata references. A type found in a
    /// reference gets its real facts; any other well-formed name is assumed to be declared in the consumer's
    /// project. A malformed or generic name maps nothing, which keeps the generated type as the
    /// compilation-based path does after reporting MOA024.
    /// </summary>
    public static ResolvedTypeMappings ResolveTypeMappings(
        ImmutableArray<TypeMappingItem> items,
        ImmutableArray<MetadataReference> references,
        CancellationToken cancellationToken)
    {
        var resolved = new List<ResolvedTypeMapping>(items.Length);
        foreach (var item in items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            resolved.Add(Resolve(item, references));
        }

        return new ResolvedTypeMappings(resolved);
    }

    /// <summary>
    /// Whether <c>JsonUnionAttribute</c> resolves to System.Text.Json, as the compilation-based path checks with
    /// <c>Compilation.GetTypeByMetadataName</c>: exactly one referenced declaration, in System.Text.Json.
    /// </summary>
    public static bool HasJsonUnionSupport(ImmutableArray<MetadataReference> references, CancellationToken cancellationToken)
    {
        string? assemblyName = null;
        var count = 0;
        foreach (var reference in references)
        {
            cancellationToken.ThrowIfCancellationRequested();
            switch (reference)
            {
                case CompilationReference compilation when compilation.Compilation.Assembly.GetTypeByMetadataName(JsonUnionAttributeName) is { } symbol
                    && symbol.DeclaredAccessibility == Accessibility.Public:
                    count++;
                    assemblyName = compilation.Compilation.AssemblyName;
                    break;
                case PortableExecutableReference pe when Index(pe).Types.TryGetValue(JsonUnionAttributeName, out var type) && type.IsPublic:
                    count++;
                    assemblyName = Index(pe).AssemblyName;
                    break;
            }
        }

        return count == 1 && assemblyName == SystemTextJsonAssemblyName;
    }

    /// <summary>
    /// Whether a reference declares a public <c>JsonSerializerContext</c>, as the compilation-based path checks with
    /// <c>Compilation.GetTypesByMetadataName</c>.
    /// </summary>
    public static bool HasJsonSerializerContext(ImmutableArray<MetadataReference> references, CancellationToken cancellationToken)
    {
        foreach (var reference in references)
        {
            cancellationToken.ThrowIfCancellationRequested();
            switch (reference)
            {
                case CompilationReference compilation when compilation.Compilation.Assembly.GetTypeByMetadataName(JsonSerializerContextName) is { DeclaredAccessibility: Accessibility.Public }:
                    return true;
                case PortableExecutableReference pe when Index(pe).Types.TryGetValue(JsonSerializerContextName, out var type) && type.IsPublic:
                    return true;
            }
        }

        return false;
    }

    private static ResolvedTypeMapping Resolve(TypeMappingItem item, ImmutableArray<MetadataReference> references)
    {
        if (string.IsNullOrWhiteSpace(item.ClrType))
            return new ResolvedTypeMapping(item, null, null);

        var metadataName = item.ClrType!.Trim();
        if (metadataName.StartsWith("global::", StringComparison.Ordinal))
            metadataName = metadataName.Substring("global::".Length);

        if (!IsWellFormedNonGenericName(metadataName))
            return new ResolvedTypeMapping(item, null, "is not a valid non-generic metadata name");

        if (FindReferencedType(metadataName, references) is { } referenced)
            return new ResolvedTypeMapping(item, referenced, null);

        // Declared in the consumer's project, which is not compiled yet; validated by the regular phase.
        return new ResolvedTypeMapping(item, new MappedClrType(DisplayName(metadataName), IsValueType: false, IsStringEnum: true), null);
    }

    private static MappedClrType? FindReferencedType(string metadataName, ImmutableArray<MetadataReference> references)
    {
        foreach (var reference in references)
        {
            switch (reference)
            {
                case CompilationReference compilation
                    when compilation.Compilation.Assembly.GetTypeByMetadataName(metadataName) is { } symbol
                        && IsPubliclyVisible(symbol):
                    return MappedClrType.FromSymbol(symbol);
                case PortableExecutableReference pe
                    when Index(pe).Types.TryGetValue(metadataName, out var type) && type.IsPublic:
                    return FromMetadata(type, references);
            }
        }

        return null;
    }

    private static bool IsPubliclyVisible(ISymbol symbol)
    {
        for (var current = symbol; current is INamedTypeSymbol; current = current.ContainingType)
        {
            if (current.DeclaredAccessibility != Accessibility.Public)
                return false;
        }

        return true;
    }

    private static bool IsWellFormedNonGenericName(string metadataName)
    {
        if (metadataName.Length == 0)
            return false;

        foreach (var segment in metadataName.Split('.', '+'))
        {
            if (!SyntaxFacts.IsValidIdentifier(segment))
                return false;
        }

        return true;
    }

    private static void ReadContracts(Compilation compilation, SortedSet<ReferencedContracts> contracts)
    {
        if (compilation.AssemblyName == RuntimeAssemblyName)
            return;

        foreach (var attribute in compilation.Assembly.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() != ContractsAttributeName
                || attribute.ConstructorArguments.Length != 3
                || attribute.ConstructorArguments[0].Value is not string specName
                || attribute.ConstructorArguments[1].Value is not string contractsNamespace
                || attribute.ConstructorArguments[2].Value is not string documentHash)
            {
                continue;
            }

            var schemas = attribute.NamedArguments.FirstOrDefault(static n => n.Key == "MappedSchemas").Value;
            var types = attribute.NamedArguments.FirstOrDefault(static n => n.Key == "MappedTypes").Value;
            var mapped = new List<(string Schema, MappedClrType Type)>();
            if (schemas.Kind == TypedConstantKind.Array && types.Kind == TypedConstantKind.Array && schemas.Values.Length == types.Values.Length)
            {
                for (var i = 0; i < schemas.Values.Length; i++)
                {
                    if (schemas.Values[i].Value is string schema && types.Values[i].Value is ITypeSymbol type)
                        mapped.Add((schema, MappedClrType.FromSymbol(type)));
                }
            }

            contracts.Add(new ReferencedContracts(specName, contractsNamespace, documentHash, compilation.AssemblyName ?? string.Empty, Encode(mapped)));
        }
    }

    private static void ReadContracts(PortableExecutableReference reference, ImmutableArray<MetadataReference> references, SortedSet<ReferencedContracts> contracts)
    {
        var index = Index(reference);
        if (index.AssemblyName is null or RuntimeAssemblyName)
            return;

        foreach (var (reader, handle) in index.AssemblyAttributes)
        {
            var attribute = reader.GetCustomAttribute(handle);
            if (AttributeTypeName(reader, attribute) != ContractsAttributeName)
                continue;

            CustomAttributeValue<string> value;
            try
            {
                value = attribute.DecodeValue(TypeNameProvider.Instance);
            }
            catch (BadImageFormatException)
            {
                continue;
            }

            if (value.FixedArguments is not [{ Value: string specName }, { Value: string contractsNamespace }, { Value: string documentHash }])
                continue;

            var schemas = NamedArray(value, "MappedSchemas");
            var types = NamedArray(value, "MappedTypes");
            var mapped = schemas.Count == types.Count
                ? schemas.Zip(types, (schema, type) => (schema, ResolveSerializedType(type, references))).ToList()
                : [];
            contracts.Add(new ReferencedContracts(specName, contractsNamespace, documentHash, index.AssemblyName, Encode(mapped)));
        }
    }

    /// <summary>The <see cref="ReferencedContracts.MappedTypes"/> encoding the compilation-based path produces.</summary>
    private static string Encode(IEnumerable<(string Schema, MappedClrType Type)> mapped)
        => string.Join(
            ReferencedContracts.EntrySeparator,
            mapped.Select(static m =>
                $"{m.Schema}{ReferencedContracts.FieldSeparator}{m.Type.TypeName}" +
                $"{ReferencedContracts.FieldSeparator}{(m.Type.IsValueType ? "1" : "0")}" +
                $"{ReferencedContracts.FieldSeparator}{(m.Type.IsStringEnum ? "1" : "0")}"));

    /// <summary>A <c>typeof</c> attribute argument is stored as its serialized (assembly-qualified) name.</summary>
    private static MappedClrType ResolveSerializedType(string serializedName, ImmutableArray<MetadataReference> references)
    {
        var metadataName = StripAssembly(serializedName);
        return FindReferencedType(metadataName, references)
            ?? new MappedClrType(DisplayName(metadataName), IsValueType: false, IsStringEnum: false);
    }

    private static MappedClrType FromMetadata(MetadataType type, ImmutableArray<MetadataReference> references)
    {
        var definition = type.Reader.GetTypeDefinition(type.Handle);
        var baseType = BaseTypeName(type.Reader, definition.BaseType);
        var isEnum = baseType == "System.Enum";
        var isValueType = isEnum || (baseType == "System.ValueType" && type.MetadataName != "System.Enum");
        var isStringEnum = isEnum && definition.GetCustomAttributes()
            .Select(type.Reader.GetCustomAttribute)
            .Where(attribute => AttributeTypeName(type.Reader, attribute) == JsonConverterAttributeName)
            .Select(attribute => TryDecode(attribute))
            .Any(value => value is { FixedArguments: [{ Value: string converter }] } && IsStringEnumConverter(converter, references));
        return new MappedClrType(DisplayName(type.MetadataName), isValueType, isStringEnum);
    }

    private static CustomAttributeValue<string>? TryDecode(CustomAttribute attribute)
    {
        try
        {
            return attribute.DecodeValue(TypeNameProvider.Instance);
        }
        catch (BadImageFormatException)
        {
            return null;
        }
    }

    /// <summary>Walks the converter's base types through the referenced metadata, as <c>MappedClrType</c> does with symbols.</summary>
    private static bool IsStringEnumConverter(string serializedName, ImmutableArray<MetadataReference> references)
    {
        var name = StripAssembly(serializedName);
        for (var depth = 0; depth < 16 && name is not null; depth++)
        {
            var open = GenericDefinitionName(name);
            if (open is JsonStringEnumConverterName or JsonStringEnumConverterName + "`1")
                return true;

            MetadataType? found = null;
            foreach (var reference in references.OfType<PortableExecutableReference>())
            {
                if (Index(reference).Types.TryGetValue(open, out var candidate))
                {
                    found = candidate;
                    break;
                }
            }

            name = found is null ? null : BaseTypeName(found.Reader, found.Reader.GetTypeDefinition(found.Handle).BaseType);
        }

        return false;
    }

    /// <summary>The C# name <c>SymbolDisplayFormat.FullyQualifiedFormat</c> gives a non-generic metadata name.</summary>
    internal static string DisplayName(string metadataName)
    {
        if (SpecialTypes.TryGetValue(metadataName, out var keyword))
            return keyword;

        var segments = metadataName.Replace('+', '.').Split('.')
            .Select(static segment => SyntaxFacts.GetKeywordKind(segment) != SyntaxKind.None ? "@" + segment : segment);
        return "global::" + string.Join(".", segments);
    }

    private static readonly Dictionary<string, string> SpecialTypes = new(StringComparer.Ordinal)
    {
        ["System.Boolean"] = "bool",
        ["System.Byte"] = "byte",
        ["System.SByte"] = "sbyte",
        ["System.Char"] = "char",
        ["System.Decimal"] = "decimal",
        ["System.Double"] = "double",
        ["System.Single"] = "float",
        ["System.Int16"] = "short",
        ["System.UInt16"] = "ushort",
        ["System.Int32"] = "int",
        ["System.UInt32"] = "uint",
        ["System.Int64"] = "long",
        ["System.UInt64"] = "ulong",
        ["System.String"] = "string",
        ["System.Object"] = "object",
    };

    /// <summary>
    /// A type definition. <paramref name="Owner"/> keeps the metadata backing <paramref name="Reader"/> alive for
    /// as long as the cached index holds the reader.
    /// </summary>
    private sealed record MetadataType(Metadata Owner, MetadataReader Reader, TypeDefinitionHandle Handle, string MetadataName, bool IsPublic);

    /// <summary>The type definitions (by metadata name, nested types with '+') and assembly attributes of a reference.</summary>
    private sealed class ReferenceIndex(string? assemblyName, Dictionary<string, MetadataType> types, List<(MetadataReader Reader, CustomAttributeHandle Handle)> assemblyAttributes, Metadata? owner)
    {
        public string? AssemblyName { get; } = assemblyName;

        public Dictionary<string, MetadataType> Types { get; } = types;

        public List<(MetadataReader Reader, CustomAttributeHandle Handle)> AssemblyAttributes { get; } = assemblyAttributes;

        /// <summary>Keeps the metadata backing the readers alive.</summary>
        public Metadata? Owner { get; } = owner;
    }

    private static readonly ConditionalWeakTable<PortableExecutableReference, ReferenceIndex> Indexes = new();

    private static ReferenceIndex Index(PortableExecutableReference reference)
        => Indexes.GetValue(reference, static r => BuildIndex(r));

    private static ReferenceIndex BuildIndex(PortableExecutableReference reference)
    {
        Metadata metadata;
        try
        {
            metadata = reference.GetMetadata();
        }
        catch (Exception ex) when (ex is BadImageFormatException or System.IO.IOException)
        {
            return new ReferenceIndex(null, new Dictionary<string, MetadataType>(StringComparer.Ordinal), [], null);
        }

        var modules = metadata is AssemblyMetadata assembly ? assembly.GetModules() : [(ModuleMetadata)metadata];
        var types = new Dictionary<string, MetadataType>(StringComparer.Ordinal);
        var attributes = new List<(MetadataReader, CustomAttributeHandle)>();
        string? assemblyName = null;
        foreach (var module in modules)
        {
            var reader = module.GetMetadataReader();
            if (reader.IsAssembly && assemblyName is null)
            {
                var definition = reader.GetAssemblyDefinition();
                assemblyName = reader.GetString(definition.Name);
                foreach (var handle in definition.GetCustomAttributes())
                    attributes.Add((reader, handle));
            }

            foreach (var handle in reader.TypeDefinitions)
            {
                var name = MetadataName(reader, handle);
                if (!types.ContainsKey(name))
                    types.Add(name, new MetadataType(metadata, reader, handle, name, IsPublic(reader, handle)));
            }
        }

        return new ReferenceIndex(assemblyName, types, attributes, metadata);
    }

    private static bool IsPublic(MetadataReader reader, TypeDefinitionHandle handle)
    {
        var definition = reader.GetTypeDefinition(handle);
        var visibility = definition.Attributes & TypeAttributes.VisibilityMask;
        return visibility switch
        {
            TypeAttributes.Public => true,
            TypeAttributes.NestedPublic => IsPublic(reader, definition.GetDeclaringType()),
            _ => false,
        };
    }

    private static string MetadataName(MetadataReader reader, TypeDefinitionHandle handle)
    {
        var definition = reader.GetTypeDefinition(handle);
        var name = reader.GetString(definition.Name);
        var declaring = definition.GetDeclaringType();
        if (!declaring.IsNil)
            return MetadataName(reader, declaring) + "+" + name;

        var ns = reader.GetString(definition.Namespace);
        return ns.Length == 0 ? name : ns + "." + name;
    }

    /// <summary>The metadata name of a base type, or <see langword="null"/> for none (System.Object and interfaces have a nil base).</summary>
    private static string? BaseTypeName(MetadataReader reader, EntityHandle handle)
        => handle.IsNil ? null : handle.Kind switch
        {
            HandleKind.TypeDefinition => MetadataName(reader, (TypeDefinitionHandle)handle),
            HandleKind.TypeReference => TypeReferenceName(reader, (TypeReferenceHandle)handle),
            HandleKind.TypeSpecification => GenericBaseName(reader, (TypeSpecificationHandle)handle),
            _ => null,
        };

    private static string TypeReferenceName(MetadataReader reader, TypeReferenceHandle handle)
    {
        var reference = reader.GetTypeReference(handle);
        var name = reader.GetString(reference.Name);
        if (reference.ResolutionScope.Kind == HandleKind.TypeReference)
            return TypeReferenceName(reader, (TypeReferenceHandle)reference.ResolutionScope) + "+" + name;

        var ns = reader.GetString(reference.Namespace);
        return ns.Length == 0 ? name : ns + "." + name;
    }

    private static string? GenericBaseName(MetadataReader reader, TypeSpecificationHandle handle)
    {
        // A generic instantiation (for example JsonStringEnumConverter<TEnum>): its open definition.
        var blob = reader.GetBlobReader(reader.GetTypeSpecification(handle).Signature);
        if (blob.ReadSignatureTypeCode() != SignatureTypeCode.GenericTypeInstance)
            return null;

        blob.ReadSignatureTypeCode(); // class or value type
        return BaseTypeName(reader, blob.ReadTypeHandle());
    }

    private static string? AttributeTypeName(MetadataReader reader, CustomAttribute attribute)
        => attribute.Constructor.Kind switch
        {
            HandleKind.MethodDefinition => MetadataName(reader, reader.GetMethodDefinition((MethodDefinitionHandle)attribute.Constructor).GetDeclaringType()),
            HandleKind.MemberReference => reader.GetMemberReference((MemberReferenceHandle)attribute.Constructor).Parent is { Kind: HandleKind.TypeReference } parent
                ? TypeReferenceName(reader, (TypeReferenceHandle)parent)
                : null,
            _ => null,
        };

    private static List<string> NamedArray(CustomAttributeValue<string> value, string name)
    {
        var result = new List<string>();
        foreach (var argument in value.NamedArguments)
        {
            if (argument.Name != name || argument.Value is not ImmutableArray<CustomAttributeTypedArgument<string>> items)
                continue;
            foreach (var item in items)
            {
                if (item.Value is string text)
                    result.Add(text);
            }
        }

        return result;
    }

    private static string StripAssembly(string serializedName)
    {
        // "Ns.Type`1[[Arg, Asm]], Asm" -> "Ns.Type`1[[Arg, Asm]]"; plain names lose the assembly part.
        var depth = 0;
        for (var i = 0; i < serializedName.Length; i++)
        {
            depth += serializedName[i] switch { '[' => 1, ']' => -1, _ => 0 };
            if (serializedName[i] == ',' && depth == 0)
                return serializedName.Substring(0, i);
        }

        return serializedName;
    }

    private static string GenericDefinitionName(string name)
    {
        var bracket = name.IndexOf('[');
        return bracket < 0 ? name : name.Substring(0, bracket);
    }

    /// <summary>Decodes attribute arguments, representing types by their (serialized) names.</summary>
    private sealed class TypeNameProvider : ICustomAttributeTypeProvider<string>
    {
        public static readonly TypeNameProvider Instance = new();

        public string GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode.ToString();

        public string GetSystemType() => "System.Type";

        public string GetSZArrayType(string elementType) => elementType + "[]";

        public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) => MetadataName(reader, handle);

        public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind) => TypeReferenceName(reader, handle);

        public string GetTypeFromSerializedName(string name) => name;

        public PrimitiveTypeCode GetUnderlyingEnumType(string type) => PrimitiveTypeCode.Int32;

        public bool IsSystemType(string type) => type == "System.Type";
    }
}