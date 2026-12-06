using MinimalOpenAPI.Abstractions.Models;
using MinimalOpenAPI.Generator.CodeGen;

namespace MinimalOpenAPI.Generator.Engine;

/// <summary>
/// Finds whether the generated endpoints of a document receive request inputs that carry generated validation
/// attributes: JSON and multipart request bodies (with the component schemas they reach) and query and header
/// parameters. Path and cookie parameters get no generated attributes; response-only schemas, read-only
/// properties (absent from request projections) and union cases are not request validation inputs here.
/// Only ASP.NET Core validation enforces these attributes, so a constraint that binding already enforces
/// (an enum, a malformed number) does not count.
/// </summary>
internal static class RequestValidationScanner
{
    /// <summary>Whether any generated endpoint of <paramref name="document"/> has a validated request input.</summary>
    public static bool HasValidatedRequestInputs(OpenApiDocument document)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        foreach (var operation in document.Operations)
        {
            foreach (var parameter in operation.Parameters)
            {
                var resolved = parameter.Reference is { } name && document.ComponentParameters.TryGetValue(name, out var component)
                    ? component
                    : parameter;
                if (resolved.Location is ParameterLocation.Query or ParameterLocation.Header
                    && IsValidated(document, resolved.Schema, visited))
                    return true;
            }

            if (operation.RequestBody?.Schema is { } body && IsValidated(document, body, visited))
                return true;
        }

        return false;
    }

    // ownConstraints is false for array items: constraints on items are not generated (only the array's own
    // minItems/maxItems are), but object items are validated through their properties.
    private static bool IsValidated(OpenApiDocument document, OpenApiSchema schema, HashSet<string> visited, bool ownConstraints = true)
    {
        if (schema.Reference is { } reference)
        {
            // A property declared as a reference does not take the component's own constraints (multipart fields
            // aside); the component's properties are validated on the referenced type.
            return visited.Add(reference)
                && document.Schemas.TryGetValue(reference, out var target)
                && IsValidated(document, target, visited, ownConstraints: false);
        }

        if (ownConstraints && ValidationAttributeEmitter.GetAttributes(schema).Any())
            return true;

        foreach (var property in schema.Properties.Values)
        {
            if (!property.ReadOnly && IsValidated(document, property, visited))
                return true;
        }

        foreach (var part in schema.AllOf)
        {
            if (IsValidated(document, part, visited))
                return true;
        }

        return schema.Items is { } items && IsValidated(document, items, visited, ownConstraints: false);
    }
}