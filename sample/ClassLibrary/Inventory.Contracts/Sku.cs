using System;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Inventory;

/// <summary>
/// A stock-keeping unit: letters only. Mapped to the <c>Sku</c> schema with
/// <c>&lt;MinimalOpenApiType&gt;</c>, so generated contracts and handlers use it instead of a string.
/// ASP.NET Core parses route values through <see cref="IParsable{TSelf}"/> (rejecting invalid ones with
/// 400 before the handler runs), and the converter keeps the wire representation a plain string.
/// </summary>
[JsonConverter(typeof(SkuJsonConverter))]
public readonly record struct Sku : IParsable<Sku>
{
    private Sku(string value) => Value = value;

    public string Value { get; }

    public override string ToString() => Value;

    public static Sku Parse(string s, IFormatProvider? provider)
        => TryParse(s, provider, out var sku) ? sku : throw new FormatException($"'{s}' is not a valid SKU.");

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out Sku result)
    {
        result = default;
        if (string.IsNullOrEmpty(s))
            return false;
        foreach (var c in s)
        {
            if (!char.IsAsciiLetter(c))
                return false;
        }

        result = new Sku(s);
        return true;
    }
}

/// <summary>Reads and writes a <see cref="Sku"/> as its string value.</summary>
public sealed class SkuJsonConverter : JsonConverter<Sku>
{
    public override Sku Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => Sku.TryParse(reader.GetString(), null, out var sku) ? sku : throw new JsonException("Invalid SKU.");

    public override void Write(Utf8JsonWriter writer, Sku value, JsonSerializerOptions options)
        => writer.WriteStringValue(value.Value);
}