using System.Text;

using MinimalOpenAPI.Abstractions.Models;

namespace MinimalOpenAPI.Generator.CodeGen;

internal static class EmptyEnumParameterGuardEmitter
{
    public static void EmitConvention(StringBuilder sb, string endpointVariable, OperationBinding binding)
    {
        var parameters = binding.EnumParametersRejectingEmpty().ToList();
        if (parameters.Count == 0)
            return;

        sb.AppendLine();
        sb.AppendLine($"        ((IEndpointConventionBuilder){endpointVariable}).Finally(static endpoint => RejectEmptyEnumParameters(endpoint, static request =>");
        sb.AppendLine("        {");
        foreach (var (parameter, isArray) in parameters)
        {
            var name = CSharpStringLiteral.Quote(parameter.Name);
            var values = parameter.Location == ParameterLocation.Query ? $"request.Query[{name}]" : $"request.Headers[{name}]";
            var condition = isArray
                ? $"global::System.Linq.Enumerable.Any({values}, string.IsNullOrEmpty)"
                : $"{values} is {{ Count: 1 }} && string.IsNullOrEmpty((string?){values})";
            sb.AppendLine($"            if ({condition})");
            sb.AppendLine($"                return {name};");
        }
        sb.AppendLine("            return null;");
        sb.AppendLine("        }));");
    }

    public static void EmitHelper(StringBuilder sb)
    {
        // RDG converts failed parses of explicit empty scalars to null and failed empty array items
        // to default adapters. Check only that case, before binding, so filters never see it as valid input.
        sb.AppendLine();
        sb.AppendLine("    private static void RejectEmptyEnumParameters(EndpointBuilder builder, global::System.Func<HttpRequest, string?> findInvalid)");
        sb.AppendLine("    {");
        sb.AppendLine("        if (builder.RequestDelegate is not { } inner)");
        sb.AppendLine("            return;");
        sb.AppendLine();
        sb.AppendLine("        builder.RequestDelegate = context =>");
        sb.AppendLine("        {");
        sb.AppendLine("            if (findInvalid(context.Request) is not { } name)");
        sb.AppendLine("                return inner(context);");
        sb.AppendLine();
        sb.AppendLine("            var message = $\"An empty value is not valid for the enum parameter '{name}'.\";");
        sb.AppendLine("            if (context.RequestServices.GetService<global::Microsoft.Extensions.Options.IOptions<global::Microsoft.AspNetCore.Routing.RouteHandlerOptions>>()?.Value.ThrowOnBadRequest == true)");
        sb.AppendLine("                throw new BadHttpRequestException(message, StatusCodes.Status400BadRequest);");
        sb.AppendLine();
        sb.AppendLine("            if (context.RequestServices.GetService<global::Microsoft.Extensions.Logging.ILoggerFactory>() is { } factory)");
        sb.AppendLine("                global::Microsoft.Extensions.Logging.LoggerExtensions.LogDebug(factory.CreateLogger(\"MinimalOpenAPI.Binding\"), \"An empty value is not valid for the enum parameter '{ParameterName}'.\", name);");
        sb.AppendLine("            context.Response.StatusCode = StatusCodes.Status400BadRequest;");
        sb.AppendLine("            return global::System.Threading.Tasks.Task.CompletedTask;");
        sb.AppendLine("        };");
        sb.AppendLine("    }");
    }
}