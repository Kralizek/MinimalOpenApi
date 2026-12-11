#if NET10_0_OR_GREATER
using System.Buffers;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MinimalOpenAPI.Enums;

/// <summary>
/// The JSON converter of MinimalOpenAPI-generated enums. It reads JSON strings (and dictionary keys)
/// with the enum's generated codec and writes the exact authored OpenAPI value.
/// </summary>
/// <remarks>
/// JSON numbers are rejected, as are values the codec does not accept. Read failures throw a
/// <see cref="JsonException"/> without a message, so System.Text.Json fills in its standard message
/// with the type and the JSON path, line and position (as for its own enum converter); ASP.NET Core
/// logs that message for a rejected request body. Writing a value that is not
/// a defined member throws a <see cref="JsonException"/>. Values are escaped with the writer's encoder:
/// pre-encoded once with the options' encoder (as System.Text.Json's own enum converter does) when the
/// writer uses it, and written as UTF-8 text for the writer to escape otherwise. Naming policies do
/// not apply: the contract defines the values.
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

    // The authored values escaped with the encoder of the options this converter last wrote with.
    private EncodedValues? _encoded;

    /// <inheritdoc />
    public override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
            throw Invalid();

        return ReadText(ref reader);
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options)
    {
        if (TryGetEncoded(writer, value, options, out var encoded))
        {
            writer.WriteStringValue(encoded);
            return;
        }

        var utf8 = TCodec.FormatUtf8(value);
        if (!utf8.IsEmpty)
            writer.WriteStringValue(utf8);
        else
            writer.WriteStringValue(EnumCodec.FormatOrThrow<TEnum, TCodec>(value));
    }

    /// <inheritdoc />
    public override TEnum ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => ReadText(ref reader);

    /// <inheritdoc />
    public override void WriteAsPropertyName(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options)
    {
        if (TryGetEncoded(writer, value, options, out var encoded))
        {
            writer.WritePropertyName(encoded);
            return;
        }

        var utf8 = TCodec.FormatUtf8(value);
        if (!utf8.IsEmpty)
            writer.WritePropertyName(utf8);
        else
            writer.WritePropertyName(EnumCodec.FormatOrThrow<TEnum, TCodec>(value));
    }

    private static TEnum ReadText(ref Utf8JsonReader reader)
    {
        var length = reader.HasValueSequence ? reader.ValueSequence.Length : reader.ValueSpan.Length;
        if (length > int.MaxValue / sizeof(char))
            throw Invalid();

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

        throw Invalid();
    }

    /// <summary>
    /// The authored value of <paramref name="value"/> escaped in advance, like System.Text.Json's own
    /// enum converter does, when the writer uses the options' encoder (always the case when the
    /// serializer creates the writer). A caller-supplied writer with another encoder, an undefined value
    /// or a value without a UTF-16 representation takes the regular path, where the writer escapes.
    /// </summary>
    private bool TryGetEncoded(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options, out JsonEncodedText text)
    {
        // Generated enums are int-based with the members 0..n-1.
        if (Unsafe.SizeOf<TEnum>() == sizeof(int) && ReferenceEquals(writer.Options.Encoder, options.Encoder))
        {
            var encoded = _encoded;
            if (encoded is null || !ReferenceEquals(encoded.Encoder, options.Encoder))
                _encoded = encoded = EncodedValues.Create(options.Encoder);

            var index = Unsafe.As<TEnum, int>(ref value);
            if ((uint)index < (uint)encoded.Values.Length)
            {
                text = encoded.Values[index];
                return true;
            }
        }

        text = default;
        return false;
    }

    private sealed class EncodedValues
    {
        private EncodedValues(JavaScriptEncoder? encoder, JsonEncodedText[] values)
        {
            Encoder = encoder;
            Values = values;
        }

        public JavaScriptEncoder? Encoder { get; }

        public JsonEncodedText[] Values { get; }

        public static EncodedValues Create(JavaScriptEncoder? encoder)
        {
            var values = new List<JsonEncodedText>();
            for (var i = 0; ; i++)
            {
                var member = Unsafe.As<int, TEnum>(ref i);
                if (TCodec.Format(member) is not { } authored || !TryEncode(authored, encoder, out var text))
                    break;
                values.Add(text);
            }

            return new EncodedValues(encoder, [.. values]);
        }

        private static bool TryEncode(string authored, JavaScriptEncoder? encoder, out JsonEncodedText text)
        {
            try
            {
                text = JsonEncodedText.Encode(authored, encoder);
                return true;
            }
            catch (ArgumentException)
            {
                // Not valid UTF-16 (a lone surrogate): left to the writer.
                text = default;
                return false;
            }
        }
    }

    // No message: System.Text.Json only appends the path to messages it writes itself (#197).
    private static JsonException Invalid() => new();
}
#endif