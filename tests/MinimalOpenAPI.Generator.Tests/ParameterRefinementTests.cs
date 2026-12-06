using Microsoft.CodeAnalysis;

namespace MinimalOpenAPI.Generator.Tests;

/// <summary>
/// Tests for parameter-generation refinements:
/// <list type="bullet">
///   <item>#24 — default-value initializers on <c>Parameters</c> record properties.</item>
///   <item>#27 — <c>[EmailAddress]</c> / <c>[Url]</c> attributes for <c>format: email</c> / <c>format: uri</c>.</item>
///   <item>#30 — header-parameter casing: the declared name is preserved in <c>[FromHeader(Name = "...")]</c>.</item>
/// </list>
/// </summary>
[TestFixture]
public class ParameterRefinementTests
{
    private const string NoOpHandlerImpl = "// no handler needed";

    // ── YAML fixtures ─────────────────────────────────────────────────────

    private const string DefaultValuesYaml = """
        openapi: "3.0.0"
        info:
          title: Test API
          version: "1.0.0"
        paths:
          /search:
            get:
              operationId: search
              parameters:
                - name: pageSize
                  in: query
                  required: false
                  schema:
                    type: integer
                    default: 20
                - name: page
                  in: query
                  required: false
                  schema:
                    type: integer
                    format: int64
                    default: 1
                - name: ratio
                  in: query
                  required: false
                  schema:
                    type: number
                    default: 0.5
                - name: score
                  in: query
                  required: false
                  schema:
                    type: number
                    format: float
                    default: 1.5
                - name: active
                  in: query
                  required: false
                  schema:
                    type: boolean
                    default: true
                - name: label
                  in: query
                  required: false
                  schema:
                    type: string
                    default: "all"
              responses:
                "200":
                  description: OK
        """;

    private const string StringFormatDefaultsYaml = """
        openapi: "3.0.0"
        info:
          title: Test API
          version: "1.0.0"
        paths:
          /items:
            get:
              operationId: listItems
              parameters:
                - name: correlationId
                  in: query
                  required: false
                  schema:
                    type: string
                    format: uuid
                    default: "00000000-0000-0000-0000-000000000001"
                - name: since
                  in: query
                  required: false
                  schema:
                    type: string
                    format: date
                    default: "2024-01-01"
              responses:
                "200":
                  description: OK
        """;

    private const string NoDefaultYaml = """
        openapi: "3.0.0"
        info:
          title: Test API
          version: "1.0.0"
        paths:
          /items:
            get:
              operationId: listItems
              parameters:
                - name: pageSize
                  in: query
                  required: false
                  schema:
                    type: integer
              responses:
                "200":
                  description: OK
        """;

    private const string RequiredStringQueryYaml = """
        openapi: "3.0.0"
        info:
          title: Test API
          version: "1.0.0"
        paths:
          /items:
            get:
              operationId: listItems
              parameters:
                - name: secret-key
                  in: query
                  required: true
                  schema:
                    type: string
              responses:
                "200":
                  description: OK
        """;

    private const string EmailAndUriYaml = """
        openapi: "3.0.0"
        info:
          title: Test API
          version: "1.0.0"
        paths:
          /users:
            get:
              operationId: listUsers
              parameters:
                - name: email
                  in: query
                  required: false
                  schema:
                    type: string
                    format: email
                - name: website
                  in: query
                  required: false
                  schema:
                    type: string
                    format: uri
              responses:
                "200":
                  description: OK
        """;

    private const string EmailAndUriDtoYaml = """
        openapi: "3.0.0"
        info:
          title: Test API
          version: "1.0.0"
        paths:
          /users:
            post:
              operationId: createUser
              requestBody:
                required: true
                content:
                  application/json:
                    schema:
                      $ref: '#/components/schemas/CreateUserRequest'
              responses:
                "201":
                  description: Created
        components:
          schemas:
            CreateUserRequest:
              type: object
              required:
                - email
                - website
              properties:
                email:
                  type: string
                  format: email
                website:
                  type: string
                  format: uri
        """;

    private const string HeaderCasingYaml = """
        openapi: "3.0.0"
        info:
          title: Test API
          version: "1.0.0"
        paths:
          /items:
            get:
              operationId: listItems
              parameters:
                - name: X-Correlation-Id
                  in: header
                  required: false
                  schema:
                    type: string
                - name: X-Request-Id
                  in: header
                  required: true
                  schema:
                    type: string
              responses:
                "200":
                  description: OK
        """;

    private const string HeaderDefaultYaml = """
        openapi: "3.0.0"
        info:
          title: Test API
          version: "1.0.0"
        paths:
          /items:
            get:
              operationId: listItems
              parameters:
                - name: X-Api-Version
                  in: header
                  required: false
                  schema:
                    type: string
                    default: "v1"
              responses:
                "200":
                  description: OK
        """;

    private const string InvalidDateDefaultYaml = """
        openapi: "3.0.0"
        info:
          title: Test API
          version: "1.0.0"
        paths:
          /items:
            get:
              operationId: listItems
              parameters:
                - name: since
                  in: query
                  required: false
                  schema:
                    type: string
                    format: date
                    default: "2024-99-99"
              responses:
                "200":
                  description: OK
        """;

    private const string SpecialCharsDefaultYaml = """
        openapi: "3.0.0"
        info:
          title: Test API
          version: "1.0.0"
        paths:
          /items:
            get:
              operationId: listItems
              parameters:
                - name: label
                  in: query
                  required: false
                  schema:
                    type: string
                    default: "hello\tworld"
              responses:
                "200":
                  description: OK
        """;

    // ── JSON fixtures ─────────────────────────────────────────────────────

    private const string DefaultValuesJson = """
        {
          "openapi": "3.0.0",
          "info": { "title": "Test API", "version": "1.0.0" },
          "paths": {
            "/search": {
              "get": {
                "operationId": "search",
                "parameters": [
                  {
                    "name": "pageSize",
                    "in": "query",
                    "required": false,
                    "schema": { "type": "integer", "default": 20 }
                  },
                  {
                    "name": "active",
                    "in": "query",
                    "required": false,
                    "schema": { "type": "boolean", "default": true }
                  },
                  {
                    "name": "label",
                    "in": "query",
                    "required": false,
                    "schema": { "type": "string", "default": "all" }
                  }
                ],
                "responses": { "200": { "description": "OK" } }
              }
            }
          }
        }
        """;

    // ── #24: Default value tests (YAML) ──────────────────────────────────

    [TestCase("3.0.3", "'2'", "Value10")]
    [TestCase("3.1.0", "'2'", "Value2")]
    [TestCase("3.0.3", "null", "Value10")]
    [TestCase("3.0.3", "2", "Value10")]
    [TestCase("3.1.0", "!!str 2", "Value2")]
    [TestCase("3.1.0", "2", null, "authored number")]
    [TestCase("3.1.0", "null", null, "null, array and object defaults")]
    public void Referenced_enum_header_default_respects_schema_version(string version, string value, string? expected, string? error = null)
    {
        const string document = """
            openapi: VERSION
            paths:
              /search:
                get:
                  operationId: search
                  parameters:
                    - name: X-Level
                      in: header
                      schema: { $ref: '#/components/schemas/Level', default: VALUE }
                  responses:
                    '204': { description: OK }
            components:
              schemas:
                Level: { type: string, enum: ['2', '10'], default: '10' }
            """;

        var (result, compilation) = GeneratorTestHelper.RunGenerator("", [("openapi.yaml", document.Replace("VERSION", version).Replace("VALUE", value))]);

        if (expected is null)
        {
            Assert.That(result.Diagnostics.Single(d => d.Id == "MOA034").GetMessage(), Does.Contain(error!));
            return;
        }

        Assert.That(result.Diagnostics.Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error), Is.Empty);
        Assert.That(GeneratorTestHelper.GetCompilationErrors(compilation), Is.Empty);
        Assert.That(GeneratorTestHelper.GetGeneratedSource(result, "SearchEndpointBase.g.cs"),
            Does.Contain($"XLevel {{ get; init; }} = global::TestProject.Openapi.Contracts.Level.{expected};"));
    }

    [TestCase("\"10\"", null)]
    [TestCase("\"Value10\"", "not an authored enum value")]
    [TestCase("10", "authored number")]
    [TestCase("null", "null, array and object defaults")]
    [TestCase("[]", "null, array and object defaults")]
    public void Referenced_enum_default_must_match_an_authored_value_in_JSON(string value, string? error)
    {
        const string document = """
            {
              "openapi": "3.1.0",
              "paths": {"/search": {"get": {
                "operationId": "search",
                "parameters": [{"name": "level", "in": "query", "schema": {
                  "$ref": "#/components/schemas/Level", "default": VALUE
                }}],
                "responses": {"204": {"description": "OK"}}
              }}},
              "components": {"schemas": {"Level": {"type": "string", "enum": ["2", "10"]}}}
            }
            """;

        var (result, compilation) = GeneratorTestHelper.RunGenerator("", [("openapi.json", document.Replace("VALUE", value))]);
        var defaults = result.Diagnostics.Where(d => d.Id == "MOA034").ToArray();
        if (error is not null)
        {
            Assert.That(defaults.Single().GetMessage(), Does.Contain("'level'").And.Contain(error));
            return;
        }

        Assert.That(defaults, Is.Empty);
        Assert.That(GeneratorTestHelper.GetCompilationErrors(compilation), Is.Empty);
        Assert.That(GeneratorTestHelper.GetGeneratedSource(result, "SearchEndpointBase.g.cs"),
            Does.Contain("Level { get; init; } = global::TestProject.Openapi.Contracts.Level.Value10;"));
    }

    [TestCase("number", "float", "1e20", "1E+20f")]
    [TestCase("number", "float", "'1e20'", null)]
    [TestCase("number", "float", "1e100", null)]
    [TestCase("boolean", "ignored", "true", "true")]
    [TestCase("boolean", "ignored", "'true'", null)]
    [TestCase("string", "ignored", "false", null)]
    [TestCase("string", "date-time", "'2026-01-01T00:00:00Z'", null)]
    public void Referenced_scalar_default_must_fit_its_clr_type(string type, string format, string value, string? expected)
    {
        var document = $$"""
            openapi: 3.0.3
            paths:
              /search:
                get:
                  operationId: search
                  parameters:
                    - name: value
                      in: query
                      schema: { $ref: '#/components/schemas/Value' }
                  responses:
                    '204': { description: OK }
            components:
              schemas:
                Value: { type: {{type}}, format: {{format}}, default: {{value}} }
            """;

        var (result, compilation) = GeneratorTestHelper.RunGenerator("", [("openapi.yaml", document)]);
        if (expected is null)
        {
            Assert.That(result.Diagnostics.Any(d => d.Id == "MOA034"), Is.True);
            return;
        }

        Assert.That(GeneratorTestHelper.GetCompilationErrors(compilation), Is.Empty);
        Assert.That(GeneratorTestHelper.GetGeneratedSource(result, "SearchEndpointBase.g.cs"),
            Does.Contain($"Value {{ get; init; }} = {expected};"));
    }

    [TestCase("yaml", "2", "Value2")]
    [TestCase("json", "2", "Value2")]
    [TestCase("yaml", "10", "Value10")]
    [TestCase("json", "10", "Value10")]
    [TestCase("yaml", "INVALID", null)]
    [TestCase("json", "INVALID", null)]
    [TestCase("yaml", "NULL", null)]
    [TestCase("json", "NULL", null)]
    public void Nullable_parameter_uses_the_canonical_enums_type_and_nearest_authored_default(
        string format, string value, string? expected)
    {
        const string yaml = """
                openapi: 3.1.0
                paths:
                  /search:
                    get:
                      operationId: search
                      parameters:
                        - name: level
                          in: query
                          schema:
                            anyOf:
                              - $ref: '#/components/schemas/Alias'
                              - type: 'null'
                            DEFAULT
                      responses:
                        '204': { description: OK }
                components:
                  schemas:
                    Alias: { $ref: '#/components/schemas/Level' }
                    Level: { type: string, enum: ['2', '10'], default: '10' }
                """;
        const string json = """
                {
                  "openapi": "3.1.0",
                  "paths": {"/search": {"get": {
                    "operationId": "search",
                    "parameters": [{"name": "level", "in": "query", "schema": {
                      "anyOf": [{"$ref": "#/components/schemas/Alias"}, {"type": "null"}] DEFAULT
                    }}],
                    "responses": {"204": {"description": "OK"}}
                  }}},
                  "components": {"schemas": {
                    "Alias": {"$ref": "#/components/schemas/Level"},
                    "Level": {"type": "string", "enum": ["2", "10"], "default": "10"}
                  }}
                }

                """;

        var document = (format, value) switch
        {
            ("json", "10") => json.Replace("DEFAULT", ""),
            ("json", "INVALID") => json.Replace("DEFAULT", ", \"default\": 2"),
            ("json", "NULL") => json.Replace("DEFAULT", ", \"default\": null"),
            ("json", _) => json.Replace("DEFAULT", ", \"default\": \"2\""),
            (_, "10") => yaml.Replace("DEFAULT", ""),
            (_, "INVALID") => yaml.Replace("DEFAULT", "default: 2"),
            (_, "NULL") => yaml.Replace("DEFAULT", "default: null"),
            _ => yaml.Replace("DEFAULT", "default: '2'"),
        };
        var (result, compilation) = GeneratorTestHelper.RunGenerator("", [($"openapi.{format}", document)]);
        if (expected is null)
        {
            Assert.That(result.Diagnostics.Single(d => d.Id == "MOA034").GetMessage(),
                Does.Contain(value == "NULL" ? "null, array and object" : "authored number"));
            return;
        }

        Assert.That(GeneratorTestHelper.GetCompilationErrors(compilation), Is.Empty);
        Assert.That(GeneratorTestHelper.GetGeneratedSource(result, "SearchEndpointBase.g.cs"),
            Does.Contain($"global::TestProject.Openapi.Contracts.Level? Level {{ get; init; }} = global::TestProject.Openapi.Contracts.Level.{expected};"));
    }

    [Test]
    public void A_referenced_multiline_default_generates_an_escaped_CSharp_literal()
    {
        const string contract = """
            openapi: 3.0.3
            paths:
              /search:
                get:
                  operationId: search
                  parameters:
                    - name: text
                      in: query
                      schema: { $ref: '#/components/schemas/Text' }
                  responses:
                    '204': { description: OK }
            components:
              schemas:
                Text:
                  type: string
                  default: |-
                    "quoted" \path
                    second line
            """;
        var (result, compilation) = GeneratorTestHelper.RunGenerator("", [("openapi.yaml", contract)]);

        Assert.That(GeneratorTestHelper.GetCompilationErrors(compilation), Is.Empty);
        Assert.That(GeneratorTestHelper.GetGeneratedSource(result, "SearchEndpointBase.g.cs"),
            Does.Contain("""Text { get; init; } = "\"quoted\" \\path\nsecond line";"""));
    }

    [TestCase("query", "type: integer, format: int64, minimum: 9007199254740992.1", "9007199254740992", "minimum")]
    [TestCase("header", "type: string, minLength: 3", "'ab'", "minLength")]
    [TestCase("cookie", "type: string, maxLength: 3", "'abcd'", "maxLength")]
    [TestCase("query", "type: string, format: email", "'not-an-address'", "email")]
    [TestCase("query", "type: string, format: uri", "'relative-path'", "uri")]
    public void Referenced_default_must_satisfy_effective_constraints(string location, string schema, string value, string keyword)
    {
        var document = $$"""
            openapi: 3.1.0
            paths:
              /search:
                get:
                  operationId: search
                  parameters:
                    - name: value
                      in: {{location}}
                      schema: { $ref: '#/components/schemas/Alias', default: {{value}} }
                  responses:
                    '204': { description: OK }
            components:
              schemas:
                Alias: { anyOf: [{ $ref: '#/components/schemas/Value' }, { type: 'null' }] }
                Value: { {{schema}} }
            """;

        var (result, _) = GeneratorTestHelper.RunGenerator("", [("openapi.yaml", document)]);
        Assert.That(result.Diagnostics.Where(d => d.Id == "MOA034").Select(d => d.GetMessage()),
            Has.Some.Contains(keyword));
    }

    [Test]
    public void Cookie_arrays_report_an_actionable_diagnostic()
    {
        const string document = """
            openapi: 3.0.3
            paths:
              /search:
                get:
                  operationId: search
                  parameters:
                    - name: item-ids
                      in: cookie
                      schema: { type: array, items: { type: integer } }
                  responses:
                    '204': { description: OK }
            """;

        var (result, _) = GeneratorTestHelper.RunGenerator("", [("openapi.yaml", document)]);

        Assert.That(result.Diagnostics.Single(d => d.Id == "MOA035").GetMessage(),
            Does.Contain("item-ids").And.Contain("scalar schema"));
    }

    [TestCase(false, false)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(true, true)]
    public void Cookie_parser_discovery_follows_mapped_aliases(bool split, bool supported)
    {
        const string document = """
            openapi: 3.0.3
            paths:
              /search:
                get:
                  operationId: search
                  parameters:
                    - name: item-id
                      in: cookie
                      schema: { $ref: '#/components/schemas/ItemIdAlias' }
                  responses:
                    '204': { description: OK }
            components:
              schemas:
                ItemIdAlias: { $ref: '#/components/schemas/ItemId' }
                ItemId: { $ref: '#/components/schemas/IdText' }
                IdText: { type: string, minLength: 8 }
            """;
        var provider = supported ? "System.IFormatProvider provider, " : "";
        var domainType = $$"""
            namespace Domain;
            public struct Id
            {
                public static bool TryParse(string raw, {{provider}}out Id value)
                {
                    value = default;
                    return false;
                }
            }
            """;
        var files = new[] { ("openapi.yaml", document) };
        var library = new Dictionary<string, string> { ["OutputType"] = "Library" };
        var (result, compilation) = GeneratorTestHelper.RunGenerator(domainType, files,
            rootNamespace: "Dto", globalProperties: library,
            itemMetadata: split ? new Dictionary<string, string> { ["MinimalOpenApiGenerate"] = "Contracts" } : null,
            typeMappings: [(null, "ItemId", "Domain.Id")]);

        MetadataReference[] referencedContracts = [];
        if (split)
        {
            Assert.That(result.Diagnostics.Any(d => d.Id == "MOA035"), Is.False);
            var contractsReference = GeneratorTestHelper.WithFrameworkReferences(compilation).ToMetadataReference();
            referencedContracts = [contractsReference];
            (result, compilation) = GeneratorTestHelper.RunGenerator("", files,
                rootNamespace: "Api", globalProperties: library, additionalReferences: referencedContracts,
                itemMetadata: new Dictionary<string, string> { ["MinimalOpenApiGenerate"] = "Endpoints" });
        }

        if (supported)
        {
            Assert.That(GeneratorTestHelper.WithFrameworkReferences(compilation, referencedContracts).GetDiagnostics()
                .Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
            Assert.That(result.Diagnostics.Select(d => d.Id), Has.None.EqualTo("MOA035"));
            var mapping = GeneratorTestHelper.GetGeneratedSource(result, "EndpointMapping.g.cs");
            Assert.That(mapping, Does.Contain("out global::Domain.Id parsed").And.Not.Contain("StringLength"));
        }
        else
        {
            Assert.That(result.Diagnostics.Single(d => d.Id == "MOA035").GetMessage(),
                Does.Contain("item-id").And.Contain("TryParse(string, IFormatProvider, out T)"));
        }
    }

    [Test]
    public void IntegerQueryParameter_WithDefault_EmitsInitializer()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", DefaultValuesYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "SearchEndpointBase.g.cs");

        Assert.That(source, Does.Contain("PageSize { get; init; } = 20;"));
    }

    [Test]
    public void Int64QueryParameter_WithDefault_EmitsLongSuffixInitializer()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", DefaultValuesYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "SearchEndpointBase.g.cs");

        Assert.That(source, Does.Contain("Page { get; init; } = 1L;"));
    }

    [Test]
    public void NumberQueryParameter_WithDefault_EmitsDoubleInitializer()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", DefaultValuesYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "SearchEndpointBase.g.cs");

        Assert.That(source, Does.Contain("Ratio { get; init; } = 0.5;"));
    }

    [Test]
    public void FloatQueryParameter_WithDefault_EmitsFloatInitializer()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", DefaultValuesYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "SearchEndpointBase.g.cs");

        Assert.That(source, Does.Contain("Score { get; init; } = 1.5f;"));
    }

    [Test]
    public void BooleanQueryParameter_WithDefault_EmitsLiteralInitializer()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", DefaultValuesYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "SearchEndpointBase.g.cs");

        Assert.That(source, Does.Contain("Active { get; init; } = true;"));
    }

    [Test]
    public void StringQueryParameter_WithDefault_EmitsStringLiteralInitializer()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", DefaultValuesYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "SearchEndpointBase.g.cs");

        Assert.That(source, Does.Contain("Label { get; init; } = \"all\";"));
    }

    [Test]
    public void UuidQueryParameter_WithDefault_EmitsGuidParseInitializer()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", StringFormatDefaultsYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "ListItemsEndpointBase.g.cs");

        Assert.That(source, Does.Contain("CorrelationId { get; init; } = global::System.Guid.Parse("));
    }

    [Test]
    public void DateQueryParameter_WithDefault_EmitsDateOnlyConstructorInitializer()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", StringFormatDefaultsYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "ListItemsEndpointBase.g.cs");

        // Emits a constructor call to avoid runtime parse errors in the generated code.
        Assert.That(source, Does.Contain("Since { get; init; } = new global::System.DateOnly(2024, 1, 1);"));
    }

    [Test]
    public void HeaderParameter_WithDefault_EmitsStringLiteralInitializer()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", HeaderDefaultYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "ListItemsEndpointBase.g.cs");

        Assert.That(source, Does.Contain("XApiVersion { get; init; } = \"v1\";"));
    }

    [Test]
    public void QueryParameter_WithNoDefault_EmitsNoInitializer()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", NoDefaultYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "ListItemsEndpointBase.g.cs");

        Assert.That(source, Does.Contain("PageSize { get; init; }"));
        Assert.That(source, Does.Not.Contain("PageSize { get; init; } ="));
    }

    [Test]
    public void RequiredNonNullableQueryParameter_UsesDefaultForgivingInitializer()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", RequiredStringQueryYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "ListItemsEndpointBase.g.cs");

        Assert.That(source, Does.Contain("public string SecretKey { get; init; } = default!;"));
    }

    [Test]
    public void DateQueryParameter_WithInvalidDefault_EmitsNoInitializer()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", InvalidDateDefaultYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "ListItemsEndpointBase.g.cs");

        // "2024-99-99" passes a shape check but is not a valid calendar date;
        // the generator must not emit an initializer that would throw at runtime.
        Assert.That(source, Does.Not.Contain("Since { get; init; } ="));
    }

    [Test]
    public void StringDefaultWithControlCharacters_EmitsEscapedLiteral()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", SpecialCharsDefaultYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "ListItemsEndpointBase.g.cs");

        // The raw default contains a tab; it must appear as \t in the generated literal.
        Assert.That(source, Does.Contain("\\t"));
        Assert.That(source, Does.Not.Contain("\t")); // no literal tab inside the string literal
    }

    // ── #24: Default value tests (JSON) ──────────────────────────────────

    [Test]
    public void JsonParser_IntegerParameter_WithDefault_EmitsInitializer()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.json", DefaultValuesJson)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "SearchEndpointBase.g.cs");

        Assert.That(source, Does.Contain("PageSize { get; init; } = 20;"));
    }

    [Test]
    public void JsonParser_BooleanParameter_WithDefault_EmitsInitializer()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.json", DefaultValuesJson)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "SearchEndpointBase.g.cs");

        Assert.That(source, Does.Contain("Active { get; init; } = true;"));
    }

    [Test]
    public void JsonParser_StringParameter_WithDefault_EmitsInitializer()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.json", DefaultValuesJson)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "SearchEndpointBase.g.cs");

        Assert.That(source, Does.Contain("Label { get; init; } = \"all\";"));
    }

    // ── #27: EmailAddress / Url attribute tests ───────────────────────────

    [Test]
    public void StringParameter_WithEmailFormat_EmitsEmailAddressAttribute()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", EmailAndUriYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "ListUsersEndpointBase.g.cs");

        Assert.That(source, Does.Contain("[global::System.ComponentModel.DataAnnotations.EmailAddress]"));
    }

    [Test]
    public void StringParameter_WithUriFormat_EmitsUrlAttribute()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", EmailAndUriYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "ListUsersEndpointBase.g.cs");

        Assert.That(source, Does.Contain("[global::System.ComponentModel.DataAnnotations.Url]"));
    }

    [Test]
    public void DtoProperty_WithEmailFormat_EmitsEmailAddressAttribute()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", EmailAndUriDtoYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(source, Does.Contain("[global::System.ComponentModel.DataAnnotations.EmailAddress]"));
    }

    [Test]
    public void DtoProperty_WithUriFormat_EmitsUrlAttribute()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", EmailAndUriDtoYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(source, Does.Contain("[global::System.ComponentModel.DataAnnotations.Url]"));
    }

    [Test]
    public void StringParameter_WithNoFormat_DoesNotEmitEmailOrUrlAttribute()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", NoDefaultYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "ListItemsEndpointBase.g.cs");

        Assert.That(source, Does.Not.Contain("EmailAddress"));
        Assert.That(source, Does.Not.Contain("[global::System.ComponentModel.DataAnnotations.Url]"));
    }

    // ── #30: Header parameter casing tests ───────────────────────────────

    [Test]
    public void HeaderParameter_PreservesExactDeclaredNameInFromHeaderAttribute()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", HeaderCasingYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "ListItemsEndpointBase.g.cs");

        // The exact OpenAPI-declared name must appear in the [FromHeader] attribute.
        Assert.That(source, Does.Contain("[global::Microsoft.AspNetCore.Mvc.FromHeader(Name = \"X-Correlation-Id\")]"));
        Assert.That(source, Does.Contain("[global::Microsoft.AspNetCore.Mvc.FromHeader(Name = \"X-Request-Id\")]"));
    }

    [Test]
    public void HeaderParameter_PropertyNameIsPascalCase()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", HeaderCasingYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "ListItemsEndpointBase.g.cs");

        // The C# property name is PascalCase; the binding Name preserves the original.
        Assert.That(source, Does.Contain("XCorrelationId { get; init; }"));
        Assert.That(source, Does.Contain("XRequestId { get; init; }"));
    }

    [Test]
    public void HeaderParameter_RequiredAndOptional_TypingIsCorrect()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", HeaderCasingYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "ListItemsEndpointBase.g.cs");

        // X-Correlation-Id is optional → string?
        Assert.That(source, Does.Contain("public string? XCorrelationId"));
        // X-Request-Id is required and non-nullable.
        Assert.That(source, Does.Contain("public string XRequestId { get; init; } = default!;"));
    }
}