using System.Text.Json;
using System.Text.Json.Serialization;

namespace MinimalOpenAPI.Experimental;

/// <summary>
/// Reusable JSON converter delegating to a generated codec through static abstract members.
/// Reads only JSON strings (and property names); writes the exact authored schema value.
/// </summary>
public sealed class CodecEnumJsonConverter<TEnum, TCodec> : JsonConverter<TEnum>
    where TEnum : struct, Enum
    where TCodec : IEnumCodec<TEnum>
{
    public override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException($"Expected a JSON string for '{TCodec.SchemaName}'.");
        return ReadCore(ref reader);
    }

    public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options)
        => writer.WriteStringValue(EnumCodec.FormatOrThrow<TEnum, TCodec>(value));

    public override TEnum ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => ReadCore(ref reader);

    public override void WriteAsPropertyName(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options)
        => writer.WritePropertyName(EnumCodec.FormatOrThrow<TEnum, TCodec>(value));

    private static TEnum ReadCore(ref Utf8JsonReader reader)
    {
        if (JsonEnumText.TryRead<TEnum, TCodec>(ref reader, out var result))
            return result;
        throw new JsonException($"The JSON value is not a valid '{TCodec.SchemaName}' value.");
    }
}

/// <summary>Allocation-free transcoding of a JSON string token into the codec's char-based parser.</summary>
public static class JsonEnumText
{
    // Escaped JSON uses at most 6 bytes per UTF-16 code unit (\uXXXX).
    private const int MaxBytesPerChar = 6;

    public static bool TryRead<TEnum, TCodec>(ref Utf8JsonReader reader, out TEnum result)
        where TEnum : struct, Enum
        where TCodec : IEnumCodec<TEnum>
    {
        var byteLength = reader.HasValueSequence ? reader.ValueSequence.Length : reader.ValueSpan.Length;
        if (byteLength > (long)TCodec.MaxLength * MaxBytesPerChar)
        {
            // Longer than any accepted spelling could be, even fully escaped.
            result = default;
            return false;
        }

        // The unescaped value never has more UTF-16 code units than the raw token has bytes.
        Span<char> buffer = byteLength <= 256 ? stackalloc char[(int)byteLength] : new char[(int)byteLength];
        var written = reader.CopyString(buffer);
        return TCodec.TryParse(buffer[..written], out result);
    }
}
