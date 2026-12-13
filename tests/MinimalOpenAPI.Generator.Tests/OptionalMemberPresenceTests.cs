using System.Text.RegularExpressions;

namespace MinimalOpenAPI.Generator.Tests;

/// <summary>
/// Optional members whose schema does not permit <c>null</c> are omitted when unset, instead of being
/// written as <c>null</c>; required members and members whose schema permits <c>null</c> are always written.
/// </summary>
[TestFixture]
public class OptionalMemberPresenceTests
{
    private const string Spec30 = """
        openapi: 3.0.3
        info: { title: Presence, version: "1" }
        paths:
          /items:
            post:
              operationId: createItem
              requestBody:
                required: true
                content:
                  application/json:
                    schema: { $ref: '#/components/schemas/Item' }
              responses:
                "200":
                  description: Inline response.
                  content:
                    application/json:
                      schema:
                        type: object
                        required: [id, note]
                        properties:
                          id: { type: string }
                          note: { type: string, nullable: true }
                          label: { type: string }
                          comment: { type: string, nullable: true }
                          detail:
                            type: object
                            properties:
                              size: { type: integer }
                              maybeSize: { type: integer, nullable: true }
        components:
          schemas:
            Status: { type: string, enum: [a, b] }
            MaybeStatus: { type: string, enum: [a, b], nullable: true }
            Child:
              type: object
              properties:
                name: { type: string }
            Money:
              type: object
              properties:
                amount: { type: number }
            Item:
              type: object
              required: [id, note, requiredStatus]
              properties:
                id: { type: string }
                note: { type: string, nullable: true }
                requiredStatus: { $ref: '#/components/schemas/Status' }
                name: { type: string }
                count: { type: integer, format: int32 }
                maybeCount: { type: integer, format: int32, nullable: true }
                flag: { type: boolean }
                when: { type: string, format: date-time }
                key: { type: string, format: uuid }
                status: { $ref: '#/components/schemas/Status' }
                maybeStatus: { $ref: '#/components/schemas/MaybeStatus' }
                wrappedStatus:
                  nullable: true
                  allOf: [{ $ref: '#/components/schemas/Status' }]
                child: { $ref: '#/components/schemas/Child' }
                inline:
                  type: object
                  properties:
                    x: { type: string }
                tags:
                  type: array
                  items: { type: string }
                scores:
                  type: object
                  additionalProperties: { type: number }
                money: { $ref: '#/components/schemas/Money' }
        """;

    private const string MappedTypes = """
        namespace Domain
        {
            public readonly record struct Money(decimal Amount);
        }
        """;

    private static readonly string[] Omitted30 = ["name", "count", "flag", "when", "key", "status", "child", "inline", "tags", "scores", "money"];
    private static readonly string[] Written30 = ["id", "note", "requiredStatus", "maybeCount", "maybeStatus", "wrappedStatus"];

    [Test]
    public void Only_optional_members_that_do_not_permit_null_are_omitted_when_null()
    {
        var (result, compilation) = GeneratorTestHelper.RunGenerator(
            MappedTypes,
            [("openapi.yaml", Spec30)],
            typeMappings: [("openapi.yaml", "Money", "Domain.Money")]);

        Assert.That(GeneratorTestHelper.GetCompilationErrors(compilation), Is.Empty);
        var dtos = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");
        AssertPresence(dtos, "Item", omitted: Omitted30, written: Written30);
        AssertPresence(dtos, "Child", omitted: ["name"], written: []);
        Assert.That(dtos, Does.Not.Contain("record Money"), "the mapped type is consumer-owned");
    }

    [Test]
    public void Nested_inline_records_of_handler_bases_omit_unset_optional_members_that_do_not_permit_null()
    {
        var (result, compilation) = GeneratorTestHelper.RunGenerator(
            MappedTypes,
            [("openapi.yaml", Spec30)],
            typeMappings: [("openapi.yaml", "Money", "Domain.Money")]);

        Assert.That(GeneratorTestHelper.GetCompilationErrors(compilation), Is.Empty);
        var sources = string.Join("\n", result.GeneratedTrees.Select(t => t.ToString()));
        var response = Record(sources, "OkResponse", "id");
        AssertPresence(response, omitted: ["label", "detail"], written: ["id", "note", "comment"]);
        var detail = Record(sources, "OkResponseDetail", "size");
        AssertPresence(detail, omitted: ["size"], written: ["maybeSize"]);
    }

    [TestCase("Auto")]
    [TestCase("Split")]
    public void Directional_variants_omit_unset_optional_members_that_do_not_permit_null(string handling)
    {
        const string spec = """
            openapi: 3.0.3
            info: { title: Presence, version: "1" }
            paths:
              /things:
                post:
                  operationId: createThing
                  requestBody:
                    required: true
                    content:
                      application/json:
                        schema: { $ref: '#/components/schemas/Thing' }
                  responses:
                    "200":
                      description: The thing.
                      content:
                        application/json:
                          schema: { $ref: '#/components/schemas/Thing' }
            components:
              schemas:
                Thing:
                  type: object
                  required: [id]
                  properties:
                    id: { type: string, readOnly: true }
                    secret: { type: string, writeOnly: true }
                    label: { type: string }
                    note: { type: string, nullable: true }
            """;
        var (result, compilation) = GeneratorTestHelper.RunGenerator(string.Empty, [("openapi.yaml", spec)], readWriteSchemaHandling: handling);

        Assert.That(GeneratorTestHelper.GetCompilationErrors(compilation), Is.Empty);
        var dtos = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");
        AssertPresence(dtos, "ThingRequest", omitted: ["secret", "label"], written: ["note"]);
        AssertPresence(dtos, "ThingResponse", omitted: ["label"], written: ["id", "note"]);
    }

    [Test]
    public void OpenApi31_type_arrays_and_null_unions_permit_null()
    {
        const string spec = """
            openapi: 3.1.0
            info: { title: Presence, version: "1" }
            paths: {}
            components:
              schemas:
                Status: { type: string, enum: [a, b] }
                Child:
                  type: object
                  properties:
                    name: { type: string }
                Item:
                  type: object
                  required: [id, note]
                  properties:
                    id: { type: string }
                    note: { type: [string, "null"] }
                    name: { type: string }
                    comment: { type: [string, "null"] }
                    count: { type: integer }
                    maybeCount: { type: [integer, "null"] }
                    status: { $ref: '#/components/schemas/Status' }
                    maybeStatus:
                      anyOf: [{ $ref: '#/components/schemas/Status' }, { type: 'null' }]
                    child: { $ref: '#/components/schemas/Child' }
                    maybeChild:
                      anyOf: [{ $ref: '#/components/schemas/Child' }, { type: 'null' }]
            """;
        var (result, compilation) = GeneratorTestHelper.RunGenerator(string.Empty, [("openapi.yaml", spec)]);

        Assert.That(GeneratorTestHelper.GetCompilationErrors(compilation), Is.Empty);
        AssertPresence(
            GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs"),
            "Item",
            omitted: ["name", "count", "status", "child"],
            written: ["id", "note", "comment", "maybeCount", "maybeStatus", "maybeChild"]);
    }

    private static void AssertPresence(string source, string record, string[] omitted, string[] written)
        => AssertPresence(Record(source, record, null), omitted, written);

    private static void AssertPresence(string record, string[] omitted, string[] written)
    {
        Assert.Multiple(() =>
        {
            foreach (var name in omitted)
                Assert.That(Property(record, name), Does.Contain("JsonIgnoreCondition.WhenWritingNull"), name);
            foreach (var name in written)
                Assert.That(Property(record, name), Does.Not.Contain("JsonIgnore"), name);
        });
    }

    // The body of the record named recordName (the first one declaring property, when given).
    private static string Record(string source, string recordName, string? property)
    {
        foreach (Match match in Regex.Matches(source, $@"record {recordName}\r?\n"))
        {
            var start = match.Index + match.Length;
            var end = source.IndexOf(" record ", start, StringComparison.Ordinal);
            var body = end < 0 ? source[start..] : source[start..end];
            if (property is null || body.Contains($"JsonPropertyName(\"{property}\")", StringComparison.Ordinal))
                return body;
        }

        Assert.Fail($"No record {recordName} found.");
        return string.Empty;
    }

    // The attributes and declaration of the property of a record body with the JSON name jsonName.
    private static string Property(string record, string jsonName)
    {
        var chunk = record.Split("{ get; init; }").FirstOrDefault(c => c.Contains($"JsonPropertyName(\"{jsonName}\")", StringComparison.Ordinal));
        Assert.That(chunk, Is.Not.Null, $"No property {jsonName} found.");
        return chunk!;
    }
}