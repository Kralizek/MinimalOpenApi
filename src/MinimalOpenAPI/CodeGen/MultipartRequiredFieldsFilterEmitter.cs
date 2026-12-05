using System.Text;

namespace MinimalOpenAPI.Generator.CodeGen;

/// <summary>
/// Emits the endpoint filter that enforces the OpenAPI <c>required</c> list of a
/// <c>multipart/form-data</c> request body before the handler runs.
/// <para>
/// The form is bound field by field into nullable properties (see <see cref="MultipartFormBinding"/>),
/// so missing fields never fail binding: the filter checks the presence of every required field and
/// file (recursing into nested objects, and into optional nested objects only when the form contains any
/// of their fields) and returns a <c>400</c> validation problem listing them. It also rejects empty values
/// of fields whose type has no empty value (numbers, booleans, dates, uuids, and enums without an
/// authored empty member), which the Request Delegate Generator would otherwise bind as missing (scalars)
/// or as default values (array elements) where the runtime binder rejects them: an empty value of a
/// required field reports it as required, and of an optional field as invalid. An empty value of an
/// optional generated enum field still means "no value". Values that cannot be parsed are rejected by
/// ASP.NET Core binding itself.
/// </para>
/// </summary>
internal static class MultipartRequiredFieldsFilterEmitter
{
    /// <summary>Name of the generated helper that tests whether a form contains fields of a nested object.</summary>
    public const string HasFieldsWithPrefixHelperName = "HasFormFieldsWithPrefix";

    /// <summary>Name of the generated helper that tests whether a form field has an empty value.</summary>
    public const string HasEmptyValueHelperName = "HasEmptyFormValue";

    /// <summary>
    /// Emits the filter of <paramref name="form"/>; with <paramref name="runtimeCondition"/>, the filter of the complex
    /// <paramref name="runtimeForm"/> binding when the condition holds, and of <paramref name="form"/> otherwise.
    /// </summary>
    public static void Emit(StringBuilder sb, string endpointVariable, MultipartFormBinding form, string formType,
        MultipartFormBinding? runtimeForm = null, string? runtimeFormType = null, string? runtimeCondition = null)
    {
        sb.AppendLine();
        sb.AppendLine("        // Enforce the OpenAPI 'required' list of the multipart form; ASP.NET Core form binding does not.");
        if (runtimeCondition is null)
        {
            EmitFilter(sb, endpointVariable, form, formType);
        }
        else
        {
            sb.AppendLine($"        if ({runtimeCondition})");
            EmitFilter(sb, endpointVariable, runtimeForm!, runtimeFormType!);
            sb.AppendLine("        else");
            EmitFilter(sb, endpointVariable, form, formType);
        }

        sb.AppendLine();
        sb.AppendLine("        // The Request Delegate Generator answers a form request that failed antiforgery validation with a 500");
        sb.AppendLine("        // (dotnet/aspnetcore#58441); reject it with a 400, as the runtime binder does.");
        sb.AppendLine($"        ((global::Microsoft.AspNetCore.Builder.IEndpointConventionBuilder){endpointVariable}).Finally({RejectInvalidAntiforgeryHelperName});");
    }

    private static void EmitFilter(StringBuilder sb, string endpointVariable, MultipartFormBinding form, string formType)
    {
        var checks = new StringBuilder();
        AppendChecks(checks, form, form.Root, prefix: string.Empty, access: "bound?.", indent: "            ");

        sb.AppendLine($"        global::Microsoft.AspNetCore.Http.EndpointFilterExtensions.AddEndpointFilter({endpointVariable}, static async (context, next) =>");
        sb.AppendLine("        {");
        sb.AppendLine("            if (!context.HttpContext.Request.HasFormContentType)");
        sb.AppendLine("                return await next(context);");
        sb.AppendLine();
        sb.AppendLine("            var form = await context.HttpContext.Request.ReadFormAsync(context.HttpContext.RequestAborted);");
        if (form.HasRequiredComplexField)
        {
            // Mapped objects are bound by the framework's complex form mapper, which creates them only when
            // one of their members binds: their presence is the bound value, not the posted keys.
            sb.AppendLine($"            {formType}? bound = null;");
            sb.AppendLine("            foreach (var argument in context.Arguments)");
            sb.AppendLine("            {");
            sb.AppendLine($"                if (argument is {formType} candidate)");
            sb.AppendLine("                {");
            sb.AppendLine("                    bound = candidate;");
            sb.AppendLine("                    break;");
            sb.AppendLine("                }");
            sb.AppendLine("            }");
            sb.AppendLine();
        }
        sb.AppendLine("            var errors = new global::System.Collections.Generic.Dictionary<string, string[]>(global::System.StringComparer.OrdinalIgnoreCase);");
        sb.Append(checks);
        sb.AppendLine();
        sb.AppendLine("            if (errors.Count > 0)");
        sb.AppendLine("                return global::Microsoft.AspNetCore.Http.TypedResults.ValidationProblem(errors);");
        sb.AppendLine();
        sb.AppendLine("            return await next(context);");
        sb.AppendLine("        });");
    }

    /// <summary>Name of the generated helper that rejects form requests that failed antiforgery validation.</summary>
    public const string RejectInvalidAntiforgeryHelperName = "RejectInvalidAntiforgeryToken";

    /// <summary>Emits the shared helpers used by the generated filters and binding models.</summary>
    public static void EmitHelpers(StringBuilder sb)
    {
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

    private static void AppendChecks(StringBuilder sb, MultipartFormBinding form, MultipartFormRecord record, string prefix, string access, string indent)
    {
        foreach (var field in record.Fields)
        {
            var fieldName = prefix + field.Name;
            var literal = Literal(fieldName);
            var required = $"errors[{literal}] = new[] {{ {Literal($"The {fieldName} field is required.")} }};";

            if (field.NestedRecord is { } nested)
            {
                var nestedChecks = new StringBuilder();
                AppendChecks(nestedChecks, form, form.Record(nested), fieldName + ".", access + field.CSharpName + "?.", indent + "    ");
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

            if (form.NodeAt(fieldName) is { } node)
            {
                // A mapped component bound field by field is present when one of its fields is. Its schema's required
                // properties are then enforced as wire fields, like those of a generated record; the consumer type's
                // own validation (AddValidation()) is separate.
                if (field.IsRequired)
                    AppendCheck(sb, indent, "!" + form.Presence(node, "form"), required);
                AppendNodeChecks(sb, form, node, indent);
                continue;
            }

            var leaf = form.LeafAt(fieldName);
            AppendLeafChecks(sb, leaf, field, fieldName, literal, required, access, indent);
        }
    }

    // The fields of a mapped component, checked when the form contains it: required properties (recursing into
    // nested mapped components that are present), and values the binder would misread (empty and repeated values).
    private static void AppendNodeChecks(StringBuilder sb, MultipartFormBinding form, MappedNode node, string indent)
    {
        if (node.Items is { } items)
        {
            AppendLeafChecks(sb, items, items.Field with { IsRequired = false }, node.Path, Literal(node.Path), string.Empty, string.Empty, indent);
            return;
        }

        var inner = indent + "    ";
        var checks = new StringBuilder();
        foreach (var member in node.Members)
        {
            var path = node.Path + "." + member.Name;
            var literal = Literal(path);
            var required = $"errors[{literal}] = new[] {{ {Literal($"The {path} field is required.")} }};";
            if (form.NodeAt(path) is { } nested)
            {
                if (member.IsRequired)
                    AppendCheck(checks, inner, "!" + form.Presence(nested, "form"), required);
                AppendNodeChecks(checks, form, nested, inner);
            }
            else
            {
                AppendLeafChecks(checks, form.LeafAt(path), member, path, literal, required, string.Empty, inner);
            }
        }

        if (checks.Length == 0)
            return;
        sb.AppendLine($"{indent}if ({form.Presence(node, "form")})");
        sb.AppendLine($"{indent}{{");
        sb.Append(checks);
        sb.AppendLine($"{indent}}}");
    }

    private static void AppendLeafChecks(StringBuilder sb, MultipartFormBinding.Leaf leaf, MultipartFormField field, string fieldName, string literal, string required, string access, string indent)
    {
        {
            var hasEmpty = $"{HasEmptyValueHelperName}(form, {literal})";
            switch (leaf.Kind)
            {
                case MultipartFormBinding.LeafKind.Complex when field.IsRequired:
                    AppendCheck(sb, indent, $"{access}{field.CSharpName} is null", required);
                    break;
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

            // ASP.NET Core joins repeated values of a single-valued field with commas before parsing them, so
            // "1" and "2" would bind a number as 12; only strings accept repeated values (joined, as by a
            // handwritten endpoint).
            if (leaf.Kind is MultipartFormBinding.LeafKind.Scalar or MultipartFormBinding.LeafKind.Enum)
                AppendCheck(sb, indent, $"form[{literal}].Count > 1", $"errors[{literal}] = new[] {{ {Literal($"The {fieldName} field accepts a single value.")} }};");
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