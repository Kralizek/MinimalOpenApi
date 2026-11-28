using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MinimalOpenAPI.Samples.TypeReuse.Domain;

/// <summary>
/// A game context: an existing domain type, mapped to the <c>GameContextId</c> string schema.
/// <list type="bullet">
///   <item>ASP.NET Core binds route, query and header values through <see cref="IParsable{TSelf}"/>;
///   unknown values are rejected with 400 before the handler runs.</item>
///   <item>The attribute-registered converter (de)serializes it as the plain string in JSON bodies.</item>
/// </list>
/// </summary>
[JsonConverter(typeof(GameContextJsonConverter))]
public sealed class GameContext : IParsable<GameContext>
{
    public static readonly GameContext Retail = new("retail", "Retail");
    public static readonly GameContext Classic = new("classic", "Classic");

    private GameContext(string id, string displayName)
    {
        Id = id;
        DisplayName = displayName;
    }

    public string Id { get; }

    public string DisplayName { get; }

    public override string ToString() => Id;

    public static GameContext Parse(string s, IFormatProvider? provider)
        => TryParse(s, provider, out var context) ? context : throw new FormatException($"Unknown game context '{s}'.");

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, [MaybeNullWhen(false)] out GameContext result)
    {
        result = s switch
        {
            "retail" => Retail,
            "classic" => Classic,
            _ => null,
        };
        return result is not null;
    }
}

/// <summary>Writes a <see cref="GameContext"/> as its identifier and reads it back.</summary>
public sealed class GameContextJsonConverter : JsonConverter<GameContext>
{
    public override GameContext Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => GameContext.TryParse(reader.GetString(), null, out var context)
            ? context
            : throw new JsonException("Unknown game context.");

    public override void Write(Utf8JsonWriter writer, GameContext value, JsonSerializerOptions options)
        => writer.WriteStringValue(value.Id);
}