#if NET10_0_OR_GREATER
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace MinimalOpenAPI.Enums;

/// <summary>Helpers shared by the consumers of generated enum codecs.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class EnumCodec
{
    /// <summary>Parses wire text with <typeparamref name="TCodec"/>; <see langword="null"/> is rejected.</summary>
    public static bool TryParse<TEnum, TCodec>([NotNullWhen(true)] string? value, out TEnum result)
        where TEnum : struct, Enum
        where TCodec : IEnumCodec<TEnum>
    {
        if (value is null)
        {
            result = default;
            return false;
        }

        return TCodec.TryParse(value.AsSpan(), out result);
    }

    /// <summary>
    /// Returns the authored value of <paramref name="value"/>, or throws a <see cref="JsonException"/>
    /// when it is not a defined member: an undefined value has no representation in the contract.
    /// </summary>
    public static string FormatOrThrow<TEnum, TCodec>(TEnum value)
        where TEnum : struct, Enum
        where TCodec : IEnumCodec<TEnum>
        => TCodec.Format(value) ?? ThrowUndefined<TEnum, TCodec>(value);

    [DoesNotReturn]
    private static string ThrowUndefined<TEnum, TCodec>(TEnum value)
        where TEnum : struct, Enum
        where TCodec : IEnumCodec<TEnum>
        => throw new JsonException(
            $"The value {UnderlyingValue(value)} is not a defined member of the '{TCodec.SchemaName}' enum, so it has no OpenAPI representation.");

    // The numeric value for the message, without Enum.ToString (which could print a member name).
    private static string UnderlyingValue<TEnum>(TEnum value)
        where TEnum : struct, Enum
        => Convert.ToDecimal(value, System.Globalization.CultureInfo.InvariantCulture).ToString(System.Globalization.CultureInfo.InvariantCulture);
}
#endif