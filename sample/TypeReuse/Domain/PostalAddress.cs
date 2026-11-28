using System.Text.Json;
using System.Text.Json.Serialization;

namespace MinimalOpenAPI.Samples.TypeReuse.Domain;

/// <summary>
/// An existing contract, mapped to the <c>Address</c> schema (<c>{ street, city }</c>). Its own shape
/// differs; <see cref="PostalAddressJsonConverter"/>, registered for the whole application in
/// <c>Program</c>, keeps the authored wire format.
/// </summary>
public sealed record PostalAddress(string Line1, string Town);

/// <summary>Reads and writes a <see cref="PostalAddress"/> as <c>{ "street": ..., "city": ... }</c>.</summary>
public sealed class PostalAddressJsonConverter : JsonConverter<PostalAddress>
{
    public override PostalAddress Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var root = document.RootElement;
        return root.TryGetProperty("street", out var street) && street.GetString() is { } line1
            && root.TryGetProperty("city", out var city) && city.GetString() is { } town
            ? new PostalAddress(line1, town)
            : throw new JsonException("An address needs a street and a city.");
    }

    public override void Write(Utf8JsonWriter writer, PostalAddress value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("street", value.Line1);
        writer.WriteString("city", value.Town);
        writer.WriteEndObject();
    }
}