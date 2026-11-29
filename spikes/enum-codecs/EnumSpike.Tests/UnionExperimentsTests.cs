// Union shapes that MOA rejects today (MOA025), explored with hand-written native C# unions over
// the generated enums and codecs (#141 §6). Generic mode only: the classifiers use IEnumCodec<T>.
#if ENUM_MODE_GENERIC
using System.Text.Json;
using System.Text.Json.Serialization;
using MinimalOpenAPI.Experimental;
using EnumSpike.Tests.Probe.Contracts;
using Codecs = EnumSpike.Tests.Probe.Contracts.MinimalOpenApiEnumCodecs;

namespace EnumSpike.Tests;

public enum MatchTier { None = 0, IgnoreCase = 1, ClrName = 2, Authored = 3 }

public static class CodecMatch
{
    /// <summary>
    /// Prototype only: derives the precedence tier from the codec. A real implementation would have
    /// the generator emit the tier (it is known at generation time) instead of using Enum.ToString.
    /// </summary>
    public static MatchTier Tier<TEnum, TCodec>(string text)
        where TEnum : struct, Enum
        where TCodec : IEnumCodec<TEnum>
    {
        if (!TCodec.TryParse(text, out var value)) return MatchTier.None;
        if (TCodec.Format(value) == text) return MatchTier.Authored;
        return value.ToString() == text ? MatchTier.ClrName : MatchTier.IgnoreCase;
    }
}

/// <summary>oneOf over several enums: the best tier wins; a tie at the best tier is ambiguous.</summary>
public sealed class TwoEnumsClassifier : JsonTypeClassifierFactory<TwoEnums>
{
    public override JsonTypeClassifier CreateJsonClassifier(JsonTypeClassifierContext context, JsonSerializerOptions options)
        => static (ref Utf8JsonReader reader) =>
        {
            if (reader.TokenType != JsonTokenType.String) return null;
            var text = reader.GetString()!;
            var a = CodecMatch.Tier<ShipmentState, Codecs.ShipmentStateCodec>(text);
            var b = CodecMatch.Tier<AliasOverlap, Codecs.AliasOverlapCodec>(text);
            if (a == b) return null; // no match, or ambiguous at the best tier
            return a > b ? typeof(ShipmentState) : typeof(AliasOverlap);
        };
}

[JsonUnion(TypeClassifier = typeof(TwoEnumsClassifier))]
public union TwoEnums(ShipmentState, AliasOverlap);

/// <summary>Enum or free text; the policy is the open question.</summary>
public abstract class EnumOrStringClassifier<TUnion> : JsonTypeClassifierFactory<TUnion>
{
    protected abstract Type? Choose(MatchTier tier);

    public override JsonTypeClassifier CreateJsonClassifier(JsonTypeClassifierContext context, JsonSerializerOptions options)
        => (ref Utf8JsonReader reader) => reader.TokenType == JsonTokenType.String
            ? Choose(CodecMatch.Tier<PetStatus, Codecs.PetStatusCodec>(reader.GetString()!))
            : null;
}

/// <summary>JSON Schema oneOf: every enum value also matches `type: string`, so enum values are ambiguous.</summary>
public sealed class OneOfStrict : EnumOrStringClassifier<EnumOrStringOneOf>
{
    protected override Type? Choose(MatchTier tier) => tier == MatchTier.None ? typeof(string) : null;
}

/// <summary>Prefer the enum only for exact authored values; aliases fall through to the string case.</summary>
public sealed class PreferAuthored : EnumOrStringClassifier<EnumOrStringAuthored>
{
    protected override Type? Choose(MatchTier tier) => tier == MatchTier.Authored ? typeof(PetStatus) : typeof(string);
}

/// <summary>Prefer the enum for every spelling its converter accepts (aliases included).</summary>
public sealed class PreferAnyAlias : EnumOrStringClassifier<EnumOrStringAliases>
{
    protected override Type? Choose(MatchTier tier) => tier != MatchTier.None ? typeof(PetStatus) : typeof(string);
}

[JsonUnion(TypeClassifier = typeof(OneOfStrict))] public union EnumOrStringOneOf(PetStatus, string);
[JsonUnion(TypeClassifier = typeof(PreferAuthored))] public union EnumOrStringAuthored(PetStatus, string);
[JsonUnion(TypeClassifier = typeof(PreferAnyAlias))] public union EnumOrStringAliases(PetStatus, string);

public sealed class EnumOrIntClassifier : JsonTypeClassifierFactory<EnumOrInt>
{
    public override JsonTypeClassifier CreateJsonClassifier(JsonTypeClassifierContext context, JsonSerializerOptions options)
        => static (ref Utf8JsonReader reader) => reader.TokenType switch
        {
            JsonTokenType.String => typeof(PetStatus),
            JsonTokenType.Number => typeof(int),
            _ => null,
        };
}

[JsonUnion(TypeClassifier = typeof(EnumOrIntClassifier))] public union EnumOrInt(PetStatus, int);
[JsonUnion] public union EnumOrIntNative(PetStatus, int);


[TestFixture]
public class UnionExperimentsTests
{
    [Test]
    public void Record_union_experiments()
    {
        var o = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var m = new Matrix();
        string[] texts = ["in-transit", "intransit", "InTransit", "Intransit", "INTRANSIT", "IN-TRANSIT", "delivered", "Delivered", "DELIVERED", "bogus"];
        foreach (var t in texts)
            m.Record("union-exp", "oneOf(ShipmentState, AliasOverlap) tiered", "prototype", t, () => JsonSerializer.Deserialize<TwoEnums>(JsonSerializer.Serialize(t), o));

        foreach (var t in new[] { "available", "Available", "AVAILABLE", "on-hold", "OnHold", "free text" })
        {
            var json = JsonSerializer.Serialize(t);
            m.Record("union-exp", "oneOf(PetStatus, string) JSON-Schema strict", "prototype", t, () => JsonSerializer.Deserialize<EnumOrStringOneOf>(json, o));
            m.Record("union-exp", "(PetStatus, string) prefer enum for authored values", "prototype", t, () => JsonSerializer.Deserialize<EnumOrStringAuthored>(json, o));
            m.Record("union-exp", "(PetStatus, string) prefer enum for all accepted spellings", "prototype", t, () => JsonSerializer.Deserialize<EnumOrStringAliases>(json, o));
        }

        foreach (var json in new[] { "\"on-hold\"", "\"OnHold\"", "1", "42", "true" })
        {
            m.Record("union-exp", "(PetStatus, int) generated token classifier", "prototype", json, () => JsonSerializer.Deserialize<EnumOrInt>(json, o));
            m.Record("union-exp", "(PetStatus, int) native [JsonUnion]", "prototype", json, () => JsonSerializer.Deserialize<EnumOrIntNative>(json, o));
        }

        m.Write("union-experiments");
    }
}
#endif
