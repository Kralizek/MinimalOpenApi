using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using MinimalOpenAPI.EnumIntegrationTests.Unions.Contracts;

namespace MinimalOpenAPI.EnumIntegrationTests;

/// <summary>
/// Native C# unions with generated enum cases and generated enum discriminators (#141): the
/// generated classifiers keep System.Text.Json's classification and agree with the enum codecs.
/// </summary>
[TestFixture]
public sealed class EnumUnionTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web) { TypeInfoResolver = new DefaultJsonTypeInfoResolver() };

    private static readonly string[] Spellings =
    [
        "\"available\"", "\"adopted\"", "\"on-hold\"", "\"OnHold\"", "\"ON-HOLD\"", "\" on-hold\"", "\"Available\"",
        "\"onhold\"", "\"on hold\"", "\"0\"", "\"1\"", "\"\"", "\"unknown\"",
    ];

    [TestCase("\"on-hold\"", typeof(PetStatus), "\"on-hold\"")]
    [TestCase("\"OnHold\"", typeof(PetStatus), "\"on-hold\"")]
    [TestCase("\"AVAILABLE\"", typeof(PetStatus), "\"available\"")]
    [TestCase("""{"name":"Rex","breed":"Husky"}""", typeof(Dog), """{"name":"Rex","breed":"Husky"}""")]
    [TestCase("""{"name":"Mog","lives":9}""", typeof(Cat), """{"name":"Mog","lives":9}""")]
    public void Structural_union_with_an_enum_case(string json, Type expectedCase, string expectedJson)
    {
        var value = JsonSerializer.Deserialize<StatusOrPet>(json, Web);

        Assert.That(value.Value, Is.InstanceOf(expectedCase));
        Assert.That(JsonSerializer.Serialize(value, Web), Is.EqualTo(expectedJson));
    }

    [TestCase("\"adopted\"", typeof(PetStatus))]
    [TestCase("\"Adopted\"", typeof(PetStatus))]
    [TestCase("""{"name":"Rex","breed":"Husky"}""", typeof(Dog))]
    public void Token_union_with_an_enum_and_an_object_case(string json, Type expectedCase)
        => Assert.That(JsonSerializer.Deserialize<StatusOrDog>(json, Web).Value, Is.InstanceOf(expectedCase));

    [TestCase("\"available\"", typeof(PetStatus))]
    [TestCase("true", typeof(bool))]
    public void Token_union_with_an_enum_and_a_boolean_case(string json, Type expectedCase)
        => Assert.That(JsonSerializer.Deserialize<StatusOrFlag>(json, Web).Value, Is.InstanceOf(expectedCase));

    [TestCase("1")]
    [TestCase("0")]
    [TestCase("\"1\"")]
    [TestCase("\"unknown\"")]
    [TestCase("\"on hold\"")]
    [TestCase("[]")]
    [TestCase("""{"name":"Rex","breed":"Husky","lives":9}""")]
    [TestCase("""{"name":"Rex"}""")]
    public void Unions_reject_numbers_and_unknown_or_ambiguous_values(string json)
    {
        Assert.That(() => JsonSerializer.Deserialize<StatusOrPet>(json, Web), Throws.InstanceOf<JsonException>(), "structural");
        if (!json.StartsWith('{'))
            Assert.That(() => JsonSerializer.Deserialize<StatusOrDog>(json, Web), Throws.InstanceOf<JsonException>(), "token");
    }

    [Test]
    public void Union_classification_agrees_with_reading_the_enum([ValueSource(nameof(Spellings))] string json)
    {
        PetStatus? expected;
        try
        {
            expected = JsonSerializer.Deserialize<PetStatus>(json, Web);
        }
        catch (JsonException)
        {
            expected = null;
        }

        foreach (var read in new Func<object?>[]
        {
            () => JsonSerializer.Deserialize<StatusOrPet>(json, Web).Value,
            () => JsonSerializer.Deserialize<StatusOrDog>(json, Web).Value,
            () => JsonSerializer.Deserialize<StatusOrFlag>(json, Web).Value,
        })
        {
            object? actual;
            try
            {
                actual = read();
            }
            catch (JsonException)
            {
                actual = null;
            }

            Assert.That(actual, Is.EqualTo(expected), json);
        }
    }

    [Test]
    public void Unions_inside_records_and_arrays_round_trip()
    {
        const string json = """{"value":"OnHold","values":["adopted",{"name":"Rex","breed":"Husky"}]}""";

        var holder = JsonSerializer.Deserialize<Holder>(json, Web)!;

        Assert.That(JsonSerializer.Serialize(holder, Web), Is.EqualTo("""{"value":"on-hold","values":["adopted",{"name":"Rex","breed":"Husky"}]}"""));
    }

    [TestCase("""{"kind":"created","id":1}""", typeof(Created), "created")]
    [TestCase("""{"kind":"removed","id":1}""", typeof(Deleted), "removed")]
    [TestCase("""{"kind":"Created","id":1}""", typeof(Created), "created")]
    [TestCase("""{"kind":"DELETED","id":1}""", typeof(Deleted), "deleted")]
    [TestCase("""{"id":1,"kind":" removed"}""", typeof(Deleted), "removed")]
    public void Discriminators_read_the_spellings_of_their_enum(string json, Type expectedCase, string expectedKind)
    {
        var value = JsonSerializer.Deserialize<Event>(json, Web);

        Assert.That(value.Value, Is.InstanceOf(expectedCase));
        Assert.That(JsonSerializer.Serialize(value, Web), Does.Contain($"\"kind\":\"{expectedKind}\""));
    }

    [TestCase("""{"kind":"unknown","id":1}""")]
    [TestCase("""{"kind":"0","id":1}""")]
    [TestCase("""{"kind":0,"id":1}""")]
    [TestCase("""{"id":1}""")]
    [TestCase("""{"kind":"created","kind":"deleted","id":1}""")]
    public void Discriminators_reject_unknown_missing_numeric_and_duplicate_values(string json)
        => Assert.That(() => JsonSerializer.Deserialize<Event>(json, Web), Throws.InstanceOf<JsonException>());

    // ASP.NET Core logs the message of a rejected request body: it has to name the JSON path (#197).
    // The inner exception keeps the reason.
    [TestCase("""[{"kind":"created","id":1},"not an object"]""", "Expected an object with a 'kind' discriminator.")]
    [TestCase("""[{"kind":"created","id":1},{"kind":"unknown","id":1}]""", "Unknown 'kind' discriminator.")]
    [TestCase("""[{"kind":"created","id":1},{"kind":0,"id":1}]""", "Expected one string 'kind' discriminator.")]
    [TestCase("""[{"kind":"created","id":1},{"id":1}]""", "Missing 'kind' discriminator.")]
    [TestCase("""[{"kind":"created","id":1},{"kind":"created","kind":"deleted","id":1}]""", "Expected one string 'kind' discriminator.")]
    public void Discriminator_errors_name_the_json_path_in_the_message(string json, string reason)
    {
        var exception = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Event[]>(json, Web));

        Assert.That(exception!.Message, Does.Contain("Path: $[1]"));
        Assert.That(exception.InnerException?.Message, Is.EqualTo(reason));
    }

    [Test]
    public void A_case_insensitive_discriminator_name_error_names_the_json_path_in_the_message()
    {
        var options = new JsonSerializerOptions(Web) { PropertyNameCaseInsensitive = true };

        var exception = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Event[]>("""[{"KIND":"created","id":1}]""", options));

        Assert.That(exception!.Message, Does.Contain("Path: $[0]"));
        Assert.That(exception.InnerException?.Message, Is.EqualTo("The discriminator property name must use its authored casing."));
    }

    [TestCase("""{"kind":"x-y"}""", typeof(CaseA))]
    [TestCase("""{"kind":"xy"}""", typeof(CaseB))]
    [TestCase("""{"kind":"X-Y"}""", typeof(CaseA))]
    public void Exact_discriminator_values_take_precedence_and_unambiguous_aliases_select_one_case(string json, Type expectedCase)
        => Assert.That(JsonSerializer.Deserialize<Overlapping>(json, Web).Value, Is.InstanceOf(expectedCase));

    [TestCase("""{"kind":"XY"}""")]
    [TestCase("""{"kind":"xY"}""")]
    public void A_discriminator_alias_of_several_cases_is_rejected(string json)
        => Assert.That(() => JsonSerializer.Deserialize<Overlapping>(json, Web), Throws.InstanceOf<JsonException>());

    [TestCase("""{"type":"text"}""", typeof(Text))]
    public void Plain_string_discriminators_keep_exact_matching(string json, Type expectedCase)
    {
        Assert.That(JsonSerializer.Deserialize<Plain>(json, Web).Value, Is.InstanceOf(expectedCase));
        Assert.That(() => JsonSerializer.Deserialize<Plain>("""{"type":"Text"}""", Web), Throws.InstanceOf<JsonException>());
    }
}

/// <summary>
/// An application converter replaces the generated enum converter: the generated classifiers fall back
/// to the classification System.Text.Json uses for that converter, so they still agree with it.
/// </summary>
[TestFixture]
public sealed class EnumUnionApplicationConverterTests
{
    private static readonly JsonSerializerOptions Options = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { TypeInfoResolver = new DefaultJsonTypeInfoResolver() };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    // Member names, not PetStatus constants: analyzers that run before the generator (dotnet format) cannot see generated types.
    [TestCase("\"available\"", "Available")]
    [TestCase("1", "Adopted")]
    public void Structural_unions_classify_like_the_application_converter_reads(string json, string expected)
        => Assert.That(JsonSerializer.Deserialize<StatusOrPet>(json, Options).Value, Is.EqualTo(Enum.Parse<PetStatus>(expected)));

    [TestCase("\"available\"", "Available")]
    [TestCase("2", "OnHold")]
    public void Token_unions_classify_like_the_application_converter_reads(string json, string expected)
        => Assert.That(JsonSerializer.Deserialize<StatusOrDog>(json, Options).Value, Is.EqualTo(Enum.Parse<PetStatus>(expected)));

    [TestCase("\"OnHold\"")]
    public void Values_the_application_converter_rejects_are_rejected(string json)
    {
        Assert.That(() => JsonSerializer.Deserialize<StatusOrPet>(json, Options), Throws.InstanceOf<JsonException>());
        Assert.That(() => JsonSerializer.Deserialize<StatusOrDog>(json, Options), Throws.InstanceOf<JsonException>());
    }

    [Test]
    public void Discriminators_do_not_accept_aliases_the_application_converter_rejects()
    {
        Assert.That(JsonSerializer.Deserialize<Event>("""{"kind":"created","id":1}""", Options).Value, Is.InstanceOf<Created>());
        Assert.That(() => JsonSerializer.Deserialize<Event>("""{"kind":"Created","id":1}""", Options), Throws.InstanceOf<JsonException>());
    }
}