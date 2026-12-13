using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

using MinimalOpenAPI.IntegrationTests.TypeMappings.Contracts;
using MinimalOpenAPI.IntegrationTests.TypeMappings.Endpoints;

namespace MinimalOpenAPI.IntegrationTests.TypeMapping
{
    /// <summary>
    /// A domain type for the <c>GameContextId</c> string schema: well-known instances, parsed by ASP.NET
    /// Core through <see cref="IParsable{TSelf}"/> and (de)serialized as the plain string by a converter.
    /// </summary>
    [JsonConverter(typeof(GameContextJsonConverter))]
    public sealed class GameContext : IParsable<GameContext>
    {
        public static readonly GameContext Retail = new("retail");
        public static readonly GameContext Classic = new("classic");

        private GameContext(string name) => Name = name;

        public string Name { get; }

        public static GameContext Parse(string s, IFormatProvider? provider)
            => TryParse(s, provider, out var result) ? result : throw new FormatException($"Unknown game context '{s}'.");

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

    public sealed class GameContextJsonConverter : JsonConverter<GameContext>
    {
        public override GameContext Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            => GameContext.TryParse(reader.GetString(), null, out var context)
                ? context
                : throw new JsonException("Unknown game context.");

        public override void Write(Utf8JsonWriter writer, GameContext value, JsonSerializerOptions options)
            => writer.WriteStringValue(value.Name);
    }

    /// <summary>
    /// An existing contract for the <c>Address</c> schema whose CLR shape differs from the authored one
    /// (<c>{ street, city }</c>): the converter owns the wire representation.
    /// </summary>
    [JsonConverter(typeof(PostalAddressJsonConverter))]
    public sealed record PostalAddress(string Line1, string Town);

    public sealed class PostalAddressJsonConverter : JsonConverter<PostalAddress>
    {
        public override PostalAddress Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using var document = JsonDocument.ParseValue(ref reader);
            var root = document.RootElement;
            return root.TryGetProperty("street", out var street) && root.TryGetProperty("city", out var city)
                ? new PostalAddress(street.GetString()!, city.GetString()!)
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

    /// <summary>An existing enum for the <c>Region</c> enum schema, whose wire values differ from its member names.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<RegionCode>))]
    public enum RegionCode
    {
        [JsonStringEnumMemberName("eu")] Europe,
        [JsonStringEnumMemberName("us")] UnitedStates,
    }
}

namespace MinimalOpenAPI.IntegrationTests
{
    using MinimalOpenAPI.IntegrationTests.TypeMapping;

    public sealed class CreateMappedTicketEndpoint : CreateMappedTicketEndpointBase
    {
        private static int _invocations;

        internal static int Invocations => Volatile.Read(ref _invocations);

        public override Task<Ok<Ticket>> HandleAsync(GameContext gameContext, Parameters parameters, Ticket request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _invocations);
            return Task.FromResult(TypedResults.Ok(request with
            {
                Context = gameContext,
                Origin = parameters.XOrigin,
                Fallback = parameters.Fallback,
            }));
        }
    }

    public sealed class ReplaceMappedAddressBookEndpoint : ReplaceMappedAddressBookEndpointBase
    {
        public override Task<Ok<AddressBook>> HandleAsync(AddressBook request, CancellationToken cancellationToken)
            => Task.FromResult(TypedResults.Ok(request));
    }

    public sealed class ListMappedAddressesEndpoint : ListMappedAddressesEndpointBase
    {
        public override Task<Ok<PostalAddress[]>> HandleAsync(CancellationToken cancellationToken)
            => Task.FromResult(TypedResults.Ok(new[] { new PostalAddress("Drottninggatan 1", "Stockholm") }));
    }

    /// <summary>
    /// Components mapped to existing CLR types (#111) bind through the types' own parsing and
    /// (de)serialize through their JSON converters, so the wire format is the authored one.
    /// </summary>
    [TestFixture]
    public class TypeMappingIntegrationTests
    {
        private WebApplicationFactory<Program> _factory = null!;
        private HttpClient _client = null!;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            _factory = new WebApplicationFactory<Program>();
            _client = _factory.CreateClient();
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            _client.Dispose();
            _factory.Dispose();
        }

        private static HttpRequestMessage Request(string path, string origin = "classic", string body = """{"context":"retail","region":"us"}""")
        {
            var request = new HttpRequestMessage(HttpMethod.Post, path)
            {
                Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json"),
            };
            request.Headers.Add("X-Origin", origin);
            return request;
        }

        [Test]
        public void MappedHandlerSignature_UsesTheExistingTypes()
        {
            var method = typeof(CreateMappedTicketEndpointBase).GetMethod(nameof(CreateMappedTicketEndpointBase.HandleAsync))!;

            Assert.Multiple(() =>
            {
                Assert.That(method.GetParameters()[0].ParameterType, Is.EqualTo(typeof(GameContext)));
                Assert.That(typeof(Ticket).GetProperty(nameof(Ticket.Region))!.PropertyType, Is.EqualTo(typeof(RegionCode)));
                Assert.That(typeof(Ticket).Assembly.GetType("MinimalOpenAPI.IntegrationTests.TypeMappings.Contracts.Region"), Is.Null,
                    "the mapped enum schema generates no enum");
            });
        }

        [Test]
        public async Task ValidValues_BindFromRouteQueryHeaderAndBody_AndUseTheAuthoredWireFormat()
        {
            var response = await _client.SendAsync(Request("/type-mapping-test/retail/tickets?fallback=classic"));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var ticket = json.RootElement;
            Assert.Multiple(() =>
            {
                Assert.That(ticket.GetProperty("context").GetString(), Is.EqualTo("retail"), "route value, written as the plain string");
                Assert.That(ticket.GetProperty("origin").GetString(), Is.EqualTo("classic"), "header value");
                Assert.That(ticket.GetProperty("fallback").GetString(), Is.EqualTo("classic"), "query value");
                Assert.That(ticket.GetProperty("region").GetString(), Is.EqualTo("us"), "enum wire value, not the member name");
            });
        }

        [Test]
        public async Task OptionalMappedQueryParameter_MayBeOmitted()
        {
            var response = await _client.SendAsync(Request("/type-mapping-test/classic/tickets"));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.That(json.RootElement.TryGetProperty("fallback", out _), Is.False, "an unset optional member that does not permit null is omitted");
        }

        [TestCase("/type-mapping-test/unknown/tickets", "classic", TestName = "Unknown route value")]
        [TestCase("/type-mapping-test/retail/tickets?fallback=unknown", "classic", TestName = "Unknown query value")]
        [TestCase("/type-mapping-test/retail/tickets", "unknown", TestName = "Unknown header value")]
        public async Task InvalidValues_AreRejectedByBinding_WithoutInvokingTheHandler(string path, string origin)
        {
            var before = CreateMappedTicketEndpoint.Invocations;

            var response = await _client.SendAsync(Request(path, origin));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(CreateMappedTicketEndpoint.Invocations, Is.EqualTo(before));
        }

        [Test]
        public async Task MappedObjects_InPropertiesCollectionsAndDictionaries_UseTheConvertersWireFormat()
        {
            const string book = """
                {
                  "owner": { "street": "Drottninggatan 1", "city": "Stockholm" },
                  "previous": [ { "street": "Storgatan 2", "city": "Uppsala" } ],
                  "byLabel": { "work": { "street": "Kungsgatan 3", "city": "Göteborg" } }
                }
                """;

            var response = await _client.PutAsync("/type-mapping-test/address-books",
                new StringContent(book, System.Text.Encoding.UTF8, "application/json"));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = json.RootElement;
            Assert.Multiple(() =>
            {
                Assert.That(root.GetProperty("owner").GetProperty("street").GetString(), Is.EqualTo("Drottninggatan 1"));
                Assert.That(root.GetProperty("owner").TryGetProperty("line1", out _), Is.False, "not the CLR type's default shape");
                Assert.That(root.GetProperty("previous")[0].GetProperty("city").GetString(), Is.EqualTo("Uppsala"), "collection element");
                Assert.That(root.GetProperty("byLabel").GetProperty("work").GetProperty("city").GetString(), Is.EqualTo("Göteborg"), "dictionary value");
            });
        }

        [Test]
        public async Task MappedObject_AsAnArrayResponse_UsesTheConvertersWireFormat()
        {
            using var json = JsonDocument.Parse(await _client.GetStringAsync("/type-mapping-test/addresses"));

            Assert.That(json.RootElement[0].GetProperty("street").GetString(), Is.EqualTo("Drottninggatan 1"));
        }

        [Test]
        public void MappedObject_GeneratesNoContractOrDirectionalVariant()
        {
            var assembly = typeof(AddressBook).Assembly;

            Assert.Multiple(() =>
            {
                foreach (var name in new[] { "Address", "AddressRequest", "AddressResponse" })
                    Assert.That(assembly.GetType($"MinimalOpenAPI.IntegrationTests.TypeMappings.Contracts.{name}"), Is.Null, name);
                Assert.That(typeof(AddressBook).GetProperty(nameof(AddressBook.Owner))!.PropertyType, Is.EqualTo(typeof(PostalAddress)));
            });
        }

        [Test]
        public async Task InvalidMappedObject_IsRejectedByItsConverter()
        {
            var response = await _client.PutAsync("/type-mapping-test/address-books",
                new StringContent("""{"owner":{"line1":"x","town":"y"}}""", System.Text.Encoding.UTF8, "application/json"));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        }

        [TestCase("""{"context":"unknown","region":"us"}""", TestName = "Unknown context in the body")]
        [TestCase("""{"context":"retail","region":"Europe"}""", TestName = "Enum member name instead of its wire value")]
        public async Task InvalidBodies_AreRejectedByTheConverters_WithoutInvokingTheHandler(string body)
        {
            var before = CreateMappedTicketEndpoint.Invocations;

            var response = await _client.SendAsync(Request("/type-mapping-test/retail/tickets", body: body));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(CreateMappedTicketEndpoint.Invocations, Is.EqualTo(before));
        }
    }
}