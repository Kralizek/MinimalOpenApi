using System.Collections.Concurrent;
using System.Net;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging;

using MinimalOpenAPI.EnumIntegrationTests.Json.Contracts;
using MinimalOpenAPI.EnumIntegrationTests.Json.Endpoints;

namespace MinimalOpenAPI.EnumIntegrationTests;

/// <summary>An existing enum mapped to the <c>Switch</c> schema: it owns its wire format, including numbers.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<MappedSwitch>))]
public enum MappedSwitch
{
    [JsonStringEnumMemberName("on")] On,
    [JsonStringEnumMemberName("off")] Off,
}

public sealed class EchoHolderEndpoint : EchoHolderEndpointBase
{
    public override Task<Ok<Holder>> HandleAsync(Holder request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(request));
}

public sealed class EchoStateEndpoint : EchoStateEndpointBase
{
    public override Task<Ok<ShipmentState>> HandleAsync(ShipmentState request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(request));
}

public sealed class EchoStatesEndpoint : EchoStatesEndpointBase
{
    public override Task<Ok<ShipmentState[]>> HandleAsync(ShipmentState[] request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(request));
}

public sealed class GetUndefinedStateEndpoint : GetUndefinedStateEndpointBase
{
    public override Task<Ok<ShipmentState>> HandleAsync(CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok((ShipmentState)42));
}

public sealed class EchoSwitchEndpoint : EchoSwitchEndpointBase
{
    public override Task<Ok<MappedSwitch>> HandleAsync(MappedSwitch request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(request));
}

/// <summary>
/// Generated enums read and write the values of the OpenAPI document in every JSON location (#141),
/// through Minimal API hosts with ASP.NET Core's JSON options.
/// </summary>
[TestFixture]
public sealed class EnumJsonTests
{
    private TestHost _host = null!;

    [OneTimeSetUp]
    public async Task StartAsync() => _host = await TestHost.StartAsync(configureApp: TestHost.ExceptionCapture);

    [OneTimeTearDown]
    public async Task StopAsync() => await _host.DisposeAsync();

    [Test]
    public async Task Every_location_writes_the_authored_values()
    {
        const string json = """
            {"state":"in-transit","optionalState":"delivered","region":"us-east","list":["delivered","in-transit"],
             "tags":["x-ray"],"nested":[["in-transit"]],"map":{"a":"in-transit"},"code":"10","shadow":"ACTIVE",
             "empty":"","accented":"café","overlap":"intransit","switch":"off"}
            """;

        var echoed = await EchoAsync(json);

        Assert.That(JsonNode.DeepEquals(echoed, JsonNode.Parse(json)), Is.True, echoed.ToJsonString());
    }

    [TestCase("state", "\"InTransit\"", "\"in-transit\"")]
    [TestCase("state", "\"IN-TRANSIT\"", "\"in-transit\"")]
    [TestCase("state", "\"delivered \"", "\"delivered\"")]
    [TestCase("optionalState", "\"Delivered\"", "\"delivered\"")]
    [TestCase("optionalState", "null", "null")]
    [TestCase("region", "\"UsEast\"", "\"us-east\"")]
    [TestCase("region", "\"EU\"", "\"eu\"")]
    [TestCase("list", """["Delivered","inTransit"]""", """["delivered","in-transit"]""")]
    [TestCase("tags", """["XRay"]""", """["x-ray"]""")]
    [TestCase("nested", """[["DELIVERED"]]""", """[["delivered"]]""")]
    [TestCase("map", """{"k":"InTransit"}""", """{"k":"in-transit"}""")]
    [TestCase("code", "\"Value1\"", "\"1\"")]
    [TestCase("shadow", "\"Active\"", "\"Active\"")]
    [TestCase("empty", "\"Empty\"", "\"\"")]
    [TestCase("accented", "\"CAFÉ\"", "\"café\"")]
    [TestCase("accented", "\"Naïve\"", "\"naïve\"")]
    [TestCase("overlap", "\"InTransit\"", "\"in-transit\"")]
    public async Task Aliases_are_read_and_the_authored_value_is_written(string property, string input, string expected)
    {
        var echoed = await EchoAsync(WithState(property, input));

        Assert.That(JsonNode.DeepEquals(echoed[property], JsonNode.Parse(expected)), Is.True, echoed[property]?.ToJsonString() ?? "null");
    }

    [TestCase("state", "0")]
    [TestCase("state", "1")]
    [TestCase("state", "\"0\"")]
    [TestCase("state", "\"1\"")]
    [TestCase("state", "42")]
    [TestCase("state", "\"In-Transit, Delivered\"")]
    [TestCase("state", "\"in transit\"")]
    [TestCase("state", "null")]
    [TestCase("state", "true")]
    [TestCase("optionalState", "1")]
    [TestCase("region", "0")]
    [TestCase("list", "[0]")]
    [TestCase("list", """["1"]""")]
    [TestCase("tags", "[1]")]
    [TestCase("map", """{"k":0}""")]
    [TestCase("code", "1")]
    [TestCase("code", "\"0\"")]
    [TestCase("shadow", "\"active\"")]
    [TestCase("overlap", "\"INTRANSIT\"")]
    [TestCase("empty", "\"   \"")]
    public async Task Ordinals_invalid_and_ambiguous_values_are_rejected(string property, string input)
    {
        using var response = await _host.PostJsonAsync("/json/holder", WithState(property, input));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Authored_numeric_strings_are_values_not_ordinals()
    {
        // NumericCode's members are Value1, Value2, Value10 (ordinals 0, 1, 2): "1" is Value1.
        var echoed = await EchoAsync(WithState("code", "\"1\""));
        Assert.That(echoed["code"]!.GetValue<string>(), Is.EqualTo("1"));

        echoed = await EchoAsync(WithState("code", "\"2\""));
        Assert.That(echoed["code"]!.GetValue<string>(), Is.EqualTo("2"));
    }

    [TestCase("\"in-transit\"", "\"in-transit\"")]
    [TestCase("\"Delivered\"", "\"delivered\"")]
    public async Task Top_level_enum_bodies_are_read_from_the_body(string json, string expected)
    {
        using var response = await _host.PostJsonAsync("/json/state", json);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo(expected));
    }

    [TestCase("1")]
    [TestCase("\"1\"")]
    [TestCase("\"unknown\"")]
    public async Task Invalid_top_level_enum_bodies_are_rejected(string json)
    {
        using var response = await _host.PostJsonAsync("/json/state?request=Delivered", json);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Top_level_enum_array_bodies_write_the_authored_values()
    {
        using var response = await _host.PostJsonAsync("/json/states", """["InTransit","delivered"]""");

        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo("""["in-transit","delivered"]"""));
    }

    [Test]
    public async Task Undefined_values_fail_to_serialize()
    {
        using var response = await _host.Client.GetAsync("/json/undefined");

        Assert.That((int)response.StatusCode, Is.EqualTo(599), "the handler's value has no representation in the contract");
        Assert.That(response.Headers.GetValues(TestHost.ExceptionHeader).Single(), Is.EqualTo(nameof(JsonException)));
    }

    [TestCase("\"on\"", "\"on\"")]
    [TestCase("1", "\"off\"")]
    public async Task Externally_mapped_enums_keep_their_own_converter(string json, string expected)
    {
        // MappedSwitch uses System.Text.Json's converter, which also reads numbers: MinimalOpenAPI
        // does not impose its enum rules on types the application owns.
        using var response = await _host.PostJsonAsync("/json/switch", json);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo(expected));
    }

    [Test]
    public void Enum_dictionary_keys_in_application_types_use_the_authored_values()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var map = new Dictionary<ShipmentState, int> { [ShipmentState.InTransit] = 1, [ShipmentState.Delivered] = 2 };

        var json = JsonSerializer.Serialize(map, options);

        Assert.That(json, Is.EqualTo("""{"in-transit":1,"delivered":2}"""));
        Assert.That(JsonSerializer.Deserialize<Dictionary<ShipmentState, int>>("""{"InTransit":1}""", options)![ShipmentState.InTransit], Is.EqualTo(1));
        Assert.That(() => JsonSerializer.Deserialize<Dictionary<ShipmentState, int>>("""{"0":1}""", options), Throws.InstanceOf<JsonException>());
    }

    [Test]
    public async Task Unset_optional_members_are_omitted()
    {
        using var response = await _host.PostJsonAsync("/json/holder", """{"state":"delivered","optionalState":null,"list":null}""");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo("""{"state":"delivered"}"""));
    }

    [Test]
    public void Reflection_based_serialization_omits_unset_optional_members()
    {
        var json = JsonSerializer.Serialize(new Holder { State = ShipmentState.Delivered }, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.That(json, Is.EqualTo("""{"state":"delivered"}"""));
    }

    private async Task<JsonNode> EchoAsync(string json)
    {
        using var response = await _host.PostJsonAsync("/json/holder", json);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());
        return JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
    }

    private static string WithState(string property, string value)
        => property == "state" ? $$"""{"state":{{value}}}""" : $$"""{"state":"delivered","{{property}}":{{value}}}""";
}

/// <summary>Application JSON settings: naming policies and encoders do not change the authored values.</summary>
[TestFixture]
public sealed class EnumJsonSerializerOptionsTests
{
    private TestHost _host = null!;

    [OneTimeSetUp]
    public async Task StartAsync() => _host = await TestHost.StartAsync(configureBuilder: builder =>
        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
            options.SerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.KebabCaseUpper;
            options.SerializerOptions.Encoder = JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.BasicLatin);
        }));

    [OneTimeTearDown]
    public async Task StopAsync() => await _host.DisposeAsync();

    [Test]
    public async Task Naming_policies_do_not_apply_and_the_encoder_escapes_the_values()
    {
        using var response = await _host.PostJsonAsync("/json/holder", """{"state":"InTransit","accented":"café","map":{"k":"delivered"}}""");
        var json = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), json);
        Assert.That(json, Does.Contain("\"state\":\"in-transit\""), "JsonPropertyName fixes the property name, the codec the value");
        Assert.That(json, Does.Contain("\"accented\":\"caf\\u00E9\""), "escaped by the configured encoder");
        Assert.That(json, Does.Contain("\"map\":{\"K\":\"delivered\"}"), "the key policy applies to the string keys, not to enum values");
    }
}

/// <summary>
/// An application that registers System.Text.Json's enum converter for all enums replaces the
/// generated converter (converters in the options take precedence over the type's attribute). It
/// still writes the authored values, which the generated enums name with <c>JsonStringEnumMemberName</c>.
/// </summary>
[TestFixture]
public sealed class EnumJsonApplicationConverterTests
{
    private TestHost _host = null!;

    [OneTimeSetUp]
    public async Task StartAsync() => _host = await TestHost.StartAsync(configureBuilder: builder =>
        builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter())));

    [OneTimeTearDown]
    public async Task StopAsync() => await _host.DisposeAsync();

    [Test]
    public async Task The_application_converter_writes_the_authored_values()
    {
        using var response = await _host.PostJsonAsync("/json/holder", """{"state":"in-transit","region":"us-east","list":["delivered"]}""");
        var echoed = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;

        Assert.That(echoed["state"]!.GetValue<string>(), Is.EqualTo("in-transit"));
        Assert.That(echoed["region"]!.GetValue<string>(), Is.EqualTo("us-east"));
        Assert.That(echoed["list"]![0]!.GetValue<string>(), Is.EqualTo("delivered"));
    }

    [TestCase("\"InTransit\"", HttpStatusCode.BadRequest, Description = "the built-in converter reads exact authored values only")]
    [TestCase("1", HttpStatusCode.OK, Description = "and numbers, unless the application disallows them")]
    public async Task The_application_converter_owns_reading(string input, HttpStatusCode expected)
    {
        using var response = await _host.PostJsonAsync("/json/holder", $$"""{"state":{{input}}}""");

        Assert.That(response.StatusCode, Is.EqualTo(expected));
    }
}
/// <summary>
/// ASP.NET Core logs the exception message of a rejected JSON body: an invalid enum value names its
/// JSON path there, as System.Text.Json's own enum converter did before 1.2 (#197).
/// </summary>
[TestFixture]
public sealed class EnumJsonRejectionLogTests
{
    private readonly CapturingLoggerProvider _logs = new();
    private TestHost _host = null!;

    [OneTimeSetUp]
    public async Task StartAsync() => _host = await TestHost.StartAsync(configureBuilder: builder =>
    {
        builder.Logging.AddProvider(_logs);
        builder.Logging.AddFilter("Microsoft.AspNetCore.Http.RequestDelegateFactory", LogLevel.Debug);
    });

    [OneTimeTearDown]
    public async Task StopAsync() => await _host.DisposeAsync();

    [TestCase("""{"state":"unknown"}""", "$.state")]
    [TestCase("""{"state":1}""", "$.state")]
    [TestCase("""{"state":"delivered","list":["delivered","unknown"]}""", "$.list[1]")]
    [TestCase("""{"state":"delivered","map":{"k":"unknown"}}""", "$.map.k")]
    public async Task The_logged_message_names_the_json_path(string json, string path)
    {
        _logs.Clear();

        using var response = await _host.PostJsonAsync("/json/holder", json);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var exception = _logs.Entries.Single(entry => entry.EventName == "InvalidJsonRequestBody").Exception;
        Assert.That(exception, Is.InstanceOf<JsonException>());
        Assert.That(exception!.Message, Does.Contain($"Path: {path}"));
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        private readonly ConcurrentQueue<(string? EventName, Exception? Exception)> _entries = new();

        public IEnumerable<(string? EventName, Exception? Exception)> Entries => _entries;

        public void Clear() => _entries.Clear();

        public ILogger CreateLogger(string categoryName) => new Logger(_entries);

        public void Dispose()
        {
        }

        private sealed class Logger(ConcurrentQueue<(string? EventName, Exception? Exception)> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
                => entries.Enqueue((eventId.Name, exception));
        }
    }
}