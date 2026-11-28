using System.Text.Json.Serialization;

namespace MinimalOpenAPI.Samples.TypeReuse.Domain;

/// <summary>
/// An existing enum, mapped to the <c>Region</c> enum schema. Its member names differ from the wire
/// values (<c>eu</c>, <c>us</c>), which <see cref="JsonStringEnumMemberNameAttribute"/> provides in JSON
/// bodies. Route, query and header values are bound by ASP.NET Core with a case-sensitive member-name
/// parse instead, so this sample uses <see cref="Realm"/> only in bodies; for a parameter whose wire
/// values differ from the member names, map the schema to a type with <c>TryParse</c>, as
/// <see cref="GameContext"/> does.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<Realm>))]
public enum Realm
{
    [JsonStringEnumMemberName("eu")] Europe,
    [JsonStringEnumMemberName("us")] Americas,
}