using System.Globalization;
using System.Numerics;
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
    /// <summary>
    /// Returns attribute strings for all applicable validation constraints
    /// on <paramref name="schema"/>.
    /// </summary>
    /// <param name="schema">The OpenAPI schema whose constraints are to be emitted.</param>
    /// <param name="indent">Optional indentation prefix prepended to each attribute string.</param>
    public static IEnumerable<string> GetAttributes(OpenApiSchema schema, string indent = "")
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
                yield return $"{indent}[global::System.ComponentModel.DataAnnotations.MinLength({schema.MinLength.Value})]";
            }
            else if (schema.MaxLength.HasValue)
            {
                yield return $"{indent}[global::System.ComponentModel.DataAnnotations.MaxLength({schema.MaxLength.Value})]";
            }

            if (schema.Pattern is not null)
            {
                // An OpenAPI pattern matches anywhere in the value; RegularExpressionAttribute requires the
                // match to span the whole value, so the pattern is surrounded by an unconstrained prefix and suffix.
                yield return $"{indent}[global::System.ComponentModel.DataAnnotations.RegularExpression({EscapeStringLiteral(UnanchoredPattern(schema.Pattern))})]";
            }
        }

        // ── Numeric constraints ───────────────────────────────────────────
        if (type is "integer" or "number")
        {
            var exact = type == "integer" && IsInt64(schema);
            var hasMin = HasNumericBound(schema.Minimum, schema.MinimumLiteral, exact);
            var hasMax = HasNumericBound(schema.Maximum, schema.MaximumLiteral, exact);

            if (hasMin || hasMax)
            {
                if (exact)
                {
                    var min = hasMin ? RoundIntegralBound(schema.MinimumLiteral, schema.Minimum, roundUp: true) : long.MinValue;
                    var max = hasMax ? RoundIntegralBound(schema.MaximumLiteral, schema.Maximum, roundUp: false) : long.MaxValue;
                    if (min > long.MaxValue || max < long.MinValue || min > max)
                    {
                        min = long.MaxValue;
                        max = long.MinValue;
                    }
                    else
                    {
                        min = BigInteger.Max(min, long.MinValue);
                        max = BigInteger.Min(max, long.MaxValue);
                    }
                    yield return $"{indent}[global::MinimalOpenAPI.Int64Range({FormatInt64(min)}, {FormatInt64(max)})]";
                }
                else if (type == "integer" && FitsInt32(schema.Minimum, hasMin) && FitsInt32(schema.Maximum, hasMax))
                {
                    var min = hasMin
                        ? FormatInteger(schema.Minimum!.Value)
                        : "int.MinValue";
                    var max = hasMax
                        ? FormatInteger(schema.Maximum!.Value)
                        : "int.MaxValue";
                    yield return $"{indent}[global::System.ComponentModel.DataAnnotations.Range({min}, {max})]";
                }
                else
                {
                    var min = hasMin ? FormatDouble(schema.Minimum!.Value) : "double.MinValue";
                    var max = hasMax ? FormatDouble(schema.Maximum!.Value) : "double.MaxValue";
                    yield return $"{indent}[global::System.ComponentModel.DataAnnotations.Range({min}, {max})]";
                }
            }
        }

        // ── Array constraints ─────────────────────────────────────────────
        if (type == "array")
        {
            if (schema.MinItems.HasValue)
                yield return $"{indent}[global::System.ComponentModel.DataAnnotations.MinLength({schema.MinItems.Value})]";
            if (schema.MaxItems.HasValue)
                yield return $"{indent}[global::System.ComponentModel.DataAnnotations.MaxLength({schema.MaxItems.Value})]";
        }
    }

    private static bool IsNonStringFormat(string? format) =>
        format?.ToLowerInvariant() is "uuid" or "date" or "date-time";

    private static bool IsInt64(OpenApiSchema schema) =>
        string.Equals(schema.Format, "int64", StringComparison.OrdinalIgnoreCase);

    private static bool FitsInt32(double? bound, bool present) =>
        !present || (bound!.Value >= int.MinValue && bound.Value <= int.MaxValue);

    internal static bool HaveEquivalentIntegralBounds(OpenApiSchema left, OpenApiSchema right) =>
        !string.Equals(left.Type, "integer", StringComparison.OrdinalIgnoreCase) || !IsInt64(left) || !IsInt64(right)
        || (EquivalentBound(left.Minimum, left.MinimumLiteral, right.Minimum, right.MinimumLiteral, roundUp: true)
            && EquivalentBound(left.Maximum, left.MaximumLiteral, right.Maximum, right.MaximumLiteral, roundUp: false));

    private static bool HasNumericBound(double? value, string? literal, bool exact) =>
        (value.HasValue && !double.IsNaN(value.Value) && !double.IsInfinity(value.Value))
        || (exact && IsNumericLiteral(literal));

    private static bool IsNumericLiteral(string? literal) =>
        literal is not null && Regex.IsMatch(literal.Trim(),
            @"\A[+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)(?:[eE][+-]?[0-9]+)?\z", RegexOptions.CultureInvariant);

    private static bool EquivalentBound(double? left, string? leftLiteral, double? right, string? rightLiteral, bool roundUp)
    {
        var hasLeft = HasNumericBound(left, leftLiteral, exact: true);
        var hasRight = HasNumericBound(right, rightLiteral, exact: true);
        return hasLeft == hasRight && (!hasLeft || RoundIntegralBound(leftLiteral, left, roundUp) == RoundIntegralBound(rightLiteral, right, roundUp));
    }

    private static BigInteger RoundIntegralBound(string? literal, double? fallback, bool roundUp)
    {
        // The YAML parser also accepts legacy non-numeric scalar spellings such as grouped numbers.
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
        var digits = significand.Replace(".", "").TrimStart('0');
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

    private static string FormatInt64(BigInteger value) =>
        value == long.MinValue ? "long.MinValue"
        : value == long.MaxValue ? "long.MaxValue"
        : value.ToString(CultureInfo.InvariantCulture) + "L";

    private static string UnanchoredPattern(string pattern) => "(?s:.*?)(?:" + pattern + ")(?s:.*)";

    private static string FormatInteger(double value)
    {
        // Clamp to long range to avoid OverflowException for extreme values.
        if (value <= (double)long.MinValue)
            return "int.MinValue";
        if (value >= (double)long.MaxValue)
            return "int.MaxValue";
        return ((long)value).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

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