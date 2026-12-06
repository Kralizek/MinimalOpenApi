using MinimalOpenAPI.Abstractions.Models;
using MinimalOpenAPI.Generator.CodeGen;

namespace MinimalOpenAPI.Generator.Engine;

/// <summary>Finds generated request inputs that need ASP.NET Core validation rather than binding alone.</summary>
internal static class RequestValidationScanner
{
    public static bool HasValidatedRequestInputs(DocumentPlan plan)
    {
        var references = plan.Directionality.References(SchemaGenerationScope.Neutral);
        var visited = new HashSet<(OpenApiSchema Schema, bool OwnConstraints)>();
        foreach (var operation in plan.Operations)
        {
            foreach (var parameter in operation.Parameters.Where(static p => p.Location != ParameterLocation.Path))
            {
                var type = TypeMapper.MapSchema(parameter.Schema, resolveReference: references, resolveInline: _ => "object");
                if (ValidationAttributeEmitter.GetPropertyAttributes(parameter.Schema, references, type).Any())
                    return true;
            }

            if ((TypeMapper.ShouldGenerateJsonBody(operation.RequestBody) || TypeMapper.ShouldGenerateMultipartFormBody(operation.RequestBody))
                && operation.RequestBody?.Schema is { } body && IsValidated(plan.Directionality, body, visited, ownConstraints: false))
                return true;
        }

        return false;
    }

    private static bool IsValidated(
        SchemaDirectionalityAnalysis directionality,
        OpenApiSchema schema,
        HashSet<(OpenApiSchema Schema, bool OwnConstraints)> visited,
        bool ownConstraints)
    {
        var references = directionality.References(SchemaGenerationScope.Request);
        var effective = references.Resolve(schema);
        if (!effective.IsResolved || effective.Mapping is not null || !visited.Add((effective.Schema, ownConstraints)))
            return false;

        schema = effective.Schema;
        if (ownConstraints && ValidationAttributeEmitter.GetAttributes(schema).Any())
            return true;

        foreach (var property in schema.Properties.Values)
        {
            if (directionality.ShouldIncludeProperty(property, SchemaGenerationScope.Request)
                && IsValidated(directionality, property, visited, ownConstraints: true))
                return true;
        }

        foreach (var part in schema.AllOf)
        {
            if (IsValidated(directionality, part, visited, ownConstraints: false))
                return true;
        }

        return schema.Items is { } items && IsValidated(directionality, items, visited, ownConstraints: false);
    }
}