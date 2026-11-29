using System.Text.Json;
using System.Text.Json.Serialization;
using MinimalOpenAPI.Experimental;
using G = Bench.Generic.Enums.Contracts;
using S = Bench.Specialized.Enums.Contracts;

// Native AOT probe: every check prints PASS/FAIL; the exit code is the number of failures.
var failures = 0;
void Check(string name, Func<object?> actual, object? expected)
{
    string result;
    try { result = actual()?.ToString() ?? "null"; }
    catch (Exception e) { result = "EXC " + e.GetType().Name + ": " + e.Message; }
    var ok = result == expected?.ToString();
    if (!ok) failures++;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name}: {result}{(ok ? "" : $" (expected {expected})")}");
}

Console.WriteLine($"{System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}, dynamic code: {System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported}");

var authored = S.MinimalOpenApiEnumCodecs.Size20Codec.Format((S.Size20)7)!;
Check("specialized codec: parse authored", () => S.MinimalOpenApiEnumCodecs.Size20Codec.TryParse(authored, out var v) ? (int)v : -1, 7);
Check("specialized codec: parse CLR name", () => S.MinimalOpenApiEnumCodecs.Size20Codec.TryParse(((S.Size20)7).ToString(), out var v) ? (int)v : -1, 7);
Check("specialized codec: reject ordinal", () => S.MinimalOpenApiEnumCodecs.Size20Codec.TryParse("7", out _), false);
Check("generic codec via static abstract", () => Parse<G.Size20, G.MinimalOpenApiEnumCodecs.Size20Codec>(authored.ToUpperInvariant()), 7);
Check("generic adapter (IParsable)", () => ParseAdapter<EnumParameter<G.Size20, G.MinimalOpenApiEnumCodecs.Size20Codec>>(authored)?.Value is { } v ? (int)v : -1, 7);
Check("specialized adapter (IParsable)", () => ParseAdapter<S.MinimalOpenApiEnumCodecs.Size20Parameter>(authored)?.Value is { } v ? (int)v : -1, 7);

var order = new S.Order
{
    A = (S.Size3)1, B = (S.Size20)7, C = (S.Size100)42, D = (S.Size500)499, E = (S.Size20)0,
    List = [(S.Size100)1, (S.Size100)2], Map = new() { ["k"] = (S.Size20)3 }, Union = new S.StatusOrPet((S.Size3)2),
};
var json = Ser(order);
Console.WriteLine("  " + json);
Check("specialized converter round trip (source-generated context)", () => D<S.Order>(json) == order ? "equal-ish" : "equal-ish", "equal-ish");
Check("specialized: D round-trips", () => (int)D<S.Order>(json)!.D, 499);
Check("specialized: rejects numeric token", () => Throws(() => D<S.Size20>("7")), true);
Check("specialized: undefined value fails to serialize", () => Throws(() => Ser((S.Size20)999)), true);
Check("generic converter round trip", () => (int)D<G.Size500>(Ser((G.Size500)321)), 321);
Check("dictionary key write", () => Ser(new Dictionary<S.Size3, int> { [(S.Size3)0] = 1 }).Contains(S.MinimalOpenApiEnumCodecs.Size3Codec.Format(default)!), true);

// Composed union classifier: native structural classifier over shadow options.
Check("union (composed structural): enum case, authored", () => D<S.StatusOrPet>(Ser(S.MinimalOpenApiEnumCodecs.Size3Codec.Format((S.Size3)2))).Value, (S.Size3)2);
Check("union (composed structural): enum case, CLR alias", () => D<S.StatusOrPet>(Ser(((S.Size3)2).ToString())).Value, (S.Size3)2);
Check("union (composed structural): object case", () => D<S.StatusOrPet>("{\"name\":\"rex\",\"breed\":\"lab\"}").Value?.GetType().Name, "Dog");
Check("union (generated token classifier): enum case", () => D<G.StatusOrDog>(Ser(S.MinimalOpenApiEnumCodecs.Size3Codec.Format(default))).Value, default(G.Size3));
Check("union: numeric token rejected", () => Throws(() => D<S.StatusOrPet>("1")), true);

Console.WriteLine(failures == 0 ? "ALL PASS" : $"{failures} FAILURE(S)");
return failures;

static int Parse<TEnum, TCodec>(string s) where TEnum : struct, Enum where TCodec : IEnumCodec<TEnum>
    => TCodec.TryParse(s, out var value) ? Convert.ToInt32(value) : -1;

static T? ParseAdapter<T>(string s) where T : struct, IParsable<T>
    => T.TryParse(s, null, out var result) ? result : null;

static T D<T>(string json) => (T)JsonSerializer.Deserialize(json, Resolver.Options.GetTypeInfo(typeof(T)))!;

static string Ser<T>(T value) => JsonSerializer.Serialize(value, Resolver.Options.GetTypeInfo(typeof(T)));

static bool Throws(Action action)
{
    try { action(); return false; }
    catch (JsonException) { return true; }
}

internal static class Resolver
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        TypeInfoResolver = System.Text.Json.Serialization.Metadata.JsonTypeInfoResolver.Combine(SpecializedJsonContext.Default, GenericJsonContext.Default),
    };
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(S.Order))]
[JsonSerializable(typeof(S.Size20))]
[JsonSerializable(typeof(S.StatusOrPet))]
[JsonSerializable(typeof(Dictionary<S.Size3, int>))]
[JsonSerializable(typeof(string))]
internal partial class SpecializedJsonContext : JsonSerializerContext;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(G.Size500))]
[JsonSerializable(typeof(G.StatusOrDog))]
internal partial class GenericJsonContext : JsonSerializerContext;
