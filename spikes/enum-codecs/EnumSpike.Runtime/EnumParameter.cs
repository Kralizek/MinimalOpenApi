using System.Diagnostics.CodeAnalysis;

namespace MinimalOpenAPI.Experimental;

/// <summary>
/// Intermediate binding adapter for route, query, header and form values. Minimal APIs and form
/// binding discover <see cref="IParsable{TSelf}"/> / the static TryParse pattern, so binding and
/// failure handling (400, required/optional) stay framework-owned. The generated mapping unwraps
/// <see cref="Value"/> before invoking the handler; the adapter never appears in handler signatures.
/// </summary>
public readonly struct EnumParameter<TEnum, TCodec> : IParsable<EnumParameter<TEnum, TCodec>>
    where TEnum : struct, Enum
    where TCodec : IEnumCodec<TEnum>
{
    public EnumParameter(TEnum value) => Value = value;

    public TEnum Value { get; }

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out EnumParameter<TEnum, TCodec> result)
    {
        if (s is not null && TCodec.TryParse(s.AsSpan(), out var value))
        {
            result = new EnumParameter<TEnum, TCodec>(value);
            return true;
        }

        result = default;
        return false;
    }

    public static EnumParameter<TEnum, TCodec> Parse(string s, IFormatProvider? provider)
        => TryParse(s, provider, out var result)
            ? result
            : throw new FormatException($"'{s}' is not a valid '{TCodec.SchemaName}' value.");

    public override string ToString() => TCodec.Format(Value) ?? Value.ToString();
}

/// <summary>Projection helpers used by generated mapping code (no LINQ, no boxing).</summary>
public static class EnumParameter
{
    public static TEnum[]? Unwrap<TEnum, TCodec>(EnumParameter<TEnum, TCodec>[]? values)
        where TEnum : struct, Enum
        where TCodec : IEnumCodec<TEnum>
    {
        if (values is null) return null;
        var result = new TEnum[values.Length];
        for (var i = 0; i < values.Length; i++)
            result[i] = values[i].Value;
        return result;
    }

    public static TEnum? Unwrap<TEnum, TCodec>(EnumParameter<TEnum, TCodec>? value)
        where TEnum : struct, Enum
        where TCodec : IEnumCodec<TEnum>
        => value?.Value;
}
