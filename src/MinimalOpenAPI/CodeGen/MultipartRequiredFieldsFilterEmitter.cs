using System.Text;

namespace MinimalOpenAPI.Generator.CodeGen;

/// <summary>
/// Emits the check that enforces the OpenAPI <c>required</c> list of a <c>multipart/form-data</c> request
/// body before the handler runs.
/// <para>
/// The check wraps the endpoint's request delegate with an <c>IEndpointConventionBuilder.Finally</c>
/// convention, so it runs before parameter binding, endpoint filters and ASP.NET Core validation (which
/// <c>AddValidation()</c> inserts as the first endpoint filter): a request missing required fields is answered
/// with the same validation problem whether or not the application validates. It wraps whichever delegate
/// was built, so the mapping is still intercepted by the Request Delegate Generator.
/// </para>
/// <para>
/// The form is bound field by field into nullable properties (see <see cref="MultipartFormBinding"/>),
/// so missing fields never fail binding: the check tests the presence of every required field and
/// file (recursing into nested objects, and into optional nested objects only when the form contains any
/// of their fields) and returns a <c>400</c> validation problem listing them. It also rejects empty values
/// of fields whose type has no empty value (numbers, booleans, dates, uuids, and enums without an
/// authored empty member), which the Request Delegate Generator would otherwise bind as missing (scalars)
/// or as default values (array elements) where the runtime binder rejects them: an empty value of a
/// required field reports it as required, and of an optional field as invalid. An empty value of an
/// optional generated enum field still means "no value". Values that cannot be parsed, and forms that
/// cannot be read, are rejected by ASP.NET Core binding itself.
/// </para>
/// </summary>
internal static class MultipartRequiredFieldsFilterEmitter
{
    /// <summary>Name of the generated helper that tests whether a form contains fields of a nested object.</summary>
    public const string HasFieldsWithPrefixHelperName = "HasFormFieldsWithPrefix";

    /// <summary>Name of the generated helper that tests whether a form field has an empty value.</summary>
    public const string HasEmptyValueHelperName = "HasEmptyFormValue";

    /// <summary>Name of the generated helper that wraps a request delegate with a required-field check.</summary>
    public const string RejectMissingFieldsHelperName = "RejectMissingRequiredFormFields";

    public static void Emit(StringBuilder sb, string endpointVariable, MultipartFormBinding form)
    {
        var checks = new StringBuilder();
        AppendChecks(checks, form, form.Root, prefix: string.Empty, indent: "            ");

        if (checks.Length > 0)
        {
            sb.AppendLine();
            sb.AppendLine("        // Enforce the OpenAPI 'required' list of the multipart form, which ASP.NET Core form binding does not,");
            sb.AppendLine("        // before binding, endpoint filters and validation run.");
            sb.AppendLine($"        ((global::Microsoft.AspNetCore.Builder.IEndpointConventionBuilder){endpointVariable}).Finally(static builder => {RejectMissingFieldsHelperName}(builder, static (form, errors) =>");
            sb.AppendLine("        {");
            sb.Append(checks);
            sb.AppendLine("        }));");
        }

        sb.AppendLine();
        sb.AppendLine("        // The Request Delegate Generator answers a form request that failed antiforgery validation with a 500");
        sb.AppendLine("        // (dotnet/aspnetcore#58441); reject it with a 400, as the runtime binder does. Added last, so it runs first.");
        sb.AppendLine($"        ((global::Microsoft.AspNetCore.Builder.IEndpointConventionBuilder){endpointVariable}).Finally({RejectInvalidAntiforgeryHelperName});");
    }

    /// <summary>Name of the generated helper that rejects form requests that failed antiforgery validation.</summary>
    public const string RejectInvalidAntiforgeryHelperName = "RejectInvalidAntiforgeryToken";

    /// <summary>Emits the shared helpers used by the generated filters and binding models.</summary>
    public static void EmitHelpers(StringBuilder sb)
    {
        sb.AppendLine();
        sb.AppendLine("    internal static void " + RejectMissingFieldsHelperName + "(global::Microsoft.AspNetCore.Builder.EndpointBuilder builder, global::System.Action<global::Microsoft.AspNetCore.Http.IFormCollection, global::System.Collections.Generic.Dictionary<string, string[]>> check)");
        sb.AppendLine("    {");
        sb.AppendLine("        if (builder.RequestDelegate is not { } inner)");
        sb.AppendLine("            return;");
        sb.AppendLine();
        sb.AppendLine("        builder.RequestDelegate = async context =>");
        sb.AppendLine("        {");
        sb.AppendLine("            if (context.Request.HasFormContentType)");
        sb.AppendLine("            {");
        sb.AppendLine("                global::Microsoft.AspNetCore.Http.IFormCollection? form = null;");
        sb.AppendLine("                try");
        sb.AppendLine("                {");
        sb.AppendLine("                    form = await context.Request.ReadFormAsync(context.RequestAborted);");
        sb.AppendLine("                }");
        sb.AppendLine("                catch (global::System.Exception) when (!context.RequestAborted.IsCancellationRequested)");
        sb.AppendLine("                {");
        sb.AppendLine("                    // The endpoint answers a form that cannot be read as it does without this check.");
        sb.AppendLine("                }");
        sb.AppendLine();
        sb.AppendLine("                if (form is not null)");
        sb.AppendLine("                {");
        sb.AppendLine("                    var errors = new global::System.Collections.Generic.Dictionary<string, string[]>(global::System.StringComparer.OrdinalIgnoreCase);");
        sb.AppendLine("                    check(form, errors);");
        sb.AppendLine("                    if (errors.Count > 0)");
        sb.AppendLine("                    {");
        sb.AppendLine("                        await global::Microsoft.AspNetCore.Http.TypedResults.ValidationProblem(errors).ExecuteAsync(context);");
        sb.AppendLine("                        return;");
        sb.AppendLine("                    }");
        sb.AppendLine("                }");
        sb.AppendLine("            }");
        sb.AppendLine();
        sb.AppendLine("            await inner(context);");
        sb.AppendLine("        };");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine("    internal static bool " + HasFieldsWithPrefixHelperName + "(global::Microsoft.AspNetCore.Http.IFormCollection form, string prefix)");
        sb.AppendLine("    {");
        sb.AppendLine("        foreach (var key in form.Keys)");
        sb.AppendLine("        {");
        sb.AppendLine("            if (key.StartsWith(prefix, global::System.StringComparison.OrdinalIgnoreCase))");
        sb.AppendLine("                return true;");
        sb.AppendLine("        }");
        sb.AppendLine();
        sb.AppendLine("        foreach (var file in form.Files)");
        sb.AppendLine("        {");
        sb.AppendLine("            if (file.Name.StartsWith(prefix, global::System.StringComparison.OrdinalIgnoreCase))");
        sb.AppendLine("                return true;");
        sb.AppendLine("        }");
        sb.AppendLine();
        sb.AppendLine("        return false;");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine("    internal static bool " + HasEmptyValueHelperName + "(global::Microsoft.AspNetCore.Http.IFormCollection form, string name)");
        sb.AppendLine("    {");
        sb.AppendLine("        if (!form.TryGetValue(name, out var values))");
        sb.AppendLine("            return false;");
        sb.AppendLine();
        sb.AppendLine("        foreach (var value in values)");
        sb.AppendLine("        {");
        sb.AppendLine("            if (string.IsNullOrEmpty(value))");
        sb.AppendLine("                return true;");
        sb.AppendLine("        }");
        sb.AppendLine();
        sb.AppendLine("        return false;");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine("    internal static void " + RejectInvalidAntiforgeryHelperName + "(global::Microsoft.AspNetCore.Builder.EndpointBuilder builder)");
        sb.AppendLine("    {");
        sb.AppendLine("        if (builder.RequestDelegate is not { } inner)");
        sb.AppendLine("            return;");
        sb.AppendLine();
        sb.AppendLine("        builder.RequestDelegate = context =>");
        sb.AppendLine("        {");
        sb.AppendLine("            if (context.Features.Get<global::Microsoft.AspNetCore.Antiforgery.IAntiforgeryValidationFeature>() is not { IsValid: false })");
        sb.AppendLine("                return inner(context);");
        sb.AppendLine();
        sb.AppendLine("            if (context.RequestServices.GetService<global::Microsoft.Extensions.Options.IOptions<global::Microsoft.AspNetCore.Routing.RouteHandlerOptions>>()?.Value.ThrowOnBadRequest == true)");
        sb.AppendLine("                throw new global::Microsoft.AspNetCore.Http.BadHttpRequestException(\"Invalid anti-forgery token found in the request.\", global::Microsoft.AspNetCore.Http.StatusCodes.Status400BadRequest);");
        sb.AppendLine();
        sb.AppendLine("            context.Response.StatusCode = global::Microsoft.AspNetCore.Http.StatusCodes.Status400BadRequest;");
        sb.AppendLine("            return global::System.Threading.Tasks.Task.CompletedTask;");
        sb.AppendLine("        };");
        sb.AppendLine("    }");
        MultipartFormBinding.EmitHelpers(sb);
    }

    private static void AppendChecks(StringBuilder sb, MultipartFormBinding form, MultipartFormRecord record, string prefix, string indent)
    {
        foreach (var field in record.Fields)
        {
            var fieldName = prefix + field.Name;
            var literal = Literal(fieldName);
            var required = $"errors[{literal}] = new[] {{ {Literal($"The {fieldName} field is required.")} }};";

            if (field.NestedRecord is { } nested)
            {
                var nestedChecks = new StringBuilder();
                AppendChecks(nestedChecks, form, form.Record(nested), fieldName + ".", indent + "    ");
                var hasFieldsCall = $"{HasFieldsWithPrefixHelperName}(form, {Literal(fieldName + ".")})";

                if (field.IsRequired)
                {
                    sb.AppendLine($"{indent}if (!{hasFieldsCall})");
                    sb.AppendLine($"{indent}    {required}");
                    if (nestedChecks.Length > 0)
                    {
                        sb.AppendLine($"{indent}else");
                        sb.AppendLine($"{indent}{{");
                        sb.Append(nestedChecks);
                        sb.AppendLine($"{indent}}}");
                    }
                }
                else if (nestedChecks.Length > 0)
                {
                    sb.AppendLine($"{indent}if ({hasFieldsCall})");
                    sb.AppendLine($"{indent}{{");
                    sb.Append(nestedChecks);
                    sb.AppendLine($"{indent}}}");
                }

                continue;
            }

            var leaf = form.LeafOf(record, field);
            var hasEmpty = $"{HasEmptyValueHelperName}(form, {literal})";
            switch (leaf.Kind)
            {
                case MultipartFormBinding.LeafKind.File when field.IsRequired:
                    AppendCheck(sb, indent, $"form.Files.GetFile({literal}) is null", required);
                    break;
                case MultipartFormBinding.LeafKind.FileArray when field.IsRequired:
                    AppendCheck(sb, indent, $"form.Files.GetFiles({literal}).Count == 0", required);
                    break;
                case MultipartFormBinding.LeafKind.String or MultipartFormBinding.LeafKind.StringArray when field.IsRequired:
                    AppendCheck(sb, indent, $"!form.ContainsKey({literal})", required);
                    break;
                case MultipartFormBinding.LeafKind.Scalar or MultipartFormBinding.LeafKind.Enum when field.IsRequired:
                    AppendCheck(sb, indent, leaf.AcceptsEmpty ? $"!form.ContainsKey({literal})" : $"!form.ContainsKey({literal}) || {hasEmpty}", required);
                    break;
                case MultipartFormBinding.LeafKind.Scalar or MultipartFormBinding.LeafKind.ScalarArray or MultipartFormBinding.LeafKind.EnumArray when !leaf.AcceptsEmpty:
                    if (field.IsRequired)
                        AppendCheck(sb, indent, $"!form.ContainsKey({literal})", required);
                    var invalid = $"errors[{literal}] = new[] {{ {Literal($"The value '' is not valid for {fieldName}.")} }};";
                    AppendCheck(sb, indent, hasEmpty, invalid);
                    break;
                case MultipartFormBinding.LeafKind.EnumArray when field.IsRequired:
                    AppendCheck(sb, indent, $"!form.ContainsKey({literal})", required);
                    break;
            }
        }
    }

    private static void AppendCheck(StringBuilder sb, string indent, string condition, string statement)
    {
        sb.AppendLine($"{indent}if ({condition})");
        sb.AppendLine($"{indent}    {statement}");
    }

    private static string Literal(string value)
        => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
}