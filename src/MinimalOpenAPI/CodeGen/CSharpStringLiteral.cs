using System.Text;

namespace MinimalOpenAPI.Generator.CodeGen;

/// <summary>Formats arbitrary text as C# string literals and single-line comments.</summary>
internal static class CSharpStringLiteral
{
    /// <summary>Returns <paramref name="value"/> as a quoted regular C# string literal.</summary>
    public static string Quote(string value) => "\"" + Escape(value) + "\"";

    /// <summary>
    /// Escapes <paramref name="value"/> for a regular C# string literal or a <c>//</c> comment:
    /// quotes, backslashes, control characters, line terminators (including U+2028 and U+2029) and
    /// lone surrogates are written as escape sequences; other characters are kept as they are.
    /// </summary>
    public static string Escape(string value)
    {
        var sb = new StringBuilder(value.Length + 4);
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case '"': sb.Append("\\\""); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                case '\0': sb.Append("\\0"); break;
                default:
                    if (char.IsControl(c) || c == (char)0x2028 || c == (char)0x2029 || IsLoneSurrogate(value, i))
                        sb.Append("\\u").Append(((int)c).ToString("x4", System.Globalization.CultureInfo.InvariantCulture));
                    else
                        sb.Append(c);
                    break;
            }
        }

        return sb.ToString();
    }

    /// <summary>Whether <paramref name="value"/> is well-formed UTF-16 (no lone surrogates), so it has a UTF-8 form.</summary>
    public static bool IsWellFormedUtf16(string value)
    {
        for (var i = 0; i < value.Length; i++)
        {
            if (IsLoneSurrogate(value, i))
                return false;
        }

        return true;
    }

    private static bool IsLoneSurrogate(string value, int index)
    {
        var c = value[index];
        if (char.IsHighSurrogate(c))
            return index + 1 >= value.Length || !char.IsLowSurrogate(value[index + 1]);
        if (char.IsLowSurrogate(c))
            return index == 0 || !char.IsHighSurrogate(value[index - 1]);
        return false;
    }
}