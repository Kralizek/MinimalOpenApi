using MinimalOpenAPI.Parser.Json;
using MinimalOpenAPI.Parser.Yaml;

namespace MinimalOpenAPI.Generator.Tests;

[TestFixture]
public sealed class SchemaReferenceTests
{
    private const string LocalType = "global::TestProject.Openapi.Contracts.Item";

    [Test]
    public void Enum_alias_chain_uses_the_canonical_enum_inside_a_union()
    {
        const string spec = """
            openapi: 3.1.0
            components:
              schemas:
                State: { type: string, enum: [in-transit, delivered] }
                StateAlias: { $ref: '#/components/schemas/State' }
                PublicState: { $ref: '#/components/schemas/StateAlias' }
                Outcome:
                  oneOf:
                    - $ref: '#/components/schemas/PublicState'
                    - type: boolean
            """;

        var (result, _) = GeneratorTestHelper.RunGenerator("", [("openapi.yaml", spec)], includeJsonUnionReference: true);

        Assert.That(result.Diagnostics.Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error), Is.Empty);
        var dtos = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");
        Assert.That(dtos, Does.Contain("union Outcome(State, bool)")
            .And.Not.Contain("record StateAlias").And.Not.Contain("record PublicState"));
    }

    [Test]
    public void Enum_alias_chain_uses_the_canonical_enum_in_a_JSON_DTO()
    {
        const string spec = """
            {
              "openapi": "3.1.0",
              "components": {"schemas": {
                "State": {"type": "string", "enum": ["in-transit", "delivered"]},
                "StateAlias": {"$ref": "#/components/schemas/State"},
                "PublicState": {"$ref": "#/components/schemas/StateAlias"},
                "Parcel": {
                  "type": "object",
                  "required": ["state"],
                  "properties": {"state": {"$ref": "#/components/schemas/PublicState"}}
                }
              }}
            }
            """;

        var (result, compilation) = GeneratorTestHelper.RunGenerator("", [("openapi.json", spec)]);

        Assert.That(result.Diagnostics.Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error), Is.Empty);
        Assert.That(GeneratorTestHelper.GetCompilationErrors(compilation), Is.Empty);
        var dtos = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");
        Assert.That(dtos, Does.Contain("public required State State { get; init; }")
            .And.Not.Contain("record StateAlias").And.Not.Contain("record PublicState"));
    }

    [TestCase("{ $ref: '#/components/schemas/First' }")]
    [TestCase("{ anyOf: [{ $ref: '#/components/schemas/First' }, { type: 'null' }] }")]
    public void Cyclic_schema_aliases_report_an_actionable_MOA017(string second)
    {
        var spec = $$"""
            openapi: 3.1.0
            components:
              schemas:
                First: { $ref: '#/components/schemas/Second' }
                Second: {{second}}
            """;

        var (result, _) = GeneratorTestHelper.RunGenerator("", [("openapi.yaml", spec)]);

        Assert.That(result.Diagnostics.Single(d => d.Id == "MOA017").GetMessage(),
            Does.Contain("First -> Second -> First").And.Contain("concrete schema"));
    }

    [Test]
    public void Recursive_objects_are_not_alias_cycles()
    {
        const string spec = """
            openapi: 3.1.0
            components:
              schemas:
                Node:
                  type: object
                  properties:
                    next:
                      anyOf: [{ $ref: '#/components/schemas/Node' }, { type: 'null' }]
            """;
        var (result, compilation) = GeneratorTestHelper.RunGenerator("", [("openapi.yaml", spec)]);

        Assert.That(result.Diagnostics.Where(d => d.Id == "MOA017"), Is.Empty);
        Assert.That(GeneratorTestHelper.GetCompilationErrors(compilation), Is.Empty);
        Assert.That(GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs"), Does.Contain("public Node? Next { get; init; }"));
    }

    [Test]
    public void Aliases_of_nullable_enum_and_union_references_preserve_identity_and_JSON_presence()
    {
        const string spec = """
            openapi: 3.1.0
            components:
              schemas:
                State: { type: string, enum: [ready, delayed] }
                MaybeState: { anyOf: [{ $ref: '#/components/schemas/State' }, { type: 'null' }] }
                PublicState: { $ref: '#/components/schemas/MaybeState' }
                Choice: { oneOf: [{ type: integer }, { type: boolean }] }
                MaybeValue: { anyOf: [{ $ref: '#/components/schemas/Choice' }, { type: 'null' }] }
                PublicValue: { $ref: '#/components/schemas/MaybeValue' }
                Payload:
                  type: object
                  required: [state, value]
                  properties:
                    state: { $ref: '#/components/schemas/PublicState' }
                    value: { $ref: '#/components/schemas/PublicValue' }
            """;
        var (result, _) = GeneratorTestHelper.RunGenerator("", [("openapi.yaml", spec)], includeJsonUnionReference: true);
        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(result.Diagnostics, Is.Empty);
        Assert.That(source, Does.Match(@"\[JsonRequired\]\s+public State\? State \{ get; init; \}")
            .And.Match(@"\[JsonRequired\]\s+public Choice\? Value \{ get; init; \}")
            .And.Not.Contain("record PublicState").And.Not.Contain("union PublicValue"));
    }

    [Test]
    public async Task Json_external_schema_reference_is_preserved_and_reported()
    {
        const string reference = "other.yaml#/components/schemas/Item";
        var content = JsonTemplate.Replace("REFERENCE", reference);
        var document = await new JsonOpenApiParser().ParseAsync(content);

        var schema = document.Operations.Single().Responses.Single().Schema!;
        Assert.That(schema.Reference, Is.EqualTo(reference));
        Assert.That(schema.RawReference, Is.EqualTo(reference));
        AssertReferenceDiagnostic(content, "openapi.json", reference);
    }

    [Test]
    public async Task Yaml_external_schema_reference_is_preserved_and_reported()
    {
        const string reference = "other.yaml#/components/schemas/Item";
        var content = YamlTemplate.Replace("REFERENCE", reference);
        var document = await new YamlOpenApiParser().ParseAsync(content);

        var schema = document.Operations.Single().Responses.Single().Schema!;
        Assert.That(schema.Reference, Is.EqualTo(reference));
        Assert.That(schema.RawReference, Is.EqualTo(reference));
        AssertReferenceDiagnostic(content, "openapi.yaml", reference);
    }

    [TestCase("https://example.test/common.yaml#/components/schemas/Item")]
    [TestCase("file:///tmp/common.yaml#/components/schemas/Item")]
    [TestCase("#/components/parameters/Item")]
    [TestCase("Item")]
    [TestCase("")]
    [TestCase("   ")]
    public void Unsupported_schema_reference_forms_report_MOA017(string reference)
        => AssertReferenceDiagnostic(JsonTemplate.Replace("REFERENCE", reference), "openapi.json", reference);

    [Test]
    public void Component_parameter_schema_reference_is_validated()
    {
        const string reference = "other.yaml#/components/schemas/Filter";
        const string content = """
            {
              "openapi": "3.0.3",
              "paths": {"/items": {"get": {
                "parameters": [{"$ref": "#/components/parameters/Filter"}],
                "responses": {"204": {"description": "OK"}}
              }}},
              "components": {"parameters": {"Filter": {
                "name": "filter",
                "in": "query",
                "schema": {"$ref": "other.yaml#/components/schemas/Filter"}
              }}}
            }
            """;

        AssertReferenceDiagnostic(content, "openapi.json", reference);
    }

    [Test]
    public void Missing_local_component_schema_reports_MOA017()
        => AssertReferenceDiagnostic(
            JsonTemplate.Replace("REFERENCE", "#/components/schemas/Missing"),
            "openapi.json",
            "Missing");

    [Test]
    public void Missing_schema_reference_in_oneOf_branch_reports_MOA017()
        => AssertReferenceDiagnostic(
            """
            {
              "openapi": "3.1.0",
              "paths": {"/items": {"get": {"responses": {"200": {
                "description": "OK",
                "content": {"application/json": {"schema": {
                  "oneOf": [{"$ref": "#/components/schemas/Missing"}]
                }}}
              }}}}}
            }
            """,
            "openapi.json",
            "#/components/schemas/Missing");

    [Test]
    public void Missing_schema_reference_in_anyOf_array_item_reports_MOA017()
        => AssertReferenceDiagnostic(
            """
            {
              "openapi": "3.1.0",
              "paths": {"/items": {"get": {"responses": {"200": {
                "description": "OK",
                "content": {"application/json": {"schema": {"$ref": "#/components/schemas/Wrapper"}}}
              }}}}},
              "components": {"schemas": {"Wrapper": {
                "type": "object",
                "properties": {"items": {
                  "type": "array",
                  "items": {"anyOf": [{"$ref": "#/components/schemas/Missing"}]}
                }}
              }}}
            }
            """,
            "openapi.json",
            "#/components/schemas/Missing");

    [Test]
    public void Yaml_missing_schema_reference_in_oneOf_branch_reports_MOA017()
        => AssertReferenceDiagnostic(
            """
            openapi: 3.1.0
            paths:
              /items:
                get:
                  responses:
                    '200':
                      description: OK
                      content:
                        application/json:
                          schema:
                            oneOf:
                              - $ref: '#/components/schemas/Missing'
            """,
            "openapi.yaml",
            "#/components/schemas/Missing");

    [Test]
    public void Yaml_missing_schema_reference_in_anyOf_property_reports_MOA017()
        => AssertReferenceDiagnostic(
            """
            openapi: 3.1.0
            paths:
              /items:
                get:
                  responses:
                    '200':
                      description: OK
                      content:
                        application/json:
                          schema:
                            $ref: '#/components/schemas/Wrapper'
            components:
              schemas:
                Wrapper:
                  type: object
                  properties:
                    value:
                      anyOf:
                        - $ref: '#/components/schemas/Missing'
            """,
            "openapi.yaml",
            "#/components/schemas/Missing");

    [Test]
    public async Task Json_local_schema_reference_resolves_to_component_name()
    {
        var content = JsonTemplate.Replace("REFERENCE", "#/components/schemas/Item");
        var document = await new JsonOpenApiParser().ParseAsync(content);

        var schema = document.Operations.Single().Responses.Single().Schema!;
        Assert.That(schema.Reference, Is.EqualTo("Item"));
        Assert.That(schema.RawReference, Is.EqualTo("#/components/schemas/Item"));
        Assert.That(GenerateHandler(content, "openapi.json"), Does.Contain(LocalType));
    }

    [Test]
    public async Task Yaml_local_schema_reference_resolves_to_component_name()
    {
        var content = YamlTemplate.Replace("REFERENCE", "#/components/schemas/Item");
        var document = await new YamlOpenApiParser().ParseAsync(content);

        var schema = document.Operations.Single().Responses.Single().Schema!;
        Assert.That(schema.Reference, Is.EqualTo("Item"));
        Assert.That(schema.RawReference, Is.EqualTo("#/components/schemas/Item"));
        Assert.That(GenerateHandler(content, "openapi.yaml"), Does.Contain(LocalType));
    }

    [Test]
    public async Task Json_local_schema_reference_decodes_json_pointer_tokens()
    {
        const string content = """
            {
              "openapi": "3.0.3",
              "paths": {"/items": {"get": {"responses": {"200": {
                "description": "OK",
                "content": {"application/json": {"schema": {"$ref": "#/components/schemas/Foo~1Bar~0Baz"}}}
              }}}}},
              "components": {"schemas": {"Foo/Bar~Baz": {"type": "string"}}}
            }
            """;

        var document = await new JsonOpenApiParser().ParseAsync(content);
        Assert.That(document.Operations.Single().Responses.Single().Schema!.Reference, Is.EqualTo("Foo/Bar~Baz"));

        var (result, _) = GeneratorTestHelper.RunGenerator(string.Empty, [("openapi.json", content)]);
        Assert.That(result.Diagnostics.Any(diagnostic => diagnostic.Id == "MOA017"), Is.False);
    }

    [Test]
    public async Task Yaml_local_schema_reference_decodes_json_pointer_tokens()
    {
        const string content = """
            openapi: 3.0.3
            paths:
              /items:
                get:
                  responses:
                    '200':
                      description: OK
                      content:
                        application/json:
                          schema:
                            $ref: '#/components/schemas/Foo~1Bar~0Baz'
            components:
              schemas:
                'Foo/Bar~Baz':
                  type: string
            """;

        var document = await new YamlOpenApiParser().ParseAsync(content);
        Assert.That(document.Operations.Single().Responses.Single().Schema!.Reference, Is.EqualTo("Foo/Bar~Baz"));

        var (result, _) = GeneratorTestHelper.RunGenerator(string.Empty, [("openapi.yaml", content)]);
        Assert.That(result.Diagnostics.Any(diagnostic => diagnostic.Id == "MOA017"), Is.False);
    }

    private static void AssertReferenceDiagnostic(string content, string path, string reference)
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(string.Empty, [(path, content)]);
        var diagnostics = result.Diagnostics.Where(diagnostic => diagnostic.Id == "MOA017").ToArray();

        Assert.That(diagnostics, Has.Length.EqualTo(1));
        Assert.That(diagnostics[0].GetMessage(), Does.Contain(reference));
        Assert.That(result.Results.Single().GeneratedSources, Is.Empty);
    }

    private static string GenerateHandler(string content, string path)
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(string.Empty, [(path, content)]);
        Assert.That(result.Results.Single().Exception, Is.Null);
        var dtoSource = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");
        Assert.That(dtoSource, Does.Contain("public sealed record Item"));
        return GeneratorTestHelper.GetGeneratedSource(result, "GetItemEndpointBase.g.cs");
    }

    private const string JsonTemplate = """
        {
          "openapi": "3.0.3",
          "info": {"title": "Reference regression", "version": "1.0.0"},
          "paths": {"/items": {"get": {
            "operationId": "getItem",
            "responses": {"200": {
              "description": "OK",
              "content": {"application/json": {"schema": {"$ref": "REFERENCE"}}}
            }}
          }}},
          "components": {"schemas": {"Item": {
            "type": "object",
            "properties": {"localOnly": {"type": "string"}}
          }}}
        }
        """;

    private const string YamlTemplate = """
        openapi: 3.0.3
        info:
          title: Reference regression
          version: 1.0.0
        paths:
          /items:
            get:
              operationId: getItem
              responses:
                '200':
                  description: OK
                  content:
                    application/json:
                      schema:
                        $ref: 'REFERENCE'
        components:
          schemas:
            Item:
              type: object
              properties:
                localOnly:
                  type: string
        """;
}