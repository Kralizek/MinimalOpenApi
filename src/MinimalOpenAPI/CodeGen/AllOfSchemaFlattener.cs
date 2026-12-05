using MinimalOpenAPI.Abstractions.Models;

namespace MinimalOpenAPI.Generator.CodeGen;

internal sealed record AllOfPropertyConflict(string SchemaName, string PropertyName, bool InvolvesUnion = false);

internal static class AllOfSchemaFlattener
{
    public static OpenApiSchema Resolve(
        OpenApiSchema schema,
        IReadOnlyDictionary<string, OpenApiSchema> allSchemas,
        string ownerSchemaName,
        List<AllOfPropertyConflict> conflicts)
        => ResolveCore(
            schema,
            allSchemas,
            ownerSchemaName,
            conflicts,
            new HashSet<string>(StringComparer.Ordinal));

    private static OpenApiSchema ResolveCore(
        OpenApiSchema schema,
        IReadOnlyDictionary<string, OpenApiSchema> allSchemas,
        string ownerSchemaName,
        List<AllOfPropertyConflict> conflicts,
        HashSet<string> expandingReferences)
    {
        // Union alternatives are flattened separately when analyzing and emitting cases.
        // Keep union identity stable so all consumers resolve the same declaration.
        if (TypeMapper.IsUnionSchema(schema))
            return schema;

        var resolvedProperties = new Dictionary<string, OpenApiSchema>(StringComparer.Ordinal);
        foreach (var property in schema.Properties)
            resolvedProperties[property.Key] = ResolveCore(property.Value, allSchemas, ownerSchemaName, conflicts, expandingReferences);

        var resolvedItems = schema.Items is not null
            ? ResolveCore(schema.Items, allSchemas, ownerSchemaName, conflicts, expandingReferences)
            : null;

        var resolvedAdditionalProperties = schema.AdditionalProperties is not null
            ? ResolveCore(schema.AdditionalProperties, allSchemas, ownerSchemaName, conflicts, expandingReferences)
            : null;

        if (schema.AllOf.Count == 0)
        {
            return new OpenApiSchema
            {
                Type = schema.Type,
                Format = schema.Format,
                Nullable = schema.Nullable,
                ReadOnly = schema.ReadOnly,
                WriteOnly = schema.WriteOnly,
                Reference = schema.Reference,
                RawReference = schema.RawReference,
                Items = resolvedItems,
                OneOf = ResolveCompositionSchemas(schema.OneOf, allSchemas, ownerSchemaName, conflicts, expandingReferences),
                AnyOf = ResolveCompositionSchemas(schema.AnyOf, allSchemas, ownerSchemaName, conflicts, expandingReferences),
                Discriminator = CloneDiscriminator(schema.Discriminator),
                Properties = resolvedProperties,
                Required = schema.Required.ToList(),
                Enum = schema.Enum?.ToList(),
                MinLength = schema.MinLength,
                MaxLength = schema.MaxLength,
                Pattern = schema.Pattern,
                Minimum = schema.Minimum,
                Maximum = schema.Maximum,
                MinimumLiteral = schema.MinimumLiteral,
                MaximumLiteral = schema.MaximumLiteral,
                MinItems = schema.MinItems,
                MaxItems = schema.MaxItems,
                AdditionalProperties = resolvedAdditionalProperties,
                AdditionalPropertiesAllowed = schema.AdditionalPropertiesAllowed,
                Default = schema.Default
            };
        }

        var mergedProperties = new Dictionary<string, OpenApiSchema>(StringComparer.Ordinal);
        var mergedRequired = new HashSet<string>(StringComparer.Ordinal);
        var conflictedProperties = new HashSet<string>(StringComparer.Ordinal);
        var mergedAdditionalProperties = resolvedAdditionalProperties;
        var mergedAdditionalPropertiesAllowed = schema.AdditionalPropertiesAllowed;
        var resolvedAllOfSchemas = new List<OpenApiSchema>(schema.AllOf.Count);

        foreach (var allOfSchema in schema.AllOf)
        {
            var resolvedAllOfSchema = ResolveCore(allOfSchema, allSchemas, ownerSchemaName, conflicts, expandingReferences);
            if (resolvedAllOfSchema.Reference is not null
                && resolvedAllOfSchema.AllOf.Count == 0
                && resolvedAllOfSchema.Properties.Count == 0)
            {
                resolvedAllOfSchema = ResolveReferencedSchema(
                    resolvedAllOfSchema.Reference,
                    allSchemas,
                    ownerSchemaName,
                    conflicts,
                    expandingReferences);
            }

            resolvedAllOfSchemas.Add(resolvedAllOfSchema);
            MergeInto(
                targetProperties: mergedProperties,
                targetRequired: mergedRequired,
                targetAdditionalProperties: ref mergedAdditionalProperties,
                targetAdditionalPropertiesAllowed: ref mergedAdditionalPropertiesAllowed,
                sourceSchema: resolvedAllOfSchema,
                allSchemas: allSchemas,
                ownerSchemaName: ownerSchemaName,
                conflicts: conflicts,
                conflictedProperties: conflictedProperties);
        }

        MergeInto(
            targetProperties: mergedProperties,
            targetRequired: mergedRequired,
            targetAdditionalProperties: ref mergedAdditionalProperties,
            targetAdditionalPropertiesAllowed: ref mergedAdditionalPropertiesAllowed,
            sourceSchema: new OpenApiSchema
            {
                Properties = resolvedProperties,
                Required = schema.Required.ToList(),
                AdditionalProperties = resolvedAdditionalProperties,
                AdditionalPropertiesAllowed = schema.AdditionalPropertiesAllowed
            },
            allSchemas: allSchemas,
            ownerSchemaName: ownerSchemaName,
            conflicts: conflicts,
            conflictedProperties: conflictedProperties);

        return new OpenApiSchema
        {
            Type = "object",
            Nullable = schema.Nullable,
            ReadOnly = schema.ReadOnly,
            WriteOnly = schema.WriteOnly,
            AllOf = resolvedAllOfSchemas.Any(ContainsComposition)
                ? resolvedAllOfSchemas
                : new List<OpenApiSchema>(),
            OneOf = ResolveCompositionSchemas(schema.OneOf, allSchemas, ownerSchemaName, conflicts, expandingReferences),
            AnyOf = ResolveCompositionSchemas(schema.AnyOf, allSchemas, ownerSchemaName, conflicts, expandingReferences),
            Discriminator = CloneDiscriminator(schema.Discriminator),
            Properties = mergedProperties,
            Required = mergedRequired.ToList(),
            AdditionalProperties = mergedAdditionalProperties,
            AdditionalPropertiesAllowed = mergedAdditionalPropertiesAllowed,
            Default = schema.Default
        };
    }

    private static bool ContainsComposition(OpenApiSchema schema)
        => schema.OneOf is not null
            || schema.AnyOf is not null
            || schema.Discriminator is not null
            || schema.AllOf.Any(ContainsComposition);

    private static List<OpenApiSchema>? ResolveCompositionSchemas(
        List<OpenApiSchema>? alternatives,
        IReadOnlyDictionary<string, OpenApiSchema> allSchemas,
        string ownerSchemaName,
        List<AllOfPropertyConflict> conflicts,
        HashSet<string> expandingReferences)
        => alternatives?.Select(alternative =>
            ResolveCore(alternative, allSchemas, ownerSchemaName, conflicts, expandingReferences)).ToList();

    private static OpenApiDiscriminator? CloneDiscriminator(OpenApiDiscriminator? discriminator)
        => discriminator is null
            ? null
            : new OpenApiDiscriminator
            {
                PropertyName = discriminator.PropertyName,
                Mapping = new Dictionary<string, string>(discriminator.Mapping, StringComparer.Ordinal)
            };

    private static OpenApiSchema ResolveReferencedSchema(
        string referenceName,
        IReadOnlyDictionary<string, OpenApiSchema> allSchemas,
        string ownerSchemaName,
        List<AllOfPropertyConflict> conflicts,
        HashSet<string> expandingReferences)
    {
        if (!allSchemas.TryGetValue(referenceName, out var referencedSchema))
            return new OpenApiSchema { Reference = referenceName };

        // allOf may legitimately form cycles across component refs (A -> B -> A).
        // Stop recursive expansion when we revisit a ref currently being expanded.
        if (!expandingReferences.Add(referenceName))
            return new OpenApiSchema { Reference = referenceName };

        try
        {
            return ResolveCore(referencedSchema, allSchemas, ownerSchemaName, conflicts, expandingReferences);
        }
        finally
        {
            expandingReferences.Remove(referenceName);
        }
    }

    private static void MergeInto(
        Dictionary<string, OpenApiSchema> targetProperties,
        HashSet<string> targetRequired,
        ref OpenApiSchema? targetAdditionalProperties,
        ref bool targetAdditionalPropertiesAllowed,
        OpenApiSchema sourceSchema,
        IReadOnlyDictionary<string, OpenApiSchema> allSchemas,
        string ownerSchemaName,
        List<AllOfPropertyConflict> conflicts,
        HashSet<string> conflictedProperties)
    {
        foreach (var required in sourceSchema.Required)
            targetRequired.Add(required);

        foreach (var property in sourceSchema.Properties)
        {
            if (!targetProperties.TryGetValue(property.Key, out var existing))
            {
                targetProperties[property.Key] = property.Value;
                continue;
            }

            if (AreEquivalent(existing, property.Value))
                continue;

            targetProperties[property.Key] = CreateRawJsonFallbackSchema();
            var involvesUnion = ContainsUnion(existing, allSchemas) || ContainsUnion(property.Value, allSchemas);
            if (conflictedProperties.Add(property.Key) || involvesUnion)
                conflicts.Add(new AllOfPropertyConflict(ownerSchemaName, property.Key, involvesUnion));
        }

        if (sourceSchema.AdditionalPropertiesAllowed)
            targetAdditionalPropertiesAllowed = true;

        if (sourceSchema.AdditionalProperties is null)
            return;

        if (targetAdditionalProperties is null)
        {
            targetAdditionalProperties = sourceSchema.AdditionalProperties;
            return;
        }

        if (!AreEquivalent(targetAdditionalProperties, sourceSchema.AdditionalProperties))
        {
            if (ContainsUnion(targetAdditionalProperties, allSchemas) || ContainsUnion(sourceSchema.AdditionalProperties, allSchemas))
                conflicts.Add(new AllOfPropertyConflict(ownerSchemaName, "additionalProperties", InvolvesUnion: true));
            targetAdditionalProperties = null;
            targetAdditionalPropertiesAllowed = true;
        }
    }

    internal static bool ContainsUnion(OpenApiSchema schema, IReadOnlyDictionary<string, OpenApiSchema> allSchemas)
    {
        var visited = new HashSet<OpenApiSchema>();
        return Visit(schema);

        bool Visit(OpenApiSchema current)
            => visited.Add(current) && (TypeMapper.IsUnionSchema(current)
                || (current.Reference is { } reference && allSchemas.TryGetValue(reference, out var target) && Visit(target))
                || current.Properties.Values.Any(Visit)
                || (current.Items is { } item && Visit(item))
                || (current.AdditionalProperties is { } value && Visit(value))
                || current.AllOf.Any(Visit));
    }

    /// <summary>
    /// Integer schemas compare the exact integral bounds they permit (rounded inward), so <c>minimum: 1.5</c> and
    /// <c>minimum: 2</c> are equivalent while distinct values that collapse to the same <see cref="double"/> are
    /// not. Other schemas compare their bounds as authored numbers.
    /// </summary>
    private static bool HaveEquivalentNumericBounds(OpenApiSchema left, OpenApiSchema right) =>
        string.Equals(left.Type, "integer", StringComparison.OrdinalIgnoreCase)
        && string.Equals(right.Type, "integer", StringComparison.OrdinalIgnoreCase)
            ? ValidationAttributeEmitter.HaveEquivalentIntegralBounds(left, right)
            : left.Minimum == right.Minimum && left.Maximum == right.Maximum;

    private static bool AreEquivalent(OpenApiSchema left, OpenApiSchema right)
    {
        if (!string.Equals(left.Type, right.Type, StringComparison.Ordinal)
            || !string.Equals(left.Format, right.Format, StringComparison.Ordinal)
            || left.Nullable != right.Nullable
            || !string.Equals(left.Reference, right.Reference, StringComparison.Ordinal)
            || left.AdditionalPropertiesAllowed != right.AdditionalPropertiesAllowed
            || left.ReadOnly != right.ReadOnly
            || left.WriteOnly != right.WriteOnly
            || left.MinLength != right.MinLength
            || left.MaxLength != right.MaxLength
            || !string.Equals(left.Pattern, right.Pattern, StringComparison.Ordinal)
            || !HaveEquivalentNumericBounds(left, right)
            || left.MinItems != right.MinItems
            || left.MaxItems != right.MaxItems
            || !string.Equals(left.Default, right.Default, StringComparison.Ordinal))
        {
            return false;
        }

        if (!SequenceEqual(left.Enum, right.Enum))
            return false;
        if (!SetEqual(left.Required, right.Required))
            return false;
        if (!AreEquivalentNullable(left.Items, right.Items))
            return false;
        if (!AreEquivalentNullable(left.AdditionalProperties, right.AdditionalProperties))
            return false;
        if (!CompositionEqual(left.OneOf, right.OneOf) || !CompositionEqual(left.AnyOf, right.AnyOf))
            return false;
        if (!DiscriminatorEqual(left.Discriminator, right.Discriminator))
            return false;
        if (!DictionaryEqual(left.Properties, right.Properties))
            return false;
        if (left.AllOf.Count != right.AllOf.Count)
            return false;

        for (var i = 0; i < left.AllOf.Count; i++)
        {
            if (!AreEquivalent(left.AllOf[i], right.AllOf[i]))
                return false;
        }

        return true;
    }

    private static bool CompositionEqual(List<OpenApiSchema>? left, List<OpenApiSchema>? right)
    {
        if (left is null || right is null)
            return left is null && right is null;

        if (left.Count != right.Count)
            return false;

        for (var i = 0; i < left.Count; i++)
        {
            if (!AreEquivalent(left[i], right[i]))
                return false;
        }

        return true;
    }

    private static bool DiscriminatorEqual(OpenApiDiscriminator? left, OpenApiDiscriminator? right)
    {
        if (left is null || right is null)
            return left is null && right is null;

        if (!string.Equals(left.PropertyName, right.PropertyName, StringComparison.Ordinal)
            || left.Mapping.Count != right.Mapping.Count)
        {
            return false;
        }

        foreach (var mapping in left.Mapping)
        {
            if (!right.Mapping.TryGetValue(mapping.Key, out var reference)
                || !string.Equals(mapping.Value, reference, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static bool AreEquivalentNullable(OpenApiSchema? left, OpenApiSchema? right)
    {
        if (left is null || right is null)
            return left is null && right is null;
        return AreEquivalent(left, right);
    }

    private static bool DictionaryEqual(
        Dictionary<string, OpenApiSchema> left,
        Dictionary<string, OpenApiSchema> right)
    {
        if (left.Count != right.Count)
            return false;

        foreach (var pair in left)
        {
            if (!right.TryGetValue(pair.Key, out var rightValue))
                return false;
            if (!AreEquivalent(pair.Value, rightValue))
                return false;
        }

        return true;
    }

    private static bool SequenceEqual(List<string>? left, List<string>? right)
    {
        if (left is null || right is null)
            return left is null && right is null;

        if (left.Count != right.Count)
            return false;

        for (var i = 0; i < left.Count; i++)
        {
            if (!string.Equals(left[i], right[i], StringComparison.Ordinal))
                return false;
        }

        return true;
    }

    private static bool SetEqual(List<string> left, List<string> right)
    {
        if (left.Count != right.Count)
            return false;

        var set = new HashSet<string>(left, StringComparer.Ordinal);
        foreach (var value in right)
        {
            if (!set.Remove(value))
                return false;
        }

        return set.Count == 0;
    }

    private static OpenApiSchema CreateRawJsonFallbackSchema()
        // This sentinel type is recognized by TypeMapper.MapSchema and maps to
        // global::System.Text.Json.JsonElement — the appropriate fallback for a JSON property
        // whose type could not be determined during allOf flattening.
        => new() { Type = TypeMapper.RawJsonSentinelType };
}