using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;

using MinimalOpenAPI.Abstractions.Models;

namespace MinimalOpenAPI.Generator.CodeGen;

/// <summary>
/// Converts OpenAPI constraint keywords (<c>minLength</c>, <c>maxLength</c>,
/// <c>pattern</c>, <c>minimum</c>, <c>maximum</c>, <c>minItems</c>, <c>maxItems</c>)
/// to <c>System.ComponentModel.DataAnnotations</c> attribute strings for use in
/// generated DTO and <c>Parameters</c> record properties, and the multipart binding models.
/// </summary>
/// <remarks>
/// ASP.NET Core Minimal APIs do not run <c>DataAnnotations</c> validation
/// automatically. The generated attributes provide OpenAPI endpoint metadata
/// and IDE-level hints; runtime enforcement requires the application to opt in
/// with <c>builder.Services.AddValidation()</c> (.NET 10+).
/// </remarks>
internal static class ValidationAttributeEmitter
{
    public static void MarkValidatableType(StringBuilder sb)
    {
        // ASP0029: experimental in .NET 10. ASP0037: these generated models are emitted before validation generation.
        sb.AppendLine("#pragma warning disable ASP0029, ASP0037");
        sb.AppendLine("#if NET10_0_OR_GREATER");
        sb.AppendLine("        [global::Microsoft.Extensions.Validation.ValidatableType]");
        sb.AppendLine("#endif");
    }

    public static void RestoreValidatableTypeWarnings(StringBuilder sb)
        => sb.AppendLine("#pragma warning restore ASP0029, ASP0037");

    public static IEnumerable<string> GetParameterAttributes(
        OpenApiParameter parameter, SchemaReferenceResolver? references, string clrType, string indent)
        => GetPropertyAttributes(parameter.Schema, references, clrType, indent,
            allowEmptyCollection: !parameter.Required && parameter.Location is ParameterLocation.Query or ParameterLocation.Header);

    public static IEnumerable<string> GetPropertyAttributes(
        OpenApiSchema schema, SchemaReferenceResolver? references, string clrType, string indent = "", bool allowEmptyCollection = false)
    {
        if (references is not null)
        {
            var effective = references.Resolve(schema);
            if (!effective.IsResolved || effective.Mapping is not null)
                return [];

            schema = effective.Schema;
        }

        return GetAttributes(schema, indent, SupportsCollectionLength(clrType), allowEmptyCollection, allowNull: clrType.EndsWith("?", StringComparison.Ordinal));
    }

    private static bool SupportsCollectionLength(string clrType)
    {
        var type = clrType.TrimEnd('?');
        return type.EndsWith("[]", StringComparison.Ordinal)
            || type == "global::System.Collections.Generic.IReadOnlyList<global::Microsoft.AspNetCore.Http.IFormFile>";
    }

    /// <summary>
    /// Returns attribute strings for all applicable validation constraints
    /// on <paramref name="schema"/>.
    /// </summary>
    /// <param name="schema">The OpenAPI schema whose constraints are to be emitted.</param>
    /// <param name="indent">Optional indentation prefix prepended to each attribute string.</param>
    /// <param name="allowNull">
    /// Whether the generated member is nullable: an omitted optional value binds <see langword="null"/>, which a
    /// <c>const</c> constraint must accept.
    /// </param>
    public static IEnumerable<string> GetAttributes(OpenApiSchema schema, string indent = "", bool supportsCollectionLength = true, bool allowEmptyCollection = false, bool allowNull = true)
    {
        var type = schema.Type?.ToLowerInvariant();

        // ── String constraints ────────────────────────────────────────────
        // Only where the property is a CLR string: uuid and date formats bind Guid and date types, and enums
        // bind generated enums, to which length attributes cannot be applied and whose text is not the wire text.
        if (type == "string" && schema.Enum is null && !IsNonStringFormat(schema.Format))
        {
            var format = schema.Format?.ToLowerInvariant();

            if (format == "email")
            {
                yield return $"{indent}[global::System.ComponentModel.DataAnnotations.EmailAddress]";
            }
            else if (format == "uri")
            {
                yield return $"{indent}[global::System.ComponentModel.DataAnnotations.Url]";
            }

            if (schema.MinLength.HasValue && schema.MaxLength.HasValue)
            {
                yield return $"{indent}[global::System.ComponentModel.DataAnnotations.StringLength({schema.MaxLength.Value}, MinimumLength = {schema.MinLength.Value})]";
            }
            else if (schema.MinLength.HasValue)
            {
                yield return $"{indent}[global::System.ComponentModel.DataAnnotations.StringLength(int.MaxValue, MinimumLength = {schema.MinLength.Value})]";
            }
            else if (schema.MaxLength.HasValue)
            {
                yield return $"{indent}[global::System.ComponentModel.DataAnnotations.StringLength({schema.MaxLength.Value})]";
            }

            if (schema.Pattern is not null)
            {
                // An OpenAPI pattern matches anywhere in the value; RegularExpressionAttribute requires the
                // match to span the whole value, so the pattern is surrounded by an unconstrained prefix and suffix.
                yield return $"{indent}[global::System.ComponentModel.DataAnnotations.RegularExpression({EscapeStringLiteral(UnanchoredPattern(schema.Pattern))})]";
            }
        }

        // ── Numeric constraints ───────────────────────────────────────────
        // Not for enums: a numeric schema with `enum` generates a C# enum whose wire values are the authored
        // values, not the CLR ordinals a range attribute would compare; the enum already restricts the value.
        if (type == "integer" && schema.Enum is null)
        {
            if (GetIntegralRange(schema) is { } range)
            {
                var (min, max) = range;
                if (min > max)
                {
                    // No value of the CLR type satisfies the authored bounds; supplied values are always rejected.
                    yield return $"{indent}[global::MinimalOpenAPI.Int64Range(long.MaxValue, long.MinValue)]";
                }
                else if (IsInt64(schema))
                {
                    yield return $"{indent}[global::MinimalOpenAPI.Int64Range({FormatInt64(min)}, {FormatInt64(max)})]";
                }
                else
                {
                    // The built-in Range(int, int) compares integers directly and is trimming-safe.
                    yield return $"{indent}[global::System.ComponentModel.DataAnnotations.Range({FormatInt32(min)}, {FormatInt32(max)})]";
                }
            }
        }
        else if (type == "number" && schema.Enum is null)
        {
            var min = FiniteBound(schema.Minimum);
            var max = FiniteBound(schema.Maximum);

            if (min.HasValue || max.HasValue)
            {
                var minExpression = min.HasValue ? FormatDouble(min.Value) : "double.MinValue";
                var maxExpression = max.HasValue ? FormatDouble(max.Value) : "double.MaxValue";
                yield return $"{indent}[global::System.ComponentModel.DataAnnotations.Range({minExpression}, {maxExpression})]";
            }
        }

        // ── Array constraints ─────────────────────────────────────────────
        if (type == "array" && supportsCollectionLength)
        {
            if (schema.MinItems.HasValue || schema.MaxItems.HasValue)
                yield return $"{indent}[global::MinimalOpenAPI.CollectionLength({schema.MinItems?.ToString(CultureInfo.InvariantCulture) ?? "0"}, {schema.MaxItems?.ToString(CultureInfo.InvariantCulture) ?? "int.MaxValue"}{(allowEmptyCollection && schema.MinItems > 0 ? ", AllowEmpty = true" : "")})]";
        }

        // ── const ─────────────────────────────────────────────────────────
        if (GetConstLiteral(schema) is { } constant)
            yield return $"{indent}[global::System.ComponentModel.DataAnnotations.AllowedValues({constant}{(allowNull ? ", null" : "")})]";
    }

    /// <summary>
    /// The C# literal of a scalar <c>const</c> whose authored JSON type matches the schema and whose generated CLR
    /// type is <c>string</c>, <c>int</c>, <c>long</c>, <c>float</c>, <c>double</c> or <c>bool</c>, boxed as that type
    /// so <c>AllowedValuesAttribute</c> compares it with <see cref="object.Equals(object)"/>; otherwise
    /// <see langword="null"/>. Enums (their CLR values are not the wire values), <c>uuid</c>, date and binary strings
    /// are not covered.
    /// </summary>
    internal static string? GetConstLiteral(OpenApiSchema schema)
    {
        if (schema.Const is not { } value || schema.Enum is not null)
            return null;

        var format = schema.Format?.ToLowerInvariant();
        switch (schema.Type?.ToLowerInvariant())
        {
            case "string" when schema.ConstKind == SchemaDefaultKind.String && !IsNonStringFormat(format) && format != "binary":
                return CSharpStringLiteral.Quote(value);
            case "boolean" when schema.ConstKind == SchemaDefaultKind.Boolean:
                return value.ToLowerInvariant() == "true" ? "true" : "false";
            case "integer" when schema.ConstKind == SchemaDefaultKind.Number:
                if (!decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var integer)
                    || integer != decimal.Truncate(integer))
                    return null;
                if (format == "int64")
                    return integer is >= long.MinValue and <= long.MaxValue ? ((long)integer).ToString(CultureInfo.InvariantCulture) + "L" : null;
                return integer is >= int.MinValue and <= int.MaxValue ? ((int)integer).ToString(CultureInfo.InvariantCulture) : null;
            case "number" when schema.ConstKind == SchemaDefaultKind.Number:
                if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                    || double.IsNaN(number) || double.IsInfinity(number))
                    return null;
                if (format == "float")
                {
                    var single = (float)number;
                    return float.IsInfinity(single) ? null : single.ToString("R", CultureInfo.InvariantCulture) + "f";
                }
                return number.ToString("R", CultureInfo.InvariantCulture) + "d";
            default:
                return null;
        }
    }

    internal static string? CheckScalarDefault(OpenApiSchema schema, string value)
    {
        switch (schema.Type?.ToLowerInvariant())
        {
            case "string" when !IsNonStringFormat(schema.Format):
                if (value.Length < schema.MinLength)
                    return "the default does not satisfy minLength";
                if (value.Length > schema.MaxLength)
                    return "the default does not satisfy maxLength";
                // Match the string formats enforced by the generated DataAnnotations.
                var format = schema.Format?.ToLowerInvariant();
                if (format == "email")
                {
                    var at = value.IndexOf('@');
                    if (at <= 0 || at == value.Length - 1 || at != value.LastIndexOf('@')
                        || value.IndexOfAny(['\r', '\n']) >= 0)
                        return "the default does not satisfy the email format";
                }
                if (format == "uri" && !value.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                    && !value.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                    && !value.StartsWith("ftp://", StringComparison.OrdinalIgnoreCase))
                    return "the default does not satisfy the uri format enforced by UrlAttribute";
                if (schema.Pattern is { } pattern)
                {
                    try
                    {
                        if (!Regex.IsMatch(value, pattern, RegexOptions.None, TimeSpan.FromSeconds(2)))
                            return "the default does not match pattern";
                    }
                    catch (ArgumentException)
                    {
                        return "pattern is not a valid .NET regular expression";
                    }
                    catch (RegexMatchTimeoutException)
                    {
                        return "checking the default against pattern timed out";
                    }
                }
                break;
            case "integer" when GetIntegralRange(schema) is { } range:
                var integer = long.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture);
                if (integer < range.Min)
                    return "the default does not satisfy minimum";
                if (integer > range.Max)
                    return "the default does not satisfy maximum";
                break;
            case "number":
                var number = double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
                if (string.Equals(schema.Format, "float", StringComparison.OrdinalIgnoreCase))
                    number = (float)number;
                if (number < FiniteBound(schema.Minimum))
                    return "the default does not satisfy minimum";
                if (number > FiniteBound(schema.Maximum))
                    return "the default does not satisfy maximum";
                break;
        }
        return null;
    }

    private static double? FiniteBound(double? value)
        => value is { } bound && !double.IsNaN(bound) && !double.IsInfinity(bound) ? bound : null;

    private static (BigInteger Min, BigInteger Max)? GetIntegralRange(OpenApiSchema schema)
    {
        var hasMin = HasNumericBound(schema.Minimum, schema.MinimumLiteral);
        var hasMax = HasNumericBound(schema.Maximum, schema.MaximumLiteral);
        if (!hasMin && !hasMax)
            return null;

        var int64 = IsInt64(schema);
        BigInteger clrMin = int64 ? long.MinValue : int.MinValue;
        BigInteger clrMax = int64 ? long.MaxValue : int.MaxValue;
        // Round inward exactly and intersect the authored range with the generated CLR type's range.
        var min = hasMin ? BigInteger.Max(RoundIntegralBound(schema.MinimumLiteral, schema.Minimum, roundUp: true), clrMin) : clrMin;
        var max = hasMax ? BigInteger.Min(RoundIntegralBound(schema.MaximumLiteral, schema.Maximum, roundUp: false), clrMax) : clrMax;
        return (min, max);
    }

    private static bool IsNonStringFormat(string? format) =>
        format?.ToLowerInvariant() is "uuid" or "date" or "date-time";

    private static bool IsInt64(OpenApiSchema schema) =>
        string.Equals(schema.Format, "int64", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Compare authored numeric bounds exactly. Integer schemas compare the integral bounds they permit.
    /// </summary>
    internal static bool HaveEquivalentNumericBounds(OpenApiSchema left, OpenApiSchema right)
    {
        var type = left.Type?.ToLowerInvariant();
        if (type is not ("integer" or "number"))
            return left.Minimum == right.Minimum && left.Maximum == right.Maximum;

        var isInteger = type == "integer";
        return EquivalentBound(left.Minimum, left.MinimumLiteral, right.Minimum, right.MinimumLiteral, isInteger ? true : null)
            && EquivalentBound(left.Maximum, left.MaximumLiteral, right.Maximum, right.MaximumLiteral, isInteger ? false : null);
    }

    private static bool HasNumericBound(double? value, string? literal) =>
        (value.HasValue && !double.IsNaN(value.Value) && !double.IsInfinity(value.Value))
        || IsNumericLiteral(literal);

    private static bool IsNumericLiteral(string? literal) =>
        literal is not null && Regex.IsMatch(literal.Trim(),
            @"\A[+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)(?:[eE][+-]?[0-9]+)?\z", RegexOptions.CultureInvariant);

    private static bool EquivalentBound(double? left, string? leftLiteral, double? right, string? rightLiteral, bool? roundUp)
    {
        var hasLeft = HasNumericBound(left, leftLiteral);
        var hasRight = HasNumericBound(right, rightLiteral);
        return hasLeft == hasRight && (!hasLeft || ExactBound(leftLiteral, left, roundUp) == ExactBound(rightLiteral, right, roundUp));
    }

    /// <summary>
    /// The exact bound a numeric literal permits (rounded inward when requested), as a canonical string:
    /// sign, significant digits without trailing zeros, and the base-ten exponent. Unlike
    /// <see cref="RoundIntegralBound"/>, which saturates outside the Int64 range for the emitted CLR attribute, it
    /// distinguishes every value (<c>100000000000000000000</c> and <c>100000000000000000001</c>), without
    /// materializing large powers of ten for huge exponents.
    /// </summary>
    private static string ExactBound(string? literal, double? fallback, bool? roundUp)
    {
        var (negative, digits, scale) = ReadNumericBound(literal, fallback);
        if (digits.Length == 0)
            return "0";

        string integerDigits;
        BigInteger zeros;
        if (scale <= 0 || roundUp is null)
        {
            integerDigits = digits;
            zeros = -scale;
        }
        else
        {
            // Drop the fractional digits (at most the literal's length), rounding inward when any is non-zero.
            var integerCount = (BigInteger)digits.Length - scale;
            var kept = integerCount <= 0 ? "" : digits.Substring(0, (int)integerCount);
            var integer = kept.Length == 0 ? BigInteger.Zero : BigInteger.Parse(kept, CultureInfo.InvariantCulture);
            if (digits.Substring(kept.Length).Any(static digit => digit != '0') && roundUp.Value != negative)
                integer++;
            if (integer.IsZero)
                return "0";
            integerDigits = integer.ToString(CultureInfo.InvariantCulture);
            zeros = BigInteger.Zero;
        }

        var significant = integerDigits.TrimEnd('0');
        zeros += integerDigits.Length - significant.Length;
        return (negative ? "-" : "+") + significant + "e" + zeros.ToString(CultureInfo.InvariantCulture);
    }

    private static BigInteger RoundIntegralBound(string? literal, double? fallback, bool roundUp)
    {
        var (negative, digits, scale) = ReadNumericBound(literal, fallback);
        if (digits.Length == 0)
            return BigInteger.Zero;

        var integerDigits = digits.Length - scale;
        // Only the position relative to the Int64 limits matters outside nineteen decimal digits.
        if (integerDigits > 19)
            return negative ? (BigInteger)long.MinValue - 1 : (BigInteger)long.MaxValue + 1;

        var integer = integerDigits <= 0 ? BigInteger.Zero
            : BigInteger.Parse(digits.Substring(0, Math.Min((int)integerDigits, digits.Length)), CultureInfo.InvariantCulture);
        if (scale < 0)
            integer *= BigInteger.Pow(10, (int)-scale);
        var fractional = scale > 0 && (integerDigits <= 0 || digits.Substring((int)integerDigits).Any(static digit => digit != '0'));
        if (fractional && roundUp != negative)
            integer++;
        return negative ? -integer : integer;
    }

    private static (bool Negative, string Digits, BigInteger Scale) ReadNumericBound(string? literal, double? fallback)
    {
        // The YAML parser also accepts legacy scalar spellings such as grouped numbers.
        var text = literal is not null && IsNumericLiteral(literal)
            ? literal.Trim() : fallback!.Value.ToString("R", CultureInfo.InvariantCulture);
        var exponentOffset = text.IndexOfAny(['e', 'E']);
        var exponent = exponentOffset < 0 ? BigInteger.Zero
            : BigInteger.Parse(text.Substring(exponentOffset + 1), CultureInfo.InvariantCulture);
        var significand = exponentOffset < 0 ? text : text.Substring(0, exponentOffset);
        var negative = significand.StartsWith("-", StringComparison.Ordinal);
        significand = significand.TrimStart('+', '-');
        var decimalOffset = significand.IndexOf('.');
        var scale = (decimalOffset < 0 ? 0 : significand.Length - decimalOffset - 1) - exponent;
        return (negative, significand.Replace(".", "").TrimStart('0'), scale);
    }

    private static string FormatInt64(BigInteger value) =>
        value == long.MinValue ? "long.MinValue"
        : value == long.MaxValue ? "long.MaxValue"
        : value.ToString(CultureInfo.InvariantCulture) + "L";

    private static string UnanchoredPattern(string pattern) => "(?s:.*?)(?:" + pattern + ")(?s:.*)";

    private static string FormatInt32(BigInteger value) =>
        value == int.MinValue ? "int.MinValue"
        : value == int.MaxValue ? "int.MaxValue"
        : value.ToString(CultureInfo.InvariantCulture);

    private static string FormatDouble(double value)
    {
        // Emit whole-number doubles with a '.0' suffix so the compiler resolves
        // the Range(double, double) overload unambiguously.
        if (value == Math.Floor(value)
            && value > (double)long.MinValue
            && value < (double)long.MaxValue)
        {
            return ((long)value).ToString(System.Globalization.CultureInfo.InvariantCulture) + ".0";
        }

        return value.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string EscapeStringLiteral(string pattern)
    {
        // Use a verbatim string literal when the pattern contains no double-quote
        // characters, to preserve back-slashes (common in regex patterns).
        if (!pattern.Contains('"'))
            return $"@\"{pattern}\"";

        // Fall back to a regular string literal with explicit escaping.
        return "\"" + pattern.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }
}