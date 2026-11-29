using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using EnumSpike.Tests.Probe.Contracts;

namespace EnumSpike.Tests;

/// <summary>
/// Executable JSON matrix (#141 §5–§6, §8) through the host's own JsonSerializerOptions (web
/// defaults), plus HTTP round-trips and consumer-customised serializer configurations.
/// </summary>
[TestFixture]
public class JsonMatrixTests
{
    private static readonly string[] ShipmentTokens =
    [
        "\"in-transit\"", "\"In-Transit\"", "\"IN-TRANSIT\"", "\"InTransit\"", "\"intransit\"", "\"INTRANSIT\"",
        "\"delivered\"", "\"Delivered\"", "\"DELIVERED\"", "\"in\\u002Dtransit\"", "\"\\u0064elivered\"",
        "0", "1", "42", "-1", "1.5", "\"0\"", "\"1\"", "\"42\"", "\" delivered\"", "\"delivered \"",
        "\"InTransit, Delivered\"", "\"\"", "true", "null", "{}", "[]",
    ];

    private static string[] Strings(params string[] values) => values.Select(v => JsonSerializer.Serialize(v)).ToArray();

    public static void RecordReads(Matrix m, JsonSerializerOptions o, string strategy)
    {
        foreach (var t in ShipmentTokens)
        {
            m.Record("json-read", "top-level", strategy, t, () => JsonSerializer.Deserialize<ShipmentState>(t, o));
            m.Record("json-read", "top-level nullable", strategy, t, () => JsonSerializer.Deserialize<ShipmentState?>(t, o));
            m.Record("json-read", "property", strategy, t, () => JsonSerializer.Deserialize<Holder>($"{{\"state\":{t}}}", o)!.State);
            m.Record("json-read", "array item", strategy, t, () => JsonSerializer.Deserialize<Holder>($"{{\"list\":[{t}]}}", o)!.List);
            m.Record("json-read", "nested array item", strategy, t, () => JsonSerializer.Deserialize<Holder>($"{{\"nested\":[[{t}]]}}", o)!.Nested);
            m.Record("json-read", "dictionary value", strategy, t, () => JsonSerializer.Deserialize<Holder>($"{{\"map\":{{\"k\":{t}}}}}", o)!.Map);
            if (t.StartsWith('"'))
                m.Record("json-read", "dictionary key (consumer Dictionary<ShipmentState,int>)", strategy, t, () => JsonSerializer.Deserialize<Dictionary<ShipmentState, int>>($"{{{t}:1}}", o));
        }

        foreach (var t in Strings("eu", "EU", "Eu", "us-east", "US-EAST", "UsEast", "useast", "1"))
            m.Record("json-read", "inline property enum (HolderRegion)", strategy, t, () => JsonSerializer.Deserialize<Holder>($"{{\"region\":{t}}}", o)!.Region);
        foreach (var t in Strings("small", "extra-large", "ExtraLarge", "EXTRA-LARGE"))
            m.Record("json-read", "inline array item enum", strategy, t, () => JsonSerializer.Deserialize<Holder>($"{{\"inlineItems\":[{t}]}}", o)!.InlineItems);
        foreach (var t in Strings(HttpMatrixTests.NumericInputs).Append("1").Append("0"))
            m.Record("json-read", "NumericCode", strategy, t, () => JsonSerializer.Deserialize<Holder>($"{{\"numeric\":{t}}}", o)!.Numeric);
        foreach (var t in Strings(HttpMatrixTests.ShadowInputs))
            m.Record("json-read", "CaseShadow", strategy, t, () => JsonSerializer.Deserialize<Holder>($"{{\"shadow\":{t}}}", o)!.Shadow);
        foreach (var t in Strings("in-transit", "intransit", "InTransit", "Intransit", "INTRANSIT", "IN-TRANSIT", "inTransit"))
            m.Record("json-read", "AliasOverlap", strategy, t, () => JsonSerializer.Deserialize<Holder>($"{{\"overlap\":{t}}}", o)!.Overlap);
        foreach (var t in Strings(HttpMatrixTests.EmptyInputs))
            m.Record("json-read", "EmptyValue", strategy, t, () => JsonSerializer.Deserialize<Holder>($"{{\"empty\":{t}}}", o)!.Empty);
        foreach (var t in Strings(HttpMatrixTests.AccentedInputs).Append("\"caf\\u00e9\""))
            m.Record("json-read", "Accented", strategy, t, () => JsonSerializer.Deserialize<Holder>($"{{\"accented\":{t}}}", o)!.Accented);

        var statusTokens = Strings("available", "Available", "AVAILABLE", "on-hold", "OnHold", "ON-HOLD", "onhold", "bogus").Concat(["1", "42"]).ToArray();
        foreach (var t in statusTokens)
            m.Record("json-read", "union-read enum as property (PetStatus)", strategy, t, () => JsonSerializer.Deserialize<Holder>($"{{\"status\":{t}}}", o)!.Status);
        foreach (var t in Strings("on", "On", "ON", "off").Append("0"))
            m.Record("json-read", "mapped enum (Switch)", strategy, t, () => JsonSerializer.Deserialize<Holder>($"{{\"switch\":{t}}}", o)!.Switch);

        // Unions.
        var dog = "{\"name\":\"rex\",\"breed\":\"lab\"}";
        var cat = "{\"name\":\"tom\",\"lives\":9}";
        var both = "{\"name\":\"x\",\"breed\":\"lab\",\"lives\":9}";
        var neither = "{\"name\":\"x\"}";
        foreach (var t in statusTokens.Concat([dog, cat, both, neither, "true", "null", "[]"]))
        {
            m.Record("json-read", "union oneOf(PetStatus, Dog, Cat) structural", strategy, t, () => JsonSerializer.Deserialize<StatusOrPet>(t, o));
            m.Record("json-read", "union oneOf(PetStatus, Dog) token", strategy, t, () => JsonSerializer.Deserialize<Holder>($"{{\"statusOrDog\":{t}}}", o)!.StatusOrDog);
            m.Record("json-read", "union anyOf(PetStatus, bool)", strategy, t, () => JsonSerializer.Deserialize<Holder>($"{{\"statusOrFlag\":{t}}}", o)!.StatusOrFlag);
        }

        foreach (var t in Strings("on", "On", "off").Concat(["0", dog]))
            m.Record("json-read", "union oneOf(mapped Switch, Dog)", strategy, t, () => JsonSerializer.Deserialize<Holder>($"{{\"switchOrDog\":{t}}}", o)!.SwitchOrDog);

        foreach (var kind in Strings("created", "Created", "CREATED", "deleted", "Deleted", "bogus").Append("1"))
            m.Record("json-read", "discriminated union (kind)", strategy, kind, () => JsonSerializer.Deserialize<Event>($"{{\"kind\":{kind},\"id\":1}}", o));
    }

    public static void RecordWrites(Matrix m, JsonSerializerOptions o, string strategy)
    {
        foreach (var value in new[] { ShipmentState.InTransit, ShipmentState.Delivered, (ShipmentState)42, (ShipmentState)(-1), (ShipmentState)3 })
        {
            var label = Enum.IsDefined(value) ? value.ToString() : $"(ShipmentState){(int)value}";
            m.Record("json-write", "top-level", strategy, label, () => JsonSerializer.Serialize(value, o));
            m.Record("json-write", "property", strategy, label, () => JsonSerializer.Serialize(new Holder { State = value }, o));
            m.Record("json-write", "array item", strategy, label, () => JsonSerializer.Serialize(new Holder { List = [value] }, o));
            m.Record("json-write", "dictionary value", strategy, label, () => JsonSerializer.Serialize(new Holder { Map = new() { ["k"] = value } }, o));
            m.Record("json-write", "dictionary key (consumer Dictionary<ShipmentState,int>)", strategy, label, () => JsonSerializer.Serialize(new Dictionary<ShipmentState, int> { [value] = 1 }, o));
        }

        m.Record("json-write", "top-level nullable", strategy, "null", () => JsonSerializer.Serialize<ShipmentState?>(null, o));
        foreach (var v in Enum.GetValues<HolderRegion>())
            m.Record("json-write", "inline property enum (HolderRegion)", strategy, v.ToString(), () => JsonSerializer.Serialize(new Holder { Region = v }, o));
        foreach (var v in Enum.GetValues<NumericCode>())
            m.Record("json-write", "NumericCode", strategy, v.ToString(), () => JsonSerializer.Serialize(v, o));
        foreach (var v in Enum.GetValues<CaseShadow>())
            m.Record("json-write", "CaseShadow", strategy, v.ToString(), () => JsonSerializer.Serialize(v, o));
        foreach (var v in Enum.GetValues<EmptyValue>())
            m.Record("json-write", "EmptyValue", strategy, v.ToString(), () => JsonSerializer.Serialize(v, o));
        foreach (var v in Enum.GetValues<Accented>())
            m.Record("json-write", "Accented", strategy, v.ToString(), () => JsonSerializer.Serialize(v, o));
        foreach (var v in Enum.GetValues<PetStatus>())
        {
            m.Record("json-write", "union-read enum (PetStatus)", strategy, v.ToString(), () => JsonSerializer.Serialize(v, o));
            m.Record("json-write", "union oneOf(PetStatus, Dog, Cat)", strategy, v.ToString(), () => JsonSerializer.Serialize(new StatusOrPet(v), o));
        }

        m.Record("json-write", "union oneOf(PetStatus, Dog, Cat)", strategy, "(PetStatus)7", () => JsonSerializer.Serialize(new StatusOrPet((PetStatus)7), o));
        m.Record("json-write", "mapped enum (Switch)", strategy, "On", () => JsonSerializer.Serialize(Switch.On, o));
        m.Record("json-write", "discriminated union", strategy, "Created", () => JsonSerializer.Serialize(new Event(new Created { Kind = CreatedKind.Created, Id = 1 }), o));
    }

    [Test]
    public async Task Record_json_matrix()
    {
        var m = new Matrix();
        await using (var host = await ProbeHost.StartAsync())
        {
            RecordReads(m, host.JsonOptions, "host-options");
            RecordWrites(m, host.JsonOptions, "host-options");

            // Through HTTP: request body read + response write by the generated endpoint.
            foreach (var body in new[] { "{\"state\":\"in-transit\"}", "{\"state\":\"InTransit\"}", "{\"state\":1}", "{\"region\":\"us-east\"}", "{\"map\":{\"k\":\"delivered\"}}" })
            {
                using var response = await host.Client.PostAsync("/json/holder", new StringContent(body, Encoding.UTF8, "application/json"));
                m.Add("http-json", "POST /json/holder", "moa", body, (int)response.StatusCode + " " + await response.Content.ReadAsStringAsync());
            }

            foreach (var body in new[] { "\"OnHold\"", "\"on-hold\"", "1", "{\"name\":\"rex\",\"breed\":\"lab\"}" })
            {
                using var response = await host.Client.PostAsync("/union/status-or-pet", new StringContent(body, Encoding.UTF8, "application/json"));
                m.Add("http-json", "POST /union/status-or-pet", "moa", body, (int)response.StatusCode + " " + await response.Content.ReadAsStringAsync());
            }
        }

        // Consumer-provided serializer configuration.
        var variants = new (string Name, Action<Microsoft.AspNetCore.Http.Json.JsonOptions> Configure)[]
        {
            ("consumer: Converters.Add(JsonStringEnumConverter())", o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter())),
            ("consumer: Converters.Add(JsonStringEnumConverter(KebabCaseLower))", o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.KebabCaseLower))),
            ("consumer: Converters.Add(JsonStringEnumConverter(allowIntegerValues:false))", o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(null, false))),
            ("consumer: PropertyNameCaseInsensitive=false, strict numbers", o => { o.SerializerOptions.PropertyNameCaseInsensitive = false; o.SerializerOptions.NumberHandling = JsonNumberHandling.Strict; }),
        };
        foreach (var (name, configure) in variants)
        {
            await using var host = await ProbeHost.StartAsync(b => b.Services.ConfigureHttpJsonOptions(configure));
            var o = host.JsonOptions;
            foreach (var t in Strings("in-transit", "InTransit", "intransit").Append("1"))
                m.Record("json-read", "property", name, t, () => JsonSerializer.Deserialize<Holder>($"{{\"state\":{t}}}", o)!.State);
            foreach (var t in Strings("on-hold", "OnHold").Append("1"))
            {
                m.Record("json-read", "union-read enum as property (PetStatus)", name, t, () => JsonSerializer.Deserialize<Holder>($"{{\"status\":{t}}}", o)!.Status);
                m.Record("json-read", "union oneOf(PetStatus, Dog, Cat) structural", name, t, () => JsonSerializer.Deserialize<StatusOrPet>(t, o));
                m.Record("json-read", "union oneOf(PetStatus, Dog) token", name, t, () => JsonSerializer.Deserialize<Holder>($"{{\"statusOrDog\":{t}}}", o)!.StatusOrDog);
            }

            m.Record("json-write", "property", name, "InTransit", () => JsonSerializer.Serialize(new Holder { State = ShipmentState.InTransit }, o));
            m.Record("json-write", "union-read enum (PetStatus)", name, "OnHold", () => JsonSerializer.Serialize(PetStatus.OnHold, o));
            m.Record("json-write", "top-level", name, "(ShipmentState)42", () => JsonSerializer.Serialize((ShipmentState)42, o));
        }

        // A consumer JsonSerializerContext cannot be declared in the same project as the generated
        // contracts (SYSLIB1030: source generators do not see each other's output). See EnumSpike.Aot.

        m.Write("json");
    }
}

