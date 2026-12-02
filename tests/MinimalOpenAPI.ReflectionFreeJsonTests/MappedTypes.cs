using System.Text.Json.Serialization;

namespace ReflectionFree;

/// <summary>A consumer-owned struct mapped to the <c>Money</c> schema; it has its own converter.</summary>
[JsonConverter(typeof(MoneyConverter))]
public readonly record struct Money(decimal Amount);

/// <summary>Writes <see cref="Money"/> as <c>{"amount":…}</c>, as the schema describes.</summary>
public sealed class MoneyConverter : JsonConverter<Money>
{
    public override Money Read(ref System.Text.Json.Utf8JsonReader reader, Type typeToConvert, System.Text.Json.JsonSerializerOptions options)
    {
        decimal amount = 0;
        while (reader.Read() && reader.TokenType != System.Text.Json.JsonTokenType.EndObject)
        {
            if (reader.TokenType == System.Text.Json.JsonTokenType.PropertyName && reader.ValueTextEquals("amount"))
            {
                reader.Read();
                amount = reader.GetDecimal();
            }
        }

        return new Money(amount);
    }

    public override void Write(System.Text.Json.Utf8JsonWriter writer, Money value, System.Text.Json.JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteNumber("amount", value.Amount);
        writer.WriteEndObject();
    }
}

/// <summary>A consumer-owned class mapped to the <c>Tag</c> schema.</summary>
public sealed class Tag
{
    [JsonPropertyName("name")]
    public string? Name { get; init; }
}