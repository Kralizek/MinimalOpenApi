#if NET10_0_OR_GREATER
using System.Buffers;
using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MinimalOpenAPI.Enums;

/// <summary>
/// The JSON converter of MinimalOpenAPI-generated enums. It reads JSON strings (and dictionary keys)
/// with the enum's generated codec and writes the exact authored OpenAPI value.
/// </summary>
/// <remarks>
/// JSON numbers are rejected, as are values the codec does not accept. Writing a value that is not
/// a defined member throws a <see cref="JsonException"/>. Values are written as UTF-8 text, so the
/// writer escapes them with its configured encoder. Naming policies do not apply: the contract
/// defines the values.
/// </remarks>
/// <typeparam name="TEnum">The generated enum.</typeparam>
/// <typeparam name="TCodec">The enum's generated codec.</typeparam>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class CodecEnumJsonConverter<TEnum, TCodec> : JsonConverter<TEnum>
    where TEnum : struct, Enum
    where TCodec : IEnumCodec<TEnum>
{
    // Longer values (which no realistic enum declares) are decoded into a pooled buffer.
    private const int MaxStackChars = 256;

    /// <inheritdoc />
    public override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException($"The '{TCodec.SchemaName}' enum is read from a JSON string.");

        return ReadText(ref reader, "value");
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options)
    {
        var utf8 = TCodec.FormatUtf8(value);
        if (!utf8.IsEmpty)
            writer.WriteStringValue(utf8);
        else
            writer.WriteStringValue(EnumCodec.FormatOrThrow<TEnum, TCodec>(value));
    }

    /// <inheritdoc />
    public override TEnum ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => ReadText(ref reader, "property name");

    /// <inheritdoc />
    public override void WriteAsPropertyName(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options)
    {
        var utf8 = TCodec.FormatUtf8(value);
        if (!utf8.IsEmpty)
            writer.WritePropertyName(utf8);
        else
            writer.WritePropertyName(EnumCodec.FormatOrThrow<TEnum, TCodec>(value));
    }

    private static TEnum ReadText(ref Utf8JsonReader reader, string what)
    {
        var length = reader.HasValueSequence ? reader.ValueSequence.Length : reader.ValueSpan.Length;
        if (length > int.MaxValue / sizeof(char))
            throw Invalid(what);

        // The unescaped text has at most as many UTF-16 code units as the raw token has bytes.
        char[]? rented = null;
        var buffer = length <= MaxStackChars
            ? stackalloc char[(int)length]
            : (rented = ArrayPool<char>.Shared.Rent((int)length));
        try
        {
            var written = reader.CopyString(buffer);
            if (TCodec.TryParse(buffer[..written], out var result))
                return result;
        }
        finally
        {
            if (rented is not null)
                ArrayPool<char>.Shared.Return(rented);
        }

        throw Invalid(what);
    }

    private static JsonException Invalid(string what)
        => new($"The JSON {what} is not a value of the '{TCodec.SchemaName}' enum.");
}
#endif