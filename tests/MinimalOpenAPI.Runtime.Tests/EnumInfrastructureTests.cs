using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

using MinimalOpenAPI.Enums;

namespace MinimalOpenAPI.Runtime.Tests;

[JsonConverter(typeof(CodecEnumJsonConverter<Shipment, ShipmentCodec>))]
public enum Shipment
{
    InTransit,
    Delivered,
    Empty,
    Tag,
    Long,
}

/// <summary>A hand-written codec in the shape the generator emits.</summary>
public sealed class ShipmentCodec : IEnumCodec<Shipment>
{
    public static readonly string LongValue = new('x', 300);

    private ShipmentCodec()
    {
    }

    public static string SchemaName => "Shipment";

    public static bool TryParse(ReadOnlySpan<char> value, out Shipment result)
    {
        switch (value)
        {
            case "in-transit": result = Shipment.InTransit; return true;
            case "delivered": result = Shipment.Delivered; return true;
            case "": result = Shipment.Empty; return true;
            case "<tag>": result = Shipment.Tag; return true;
        }

        if (value.SequenceEqual(LongValue))
        {
            result = Shipment.Long;
            return true;
        }

        result = default;
        return false;
    }

    public static string? Format(Shipment value) => value switch
    {
        Shipment.InTransit => "in-transit",
        Shipment.Delivered => "delivered",
        Shipment.Empty => "",
        Shipment.Tag => "<tag>",
        Shipment.Long => LongValue,
        _ => null,
    };

    public static ReadOnlySpan<byte> FormatUtf8(Shipment value) => value switch
    {
        Shipment.InTransit => "in-transit"u8,
        Shipment.Delivered => "delivered"u8,
        Shipment.Tag => "<tag>"u8,
        _ => default,
    };
}

public sealed record Holder(Shipment State, Shipment? Optional, Shipment[] List, Dictionary<Shipment, int> Map);

[TestFixture]
public class EnumInfrastructureTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [TestCase("\"in-transit\"", Shipment.InTransit)]
    [TestCase("\"delivered\"", Shipment.Delivered)]
    [TestCase("\"\"", Shipment.Empty)]
    [TestCase("\"\\u0064elivered\"", Shipment.Delivered)]
    public void Reads_values_the_codec_accepts(string json, Shipment expected)
        => Assert.That(JsonSerializer.Deserialize<Shipment>(json, Web), Is.EqualTo(expected));

    [Test]
    public void Reads_values_longer_than_the_stack_buffer()
        => Assert.That(JsonSerializer.Deserialize<Shipment>($"\"{ShipmentCodec.LongValue}\"", Web), Is.EqualTo(Shipment.Long));

    [TestCase("\"Delivered\"")]
    [TestCase("\"1\"")]
    [TestCase("1")]
    [TestCase("true")]
    [TestCase("{}")]
    public void Rejects_other_values_and_tokens(string json)
        => Assert.That(() => JsonSerializer.Deserialize<Shipment>(json, Web), Throws.InstanceOf<JsonException>());

    // System.Text.Json appends the location to the message only for message-less JsonExceptions;
    // ASP.NET Core logs the message of a rejected request body, so the path has to be in it (#197).
    [TestCase("""{"state":"Unknown","optional":null,"list":[],"map":{}}""", "$.state")]
    [TestCase("""{"state":1,"optional":null,"list":[],"map":{}}""", "$.state")]
    [TestCase("""{"state":"delivered","optional":"Unknown","list":[],"map":{}}""", "$.optional")]
    [TestCase("""{"state":"delivered","optional":null,"list":["delivered","Unknown"],"map":{}}""", "$.list[1]")]
    [TestCase("""{"state":"delivered","optional":null,"list":[],"map":{"Unknown":1}}""", "$.map.Unknown")]
    public void Read_errors_name_the_json_path_in_the_message(string json, string path)
    {
        var exception = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Holder>(json, Web));
        Assert.Multiple(() =>
        {
            Assert.That(exception!.Path, Is.EqualTo(path));
            Assert.That(exception.Message, Does.Contain($"Path: {path}"));
        });
    }

    [Test]
    public void Writes_the_authored_values_in_every_location()
    {
        var holder = new Holder(Shipment.InTransit, Shipment.Empty, [Shipment.Delivered, Shipment.Long], new() { [Shipment.InTransit] = 1, [Shipment.Empty] = 2 });

        var json = JsonSerializer.Serialize(holder, Web);

        Assert.That(json, Is.EqualTo(
            """{"state":"in-transit","optional":"","list":["delivered",""" + "\"" + ShipmentCodec.LongValue + "\"" + """],"map":{"in-transit":1,"":2}}"""));
        Assert.That(JsonSerializer.Deserialize<Holder>(json, Web), Is.EqualTo(holder).Using<Holder>((a, b) =>
            a.State == b.State && a.Optional == b.Optional && a.List.SequenceEqual(b.List) && a.Map.Count == b.Map.Count && a.Map.All(e => b.Map[e.Key] == e.Value)));
    }

    [Test]
    public void Nullable_enums_read_and_write_null()
    {
        Assert.That(JsonSerializer.Serialize<Shipment?>(null, Web), Is.EqualTo("null"));
        Assert.That(JsonSerializer.Deserialize<Shipment?>("null", Web), Is.Null);
    }

    [Test]
    public void Naming_policies_do_not_change_the_authored_values()
    {
        var options = new JsonSerializerOptions(Web) { DictionaryKeyPolicy = JsonNamingPolicy.SnakeCaseUpper };

        Assert.That(
            JsonSerializer.Serialize(new Dictionary<Shipment, int> { [Shipment.InTransit] = 1 }, options),
            Is.EqualTo("""{"in-transit":1}"""));
    }

    [Test]
    public void Writes_are_escaped_by_the_configured_encoder()
    {
        Assert.That(JsonSerializer.Serialize(Shipment.Tag, Web), Is.EqualTo("\"\\u003Ctag\\u003E\""), "default encoder");

        var relaxed = new JsonSerializerOptions(Web) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        Assert.That(JsonSerializer.Serialize(Shipment.Tag, relaxed), Is.EqualTo("\"<tag>\""));
        Assert.That(JsonSerializer.Serialize(new Dictionary<Shipment, int> { [Shipment.Tag] = 1 }, relaxed), Is.EqualTo("""{"<tag>":1}"""));

        // A caller-provided writer keeps its own encoder.
        var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
            JsonSerializer.Serialize(writer, Shipment.Tag, Web);
        Assert.That(Encoding.UTF8.GetString(buffer.ToArray()), Is.EqualTo("\"<tag>\""));
    }

    [Test]
    public void A_converter_shared_by_options_with_different_encoders_escapes_for_each()
    {
        var converter = new CodecEnumJsonConverter<Shipment, ShipmentCodec>();
        var strict = new JsonSerializerOptions(Web) { Converters = { converter } };
        var relaxed = new JsonSerializerOptions(Web) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, Converters = { converter } };

        Assert.Multiple(() =>
        {
            Assert.That(JsonSerializer.Serialize(Shipment.Tag, strict), Is.EqualTo("\"\\u003Ctag\\u003E\""));
            Assert.That(JsonSerializer.Serialize(Shipment.Tag, relaxed), Is.EqualTo("\"<tag>\""));
            Assert.That(JsonSerializer.Serialize(Shipment.Tag, strict), Is.EqualTo("\"\\u003Ctag\\u003E\""));
            Assert.That(JsonSerializer.Serialize(new[] { Shipment.InTransit, Shipment.Empty, Shipment.Long }, relaxed),
                Is.EqualTo("[\"in-transit\",\"\",\"" + ShipmentCodec.LongValue + "\"]"));
        });
    }

    [Test]
    public void Undefined_values_fail_to_serialize()
    {
        var exception = Assert.Throws<JsonException>(() => JsonSerializer.Serialize((Shipment)42, Web));
        Assert.That(exception!.Message, Does.Contain("42").And.Contain("Shipment"));
        Assert.Throws<JsonException>(() => JsonSerializer.Serialize(new Dictionary<Shipment, int> { [(Shipment)42] = 1 }, Web));
    }

    [Test]
    public void Invalid_dictionary_keys_are_rejected()
        => Assert.That(() => JsonSerializer.Deserialize<Dictionary<Shipment, int>>("""{"Delivered":1}""", Web), Throws.InstanceOf<JsonException>());

    [Test]
    public void Parameter_adapter_parses_with_the_codec()
    {
        Assert.Multiple(() =>
        {
            Assert.That(EnumParameter<Shipment, ShipmentCodec>.TryParse("in-transit", null, out var parsed), Is.True);
            Assert.That(parsed.Value, Is.EqualTo(Shipment.InTransit));
            Assert.That(parsed.ToString(), Is.EqualTo("in-transit"));
            Assert.That(EnumParameter<Shipment, ShipmentCodec>.TryParse("InTransit", null, out _), Is.False);
            Assert.That(EnumParameter<Shipment, ShipmentCodec>.TryParse("0", null, out _), Is.False);
            Assert.That(EnumParameter<Shipment, ShipmentCodec>.TryParse(null, null, out _), Is.False);
            Assert.That(EnumParameter<Shipment, ShipmentCodec>.Parse("delivered", null).Value, Is.EqualTo(Shipment.Delivered));
            Assert.That(() => EnumParameter<Shipment, ShipmentCodec>.Parse("x", null), Throws.InstanceOf<FormatException>());
            Assert.That(new EnumParameter<Shipment, ShipmentCodec>((Shipment)42).ToString(), Is.Empty);
        });
    }

    [Test]
    public void Optional_adapter_treats_empty_text_as_no_value_unless_it_is_authored()
    {
        Assert.Multiple(() =>
        {
            Assert.That(OptionalEnumParameter<Shipment, ShipmentCodec>.TryParse("", null, out var empty), Is.True);
            Assert.That(empty.Value, Is.EqualTo(Shipment.Empty), "\"\" is an authored value of Shipment");
            Assert.That(OptionalEnumParameter<Shipment, ShipmentCodec>.TryParse("delivered", null, out var delivered), Is.True);
            Assert.That(delivered.Value, Is.EqualTo(Shipment.Delivered));
            Assert.That(OptionalEnumParameter<Shipment, ShipmentCodec>.TryParse("x", null, out _), Is.False);
            Assert.That(OptionalEnumParameter<Unauthored, UnauthoredCodec>.TryParse("", null, out var none), Is.True);
            Assert.That(none.Value, Is.Null);
            Assert.That(none.ToString(), Is.Empty);
        });
    }

    [Test]
    public void UsesCodecConverter_tells_the_generated_converter_from_an_application_converter()
    {
        // Explicit resolvers: the result must not depend on another test having used shared options first.
        var generated = new JsonSerializerOptions(JsonSerializerDefaults.Web) { TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver() };
        var application = new JsonSerializerOptions(generated);
        application.Converters.Add(new JsonStringEnumConverter());

        Assert.That(EnumCodec.UsesCodecConverter<Shipment, ShipmentCodec>(generated), Is.True);
        Assert.That(EnumCodec.UsesCodecConverter<Shipment, ShipmentCodec>(application), Is.False);
    }

    [Test]
    public void UsesCodecConverter_assumes_the_generated_converter_without_type_metadata()
    {
        // Options without a resolver have no metadata to contradict the enum's own [JsonConverter].
        var unresolved = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        unresolved.Converters.Add(new JsonStringEnumConverter());

        Assert.That(EnumCodec.UsesCodecConverter<Shipment, ShipmentCodec>(unresolved), Is.True);
    }

    [Test]
    public void GetHandlerArgument_returns_arguments_and_projects_binding_types()
    {
        var context = Microsoft.AspNetCore.Http.EndpointFilterInvocationContext.Create(
            new Microsoft.AspNetCore.Http.DefaultHttpContext(),
            new EnumParameter<Shipment, ShipmentCodec>(Shipment.Delivered),
            Shipment.InTransit,
            (string?)null,
            new OptionalEnumParameter<Shipment, ShipmentCodec>(null));

        Assert.Multiple(() =>
        {
            Assert.That(context.GetHandlerArgument<Shipment>(0), Is.EqualTo(Shipment.Delivered), "projected");
            Assert.That(context.GetHandlerArgument<Shipment>(1), Is.EqualTo(Shipment.InTransit), "as is");
            Assert.That(context.GetHandlerArgument<string?>(2), Is.Null);
            Assert.That(context.GetHandlerArgument<Shipment?>(3), Is.Null);
            Assert.That(() => context.GetHandlerArgument<int>(1), Throws.InstanceOf<InvalidCastException>());
        });
    }

    [Test]
    public void Adapters_convert_implicitly_to_the_enum()
    {
        Shipment required = new EnumParameter<Shipment, ShipmentCodec>(Shipment.Delivered);
        EnumParameter<Shipment, ShipmentCodec>? present = new EnumParameter<Shipment, ShipmentCodec>(Shipment.InTransit);
        EnumParameter<Shipment, ShipmentCodec>? missing = null;
        Shipment? lifted = present;
        Shipment? liftedNull = missing;
        Shipment? optional = new OptionalEnumParameter<Shipment, ShipmentCodec>(Shipment.Tag);
        Shipment? empty = new OptionalEnumParameter<Shipment, ShipmentCodec>(null);
        Shipment? unbound = default(OptionalEnumParameter<Shipment, ShipmentCodec>);

        Assert.Multiple(() =>
        {
            Assert.That(required, Is.EqualTo(Shipment.Delivered));
            Assert.That(lifted, Is.EqualTo(Shipment.InTransit), "lifted from a nullable adapter");
            Assert.That(liftedNull, Is.Null);
            Assert.That(optional, Is.EqualTo(Shipment.Tag));
            Assert.That(empty, Is.Null, "empty form field");
            Assert.That(unbound, Is.Null, "missing form field: the default adapter has no value");
        });
    }

    [Test]
    public void Runtime_casts_do_not_use_the_implicit_conversions()
    {
        // Boxed adapters (as endpoint filters see them) are not enums: Value and IHandlerArgument remain the way.
        object boxed = new EnumParameter<Shipment, ShipmentCodec>(Shipment.Delivered);

        Assert.That(boxed is Shipment, Is.False);
        Assert.That(((IHandlerArgument<Shipment>)boxed).ToHandlerArgument(), Is.EqualTo(Shipment.Delivered));
    }

    [Test]
    public void Unwrap_projects_adapter_arrays()
    {
        Assert.That(EnumParameter.Unwrap<Shipment, ShipmentCodec>(null), Is.Null);
        Assert.That(
            EnumParameter.Unwrap([new EnumParameter<Shipment, ShipmentCodec>(Shipment.Delivered), new(Shipment.InTransit)]),
            Is.EqualTo(new[] { Shipment.Delivered, Shipment.InTransit }));
    }

    public enum Unauthored
    {
        Only,
    }

    public sealed class UnauthoredCodec : IEnumCodec<Unauthored>
    {
        private UnauthoredCodec()
        {
        }

        public static string SchemaName => "Unauthored";

        public static bool TryParse(ReadOnlySpan<char> value, out Unauthored result)
        {
            result = Unauthored.Only;
            return value.SequenceEqual("only");
        }

        public static string? Format(Unauthored value) => value == Unauthored.Only ? "only" : null;

        public static ReadOnlySpan<byte> FormatUtf8(Unauthored value) => value == Unauthored.Only ? "only"u8 : default;
    }
}