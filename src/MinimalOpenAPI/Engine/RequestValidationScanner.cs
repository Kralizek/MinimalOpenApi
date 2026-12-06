using MinimalOpenAPI.Abstractions.Models;
using MinimalOpenAPI.Generator.CodeGen;

namespace MinimalOpenAPI.Generator.Engine;

/// <summary>Finds generated request inputs that need ASP.NET Core validation rather than binding alone.</summary>
internal static class RequestValidationScanner
{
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

    private static bool IsValidated(OpenApiDocument document, OpenApiSchema schema, HashSet<string> visited, bool ownConstraints = true)
    {
        if (schema.Reference is { } reference)
        {
            // Constraints on a referenced component itself aren't copied to the referencing property.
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