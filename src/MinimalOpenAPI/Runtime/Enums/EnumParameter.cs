#if NET10_0_OR_GREATER
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;

namespace MinimalOpenAPI.Enums;

/// <summary>
/// Binds a generated enum from route, query, header or form text with the enum's generated codec.
/// </summary>
/// <remarks>
/// Minimal APIs parse enums with <see cref="Enum.TryParse{TEnum}(string?, out TEnum)"/>, which reads
/// C# member names and numbers but not the values the OpenAPI document declares. The generated
/// endpoint mapping therefore binds this adapter, so that binding and its failures (400 responses,
/// <see cref="Microsoft.AspNetCore.Http.BadHttpRequestException"/>) stay with the framework, and
/// passes <see cref="Value"/> to the handler. Handlers never see the adapter, but endpoint filters
/// and endpoint metadata do.
/// </remarks>
/// <typeparam name="TEnum">The generated enum.</typeparam>
/// <typeparam name="TCodec">The enum's generated codec.</typeparam>
[EditorBrowsable(EditorBrowsableState.Never)]
public readonly struct EnumParameter<TEnum, TCodec> : IParsable<EnumParameter<TEnum, TCodec>>, IHandlerArgument<TEnum>
    where TEnum : struct, Enum
    where TCodec : IEnumCodec<TEnum>
{
    /// <summary>Creates an adapter for <paramref name="value"/>.</summary>
    public EnumParameter(TEnum value) => Value = value;

    /// <summary>The bound member.</summary>
    public TEnum Value { get; }

    /// <summary>Returns <see cref="Value"/>.</summary>
    public TEnum ToHandlerArgument() => Value;

    /// <summary>
    /// Returns the bound member. The conversion is lossless; it also applies, lifted, from a nullable
    /// adapter to a nullable enum. Runtime casts and pattern matching do not use it: use
    /// <see cref="Value"/> or <see cref="IHandlerArgument{T}"/> there.
    /// </summary>
    public static implicit operator TEnum(EnumParameter<TEnum, TCodec> parameter) => parameter.Value;

    /// <summary>Parses wire text with the enum's codec.</summary>
    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out EnumParameter<TEnum, TCodec> result)
    {
        if (EnumCodec.TryParse<TEnum, TCodec>(s, out var value))
        {
            result = new EnumParameter<TEnum, TCodec>(value);
            return true;
        }

        result = default;
        return false;
    }

    /// <summary>Parses wire text with the enum's codec.</summary>
    /// <exception cref="FormatException"><paramref name="s"/> is not a value of the enum.</exception>
    public static EnumParameter<TEnum, TCodec> Parse(string s, IFormatProvider? provider)
        => TryParse(s, provider, out var result)
            ? result
            : throw new FormatException($"The text is not a value of the '{TCodec.SchemaName}' enum.");

    /// <summary>Returns the authored value of <see cref="Value"/>, or an empty string when it is not a defined member.</summary>
    public override string ToString() => TCodec.Format(Value) ?? string.Empty;
}

/// <summary>
/// Binds an optional generated enum form field, where an empty field means "no value" as it did
/// for the enum itself: like <see cref="EnumParameter{TEnum, TCodec}"/>, except that empty text
/// that is not an authored value of the enum binds to <see langword="null"/> instead of failing.
/// </summary>
/// <typeparam name="TEnum">The generated enum.</typeparam>
/// <typeparam name="TCodec">The enum's generated codec.</typeparam>
[EditorBrowsable(EditorBrowsableState.Never)]
public readonly struct OptionalEnumParameter<TEnum, TCodec> : IParsable<OptionalEnumParameter<TEnum, TCodec>>, IHandlerArgument<TEnum?>
    where TEnum : struct, Enum
    where TCodec : IEnumCodec<TEnum>
{
    /// <summary>Creates an adapter for <paramref name="value"/>.</summary>
    public OptionalEnumParameter(TEnum? value) => Value = value;

    /// <summary>The bound member, or <see langword="null"/> for an empty field (and for the default adapter).</summary>
    public TEnum? Value { get; }

    /// <summary>Returns <see cref="Value"/>.</summary>
    public TEnum? ToHandlerArgument() => Value;

    /// <summary>
    /// Returns the bound member, or <see langword="null"/> when the field was empty or missing (the
    /// default adapter has no value). Runtime casts and pattern matching do not use it: use
    /// <see cref="Value"/> or <see cref="IHandlerArgument{T}"/> there.
    /// </summary>
    public static implicit operator TEnum?(OptionalEnumParameter<TEnum, TCodec> parameter) => parameter.Value;

    /// <summary>Parses wire text with the enum's codec; empty text that the codec rejects has no value.</summary>
    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out OptionalEnumParameter<TEnum, TCodec> result)
    {
        if (EnumCodec.TryParse<TEnum, TCodec>(s, out var value))
        {
            result = new OptionalEnumParameter<TEnum, TCodec>(value);
            return true;
        }

        result = default;
        return s is { Length: 0 };
    }

    /// <summary>Parses wire text with the enum's codec.</summary>
    /// <exception cref="FormatException"><paramref name="s"/> is not empty and not a value of the enum.</exception>
    public static OptionalEnumParameter<TEnum, TCodec> Parse(string s, IFormatProvider? provider)
        => TryParse(s, provider, out var result)
            ? result
            : throw new FormatException($"The text is not a value of the '{TCodec.SchemaName}' enum.");

    /// <summary>Returns the authored value of <see cref="Value"/>, or an empty string when there is none.</summary>
    public override string ToString() => Value is { } value ? TCodec.Format(value) ?? string.Empty : string.Empty;
}

/// <summary>Projections from enum binding adapters to the enum values handlers receive.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class EnumParameter
{
    /// <summary>Returns the bound members of <paramref name="values"/>, preserving <see langword="null"/>.</summary>
    [return: NotNullIfNotNull(nameof(values))]
    public static TEnum[]? Unwrap<TEnum, TCodec>(EnumParameter<TEnum, TCodec>[]? values)
        where TEnum : struct, Enum
        where TCodec : IEnumCodec<TEnum>
    {
        if (values is null)
            return null;

        var result = new TEnum[values.Length];
        for (var i = 0; i < values.Length; i++)
            result[i] = values[i].Value;
        return result;
    }
}
#endif