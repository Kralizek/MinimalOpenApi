using MinimalOpenAPI.Abstractions.Models;

namespace MinimalOpenAPI.Generator.CodeGen;

internal static class SchemaReferenceValidator
{
    public static IReadOnlyList<string> FindAliasCycles(IReadOnlyDictionary<string, OpenApiSchema> components)
    {
        var completed = new HashSet<string>(StringComparer.Ordinal);
        var cycles = new List<string>();
        foreach (var component in components.Keys.OrderBy(static name => name, StringComparer.Ordinal))
        {
            var path = new List<string>();
            var positions = new Dictionary<string, int>(StringComparer.Ordinal);
            var current = component;
            while (!completed.Contains(current) && components.TryGetValue(current, out var schema)
                   && schema.Reference is { } target)
            {
                if (positions.TryGetValue(current, out var start))
                {
                    cycles.Add(string.Join(" -> ", path.Skip(start).Concat([current])));
                    break;
                }

                positions.Add(current, path.Count);
                path.Add(current);
                current = target;
            }

            completed.UnionWith(path);
        }

        return cycles;
    }

    public static IReadOnlyList<string> FindUnresolvedReferences(OpenApiDocument document)
    {
        var unresolved = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<OpenApiSchema>();

        foreach (var schema in document.Schemas.Values)
            Visit(schema, document.Schemas, unresolved, visited);

        foreach (var parameter in document.ComponentParameters.Values)
            Visit(parameter.Schema, document.Schemas, unresolved, visited);

        foreach (var operation in document.Operations)
        {
            foreach (var parameter in operation.Parameters)
                Visit(parameter.Schema, document.Schemas, unresolved, visited);

            if (operation.RequestBody?.Schema is { } requestSchema)
                Visit(requestSchema, document.Schemas, unresolved, visited);

            foreach (var response in operation.Responses)
            {
                if (response.Schema is { } responseSchema)
                    Visit(responseSchema, document.Schemas, unresolved, visited);
            }
        }

        return unresolved.OrderBy(static reference => reference, StringComparer.Ordinal).ToArray();
    }

    private static void Visit(
        OpenApiSchema schema,
        IReadOnlyDictionary<string, OpenApiSchema> components,
        HashSet<string> unresolved,
        HashSet<OpenApiSchema> visited)
    {
        if (!visited.Add(schema))
            return;

        if (schema.Reference is not null)
        {
            const string localSchemaPrefix = "#/components/schemas/";
            if (schema.RawReference is not null &&
                !schema.RawReference.StartsWith(localSchemaPrefix, StringComparison.Ordinal))
            {
                unresolved.Add(schema.RawReference);
                return;
            }

            if (!components.TryGetValue(schema.Reference, out var referenced))
            {
                unresolved.Add(schema.RawReference ?? schema.Reference);
                return;
            }

            Visit(referenced, components, unresolved, visited);
        }

        foreach (var property in schema.Properties.Values)
            Visit(property, components, unresolved, visited);

        foreach (var part in schema.AllOf)
            Visit(part, components, unresolved, visited);

        if (schema.OneOf is { } oneOf)
        {
            foreach (var part in oneOf)
                Visit(part, components, unresolved, visited);
        }

        if (schema.AnyOf is { } anyOf)
        {
            foreach (var part in anyOf)
                Visit(part, components, unresolved, visited);
        }

        if (schema.Items is { } items)
            Visit(items, components, unresolved, visited);

        if (schema.AdditionalProperties is { } additionalProperties)
            Visit(additionalProperties, components, unresolved, visited);
    }
}