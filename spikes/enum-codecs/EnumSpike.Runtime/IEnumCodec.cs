using System.Diagnostics.CodeAnalysis;

namespace MinimalOpenAPI.Experimental;

/// <summary>
/// Compile-time generated wire codec for one generated enum. Implementations are emitted by the
/// generator from the OpenAPI schema; they contain only hardcoded switches (no reflection, no
/// lookup dictionaries, no Enum.TryParse/ToString fallback).
/// </summary>
/// <remarks>
/// Matching precedence, resolved at generation time:
/// 1. exact authored schema value (ordinal);
/// 2. exact CLR member name (ordinal) unless an authored value already claims that spelling;
/// 3. ordinal-ignore-case match across both sets, only when it identifies a single member;
/// 4. otherwise reject. Numeric ordinals are never accepted (an authored "1" is a value, not an ordinal).
/// </remarks>
public interface IEnumCodec<TEnum> where TEnum : struct, Enum
{
    /// <summary>The OpenAPI schema name, for error messages.</summary>
    static abstract string SchemaName { get; }

    /// <summary>Length in UTF-16 code units of the longest accepted spelling.</summary>
    static abstract int MaxLength { get; }

    /// <summary>Parses a textual wire value.</summary>
    static abstract bool TryParse(ReadOnlySpan<char> value, out TEnum result);

    /// <summary>Returns the exact authored schema value for a defined member; <see langword="null"/> for undefined values.</summary>
    static abstract string? Format(TEnum value);
}

/// <summary>Helpers shared by the codec consumers.</summary>
public static class EnumCodec
{
    public static bool TryParse<TEnum, TCodec>(string? value, out TEnum result)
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

    public static string FormatOrThrow<TEnum, TCodec>(TEnum value)
        where TEnum : struct, Enum
        where TCodec : IEnumCodec<TEnum>
        => TCodec.Format(value) ?? ThrowUndefined<TEnum, TCodec>(value);

    [DoesNotReturn]
    private static string ThrowUndefined<TEnum, TCodec>(TEnum value)
        where TEnum : struct, Enum
        where TCodec : IEnumCodec<TEnum>
        => throw new System.Text.Json.JsonException(
            $"The value '{value}' is not a defined member of '{TCodec.SchemaName}' and has no wire representation.");
}
