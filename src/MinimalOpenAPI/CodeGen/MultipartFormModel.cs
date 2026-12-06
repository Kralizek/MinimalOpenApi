using MinimalOpenAPI.Abstractions.Models;

namespace MinimalOpenAPI.Generator.CodeGen;

/// <summary>A field of a generated <c>multipart/form-data</c> record.</summary>
/// <param name="Name">The form field name (the OpenAPI property name).</param>
/// <param name="CSharpName">The C# property name.</param>
/// <param name="Schema">The OpenAPI property schema.</param>
/// <param name="CSharpType">The C# property type, nullable annotation included.</param>
/// <param name="IsRequired">Whether the field is listed in the OpenAPI <c>required</c> list.</param>
/// <param name="IsRequiredMember">Whether the property is a C# <c>required</c> member.</param>
/// <param name="Nullable">Whether the property type is nullable.</param>
/// <param name="NestedRecord">The generated form record of a nested object field, or <see langword="null"/>.</param>
internal sealed record MultipartFormField(
    string Name,
    string CSharpName,
    OpenApiSchema Schema,
    string CSharpType,
    bool IsRequired,
    bool IsRequiredMember,
    bool Nullable,
    string? NestedRecord);

/// <summary>A generated <c>multipart/form-data</c> record: the request record or a nested object record.</summary>
internal sealed record MultipartFormRecord(string TypeName, IReadOnlyList<MultipartFormField> Fields);

/// <summary>
/// The records generated for a <c>multipart/form-data</c> request body, shared by the handler base
/// (which declares them) and the endpoint mapping (which binds their fields one by one and reconstructs them).
/// </summary>
internal static class MultipartFormModel
{
    /// <summary>
    /// Returns the form records of <paramref name="schema"/>, nested records first (dependency order)
    /// and the request record last. Fields that cannot be bound from form data are omitted and added
    /// to <paramref name="unsupportedShapes"/>.
    /// </summary>
    public static IReadOnlyList<MultipartFormRecord> Create(
        string typeName,
        OpenApiSchema schema,
        SchemaDirectionalityAnalysis directionality,
        IReadOnlyDictionary<string, OpenApiSchema> allSchemas,
        List<MultipartUnsupportedShape> unsupportedShapes,
        string? contractsNamespace)
    {
        // Each entry: (resolved schema, C# type name, original property schema for lookup).
        var nested = new List<(OpenApiSchema Schema, string TypeName, OpenApiSchema OriginalPropSchema)>();
        CollectNestedTypes(schema, typeName, directionality, allSchemas, nested);

        string? ResolveNested(OpenApiSchema propSchema)
        {
            foreach (var (_, nestedTypeName, originalPropSchema) in nested)
                if (ReferenceEquals(originalPropSchema, propSchema)) return nestedTypeName;
            return null;
        }

        var records = new List<MultipartFormRecord>(nested.Count + 1);
        foreach (var (nestedSchema, nestedTypeName, _) in nested)
            records.Add(CreateRecord(nestedTypeName, nestedSchema, directionality, allSchemas, ResolveNested, unsupportedShapes, contractsNamespace));
        records.Add(CreateRecord(typeName, schema, directionality, allSchemas, ResolveNested, unsupportedShapes, contractsNamespace));
        return records;
    }

    /// <summary>
    /// The fields of a component schema mapped to an existing CLR type, for checked construction of that type from
    /// form fields. Nested objects are not resolved: the caller decides whether the component can be constructed.
    /// </summary>
    public static MultipartFormRecord CreateMappedRecord(
        string typeName,
        OpenApiSchema schema,
        SchemaDirectionalityAnalysis directionality,
        IReadOnlyDictionary<string, OpenApiSchema> allSchemas,
        string? contractsNamespace)
        => CreateRecord(typeName, schema, directionality, allSchemas, static _ => null, [], contractsNamespace);

    private static MultipartFormRecord CreateRecord(
        string typeName,
        OpenApiSchema schema,
        SchemaDirectionalityAnalysis directionality,
        IReadOnlyDictionary<string, OpenApiSchema> allSchemas,
        Func<OpenApiSchema, string?> resolveNested,
        List<MultipartUnsupportedShape> unsupportedShapes,
        string? contractsNamespace)
    {
        var fields = new List<MultipartFormField>();
        foreach (var propKvp in schema.Properties)
        {
            var propName = propKvp.Key;
            var propSchema = propKvp.Value;
            if (!directionality.ShouldIncludeProperty(propSchema, SchemaGenerationScope.Request))
                continue;

            var isRequired = schema.Required.Contains(propName, StringComparer.OrdinalIgnoreCase);
            var nullable = directionality.IsNullable(propSchema) || !isRequired;
            var csharpName = TypeMapper.ToPascalCase(propName);

            string csharpTypeName;
            var nestedFormTypeName = resolveNested(propSchema);
            if (nestedFormTypeName is not null)
            {
                // Nested object type — use the generated form-specific record.
                csharpTypeName = nullable ? $"{nestedFormTypeName}?" : nestedFormTypeName;
            }
            else if (HandlerBaseGenerator.IsUnsupportedMultipartFormShape(propSchema, allSchemas, directionality.IsMapped))
            {
                // Cannot bind via form data — emit a diagnostic entry and skip.
                unsupportedShapes.Add(new MultipartUnsupportedShape(typeName, propName));
                continue;
            }
            else
            {
                // Scalar, IFormFile, IReadOnlyList<IFormFile>, or referenced scalar/enum.
                csharpTypeName = TypeMapper.MapFormFieldSchema(
                    propSchema,
                    nullable: nullable,
                    contractsNamespace: contractsNamespace,
                    resolveReference: directionality.References(SchemaGenerationScope.Neutral));
            }

            fields.Add(new MultipartFormField(propName, csharpName, propSchema, csharpTypeName, isRequired, isRequired && !nullable, nullable, nestedFormTypeName));
        }

        return new MultipartFormRecord(typeName, fields);
    }

    /// <summary>
    /// Recursively collects all form-specific nested record types required by
    /// <paramref name="schema"/>'s object properties in dependency order.
    /// </summary>
    private static void CollectNestedTypes(
        OpenApiSchema schema,
        string parentTypeName,
        SchemaDirectionalityAnalysis directionality,
        IReadOnlyDictionary<string, OpenApiSchema> allSchemas,
        List<(OpenApiSchema Schema, string TypeName, OpenApiSchema OriginalPropSchema)> collected)
    {
        foreach (var propKvp in schema.Properties)
        {
            var propName = propKvp.Key;
            var propSchema = propKvp.Value;
            if (!directionality.ShouldIncludeProperty(propSchema, SchemaGenerationScope.Request))
                continue;

            var nestedTypeName = parentTypeName + TypeMapper.ToPascalCase(propName);

            // Resolve the property to an object schema (inline or via $ref). A component mapped to an
            // existing CLR type is bound as that type, not as a nested form record.
            OpenApiSchema? resolvedSchema = null;
            if (propSchema.Reference is not null)
            {
                if (directionality.IsMapped(propSchema.Reference))
                    continue;
                allSchemas.TryGetValue(propSchema.Reference, out resolvedSchema);
            }
            else if (TypeMapper.IsInlineObject(propSchema))
            {
                resolvedSchema = propSchema;
            }

            if (resolvedSchema is null || !TypeMapper.IsInlineObject(resolvedSchema))
                continue;

            // Recurse first so dependencies are emitted before the type that uses them.
            CollectNestedTypes(resolvedSchema, nestedTypeName, directionality, allSchemas, collected);
            collected.Add((resolvedSchema, nestedTypeName, propSchema));
        }
    }
}