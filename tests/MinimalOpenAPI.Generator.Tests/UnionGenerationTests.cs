using Microsoft.CodeAnalysis;

namespace MinimalOpenAPI.Generator.Tests;

[TestFixture]
public sealed class UnionGenerationTests
{
    [TestCase("oneOf")]
    [TestCase("anyOf")]
    public void Missing_json_union_reference_reports_MOA026_only_for_the_union_document(string keyword)
    {
        var spec = $$"""
            openapi: "3.1.0"
            components:
              schemas:
                Value:
                  {{keyword}}:
                    - type: integer
                    - type: boolean
            """;
        const string ordinarySpec = """
            openapi: "3.1.0"
            components:
              schemas:
                Plain:
                  type: object
                  properties:
                    name: { type: string }
            """;

        var (result, _) = GeneratorTestHelper.RunGenerator("", [("unions.yaml", spec), ("ordinary.yaml", ordinarySpec)]);

        var diagnostic = result.Diagnostics.Single();
        Assert.That(diagnostic.Id, Is.EqualTo("MOA026"));
        Assert.That(diagnostic.Severity, Is.EqualTo(Microsoft.CodeAnalysis.DiagnosticSeverity.Error));
        Assert.That(diagnostic.Location.GetLineSpan().Path, Is.EqualTo("unions.yaml"));
        Assert.That(diagnostic.GetMessage(), Does.Contain("System.Text.Json 11"));
        Assert.That(GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs"), Does.Contain("record Plain"));
        Assert.That(result.GeneratedTrees.Select(tree => tree.FilePath),
            Has.None.Contains("unions").And.None.EndsWith("UnionPolyfills.g.cs"));
    }

    [Test]
    public void Json_primitive_oneOf_emits_a_native_union()
    {
        const string spec = """
            {
              "openapi": "3.1.0",
              "components": {
                "schemas": {
                  "Primitive": {
                    "oneOf": [
                      {"type": "integer"},
                      {"type": "boolean"}
                    ]
                  }
                }
              }
            }
            """;

        var (result, _) = RunGenerator(spec, "openapi.json");
        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(source, Does.Contain("public union Primitive(int, bool);"));
        Assert.That(source, Does.Contain("[global::System.Text.Json.Serialization.JsonUnion]"));
        Assert.That(source, Does.Not.Contain("JsonUnionTypeStructuralClassifier"));
        Assert.That(result.Diagnostics.Any(diagnostic => diagnostic.Id == "MOA025"), Is.False);
        Assert.That(result.GeneratedTrees.Any(source => source.FilePath.EndsWith("UnionPolyfills.g.cs", StringComparison.Ordinal)), Is.True);
    }

    [Test]
    public void Yaml_object_anyOf_emits_a_structural_classifier()
    {
        const string spec = """
            openapi: 3.1.0
            components:
              schemas:
                Cat:
                  type: object
                  required: [lives]
                  properties:
                    lives: { type: integer }
                Dog:
                  type: object
                  required: [breed]
                  properties:
                    breed: { type: string }
                Pet:
                  anyOf:
                    - $ref: '#/components/schemas/Cat'
                    - $ref: '#/components/schemas/Dog'
            """;

        var (result, _) = RunGenerator(spec, "openapi.yaml");
        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(source, Does.Contain("[global::System.Text.Json.Serialization.JsonUnion(TypeClassifier = typeof(global::System.Text.Json.Serialization.JsonUnionTypeStructuralClassifier))]"));
        Assert.That(source, Does.Contain("public union Pet(Cat, Dog);"));
        Assert.That(result.Diagnostics.Any(diagnostic => diagnostic.Id == "MOA025"), Is.False);
    }

    [Test]
    public void Json_discriminator_emits_authored_values_and_target_types()
    {
        const string spec = """
            {
              "openapi": "3.1.0",
              "components": {
                "schemas": {
                  "Cat": {
                    "type": "object",
                    "properties": {"kind": {"type": "string"}, "lives": {"type": "integer"}}
                  },
                  "Dog": {
                    "type": "object",
                    "properties": {"kind": {"type": "string"}, "breed": {"type": "string"}}
                  },
                  "Pet": {
                    "oneOf": [
                      {"$ref": "#/components/schemas/Cat"},
                      {"$ref": "#/components/schemas/Dog"}
                    ],
                    "discriminator": {
                      "propertyName": "kind",
                      "mapping": {
                        "feline": "#/components/schemas/Cat",
                        "canine": "#/components/schemas/Dog"
                      }
                    }
                  }
                }
              }
            }
            """;

        var (result, _) = RunGenerator(spec, "openapi.json");
        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(source, Does.Contain("public union Pet(Cat, Dog);"));
        Assert.That(source, Does.Contain("\"feline\" => typeof(Cat)"));
        Assert.That(source, Does.Contain("\"canine\" => typeof(Dog)"));
        Assert.That(source, Does.Contain("ValueTextEquals(\"kind\"u8)"));
        Assert.That(result.Diagnostics.Any(diagnostic => diagnostic.Id == "MOA025"), Is.False);
    }

    [Test]
    public void Every_enum_keeps_its_authored_values_on_the_wire_whether_or_not_a_union_reads_it()
    {
        // #141: an enum's wire format does not depend on union participation. Discriminator enums,
        // other inline enums and unrelated component enums all name their authored values.
        const string spec = """
            openapi: 3.1.0
            components:
              schemas:
                Cat:
                  type: object
                  properties:
                    kind: { type: string, enum: [house-cat] }
                    coat: { type: string, enum: [short-hair] }
                Dog:
                  type: object
                  properties:
                    kind: { type: string, enum: [sea-dog] }
                Size: { type: string, enum: [x-large] }
                Pet:
                  oneOf:
                    - $ref: '#/components/schemas/Cat'
                    - $ref: '#/components/schemas/Dog'
                  discriminator:
                    propertyName: kind
                    mapping: { house-cat: '#/components/schemas/Cat', sea-dog: '#/components/schemas/Dog' }
            """;

        var (result, _) = RunGenerator(spec, "openapi.yaml");
        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(source, Does.Contain("[JsonStringEnumMemberName(\"house-cat\")]"));
        Assert.That(source, Does.Contain("[JsonStringEnumMemberName(\"sea-dog\")]"));
        Assert.That(source, Does.Contain("[JsonStringEnumMemberName(\"short-hair\")]"));
        Assert.That(source, Does.Contain("[JsonStringEnumMemberName(\"x-large\")]"));
        Assert.That(source, Does.Contain("CodecEnumJsonConverter<global::TestProject.Openapi.Contracts.CatCoat, "));
        Assert.That(source, Does.Contain("CodecEnumJsonConverter<global::TestProject.Openapi.Contracts.Size, "));
        Assert.That(result.Diagnostics.Any(diagnostic => diagnostic.Id == "MOA025"), Is.False);
    }

    [Test]
    public void Inline_union_inside_array_property_generates_a_named_type()
    {
        const string spec = """
            openapi: "3.1.0"
            components:
              schemas:
                Container:
                  type: object
                  properties:
                    value:
                      type: array
                      items:
                        oneOf:
                          - type: boolean
                          - type: integer
            """;

        var (result, _) = RunGenerator(spec, "openapi.yaml");

        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");
        Assert.That(result.Diagnostics, Is.Empty);
        Assert.That(source, Does.Contain("public union ContainerValueItemUnion(bool, int);"));
        Assert.That(source, Does.Contain("ContainerValueItemUnion[]? Value"));
    }

    [Test]
    public void Parameter_reference_to_union_reports_binding_diagnostic()
    {
        const string spec = """
            openapi: 3.1.0
            paths:
              /search:
                get:
                  operationId: search
                  parameters:
                    - $ref: '#/components/parameters/Term'
                  responses:
                    '204': { description: OK }
            components:
              parameters:
                Term:
                  name: term
                  in: query
                  schema:
                    $ref: '#/components/schemas/Value'
              schemas:
                Value:
                  oneOf:
                    - type: boolean
                    - type: integer
            """;

        var (result, _) = RunGenerator(spec, "openapi.yaml");
        var message = result.Diagnostics.Single(diagnostic => diagnostic.Id == "MOA025").GetMessage();
        Assert.That(message, Does.Contain("operations/search/parameters/term").And.Contain("only supported in application/json request and response bodies"));
    }

    [TestCase("openapi.yaml")]
    [TestCase("openapi.json")]
    public void Union_alongside_reference_is_not_discarded(string fileName)
    {
        const string spec = """
            {
              "openapi": "3.1.0",
              "components": {
                "schemas": {
                  "Target": {"type": "object"},
                  "Value": {
                    "$ref": "#/components/schemas/Target",
                    "oneOf": [{"type": "integer"}, {"type": "boolean"}]
                  }
                }
              }
            }
            """;

        var (result, _) = RunGenerator(spec, fileName);
        var message = result.Diagnostics.Single(diagnostic => diagnostic.Id == "MOA025").GetMessage();
        Assert.That(message, Does.Contain("$ref").And.Contain("components/schemas/Value"));
    }

    [TestCase("Ignore", "EnvelopeValueUnion", "EnvelopeValueUnion")]
    [TestCase("Auto", "EnvelopeRequestValueUnion", "EnvelopeResponseValueUnion")]
    [TestCase("Split", "EnvelopeRequestValueUnion", "EnvelopeResponseValueUnion")]
    public void Inline_union_uses_directional_case_records(string mode, string requestType, string responseType)
    {
        const string spec = """
            openapi: 3.1.0
            paths:
              /echo:
                post:
                  operationId: echo
                  requestBody:
                    content:
                      application/json:
                        schema: { $ref: '#/components/schemas/Envelope' }
                  responses:
                    '200':
                      description: OK
                      content:
                        application/json:
                          schema: { $ref: '#/components/schemas/Envelope' }
            components:
              schemas:
                Envelope:
                  type: object
                  properties:
                    value:
                      oneOf:
                        - type: object
                          required: [name]
                          properties:
                            name: { type: string }
                            id: { type: integer, readOnly: true }
                        - type: object
                          required: [code]
                          properties:
                            code: { type: integer }
            """;

        var (result, _) = GeneratorTestHelper.RunGenerator("", [("openapi.yaml", spec)], readWriteSchemaHandling: mode, includeJsonUnionReference: true);
        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");
        Assert.That(result.Diagnostics.Any(diagnostic => diagnostic.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error), Is.False);
        foreach (var typeName in new[] { requestType, responseType }.Distinct())
            Assert.That(source, Does.Contain($"public union {typeName}({typeName}Case1, {typeName}Case2);"));

        var requestCase = source.Split($"public sealed record {requestType}Case1", StringSplitOptions.None)[1].Split('}')[0..2];
        var responseCase = source.Split($"public sealed record {responseType}Case1", StringSplitOptions.None)[1].Split('}')[0..2];
        Assert.That(requestCase[1].Contains("Id", StringComparison.Ordinal), Is.EqualTo(mode == "Ignore"));
        Assert.That(responseCase[1], Does.Contain("Id"));
    }

    [Test]
    public void Ambiguous_object_alternatives_report_MOA025()
    {
        const string spec = """
            openapi: "3.1.0"
            components:
              schemas:
                Cat:
                  type: object
                  properties:
                    name: { type: string }
                Dog:
                  type: object
                  properties:
                    name: { type: string }
                Pet:
                  oneOf:
                    - $ref: '#/components/schemas/Cat'
                    - $ref: '#/components/schemas/Dog'
            """;

        var (result, _) = RunGenerator(spec, "openapi.yaml");

        Assert.That(result.Diagnostics.Single(diagnostic => diagnostic.Id == "MOA025").GetMessage(),
            Does.Contain("distinct required properties or an authored discriminator mapping"));
        Assert.That(result.GeneratedTrees.Any(source => source.FilePath.EndsWith("Dtos.g.cs", StringComparison.Ordinal)), Is.False);
    }

    [Test]
    public void String_and_number_alternatives_report_MOA025()
    {
        const string spec = """
            {
              "openapi": "3.1.0",
              "components": {
                "schemas": {
                  "Value": {
                    "anyOf": [
                      {"type": "string"},
                      {"type": "integer"}
                    ]
                  }
                }
              }
            }
            """;

        var (result, _) = RunGenerator(spec, "openapi.json");

        Assert.That(result.Diagnostics.Single(diagnostic => diagnostic.Id == "MOA025").GetMessage(),
            Does.Contain("ambiguous under ASP.NET Core JSON web defaults"));
        Assert.That(result.GeneratedTrees.Any(source => source.FilePath.EndsWith("Dtos.g.cs", StringComparison.Ordinal)), Is.False);
    }

    [Test]
    public void Nested_union_alternatives_report_MOA025_before_emitting_contracts()
    {
        const string spec = """
            openapi: "3.1.0"
            components:
              schemas:
                Inner:
                  anyOf:
                    - type: integer
                    - type: boolean
                Outer:
                  oneOf:
                    - $ref: '#/components/schemas/Inner'
                    - type: object
            """;

        var (result, _) = RunGenerator(spec, "openapi.yaml");

        Assert.That(result.Diagnostics.Single(diagnostic => diagnostic.Id == "MOA025").GetMessage(),
            Does.Contain("nested union alternatives are not supported"));
        Assert.That(result.GeneratedTrees.Any(source => source.FilePath.EndsWith("Dtos.g.cs", StringComparison.Ordinal)), Is.False);
    }

    [Test]
    public void Nullable_union_schema_reports_MOA025()
    {
        const string spec = """
            openapi: "3.1.0"
            components:
              schemas:
                NullableValue:
                  nullable: true
                  oneOf:
                    - type: integer
                    - type: boolean
            """;

        var (result, _) = RunGenerator(spec, "openapi.yaml");

        Assert.That(result.Diagnostics.Single(diagnostic => diagnostic.Id == "MOA025").GetMessage(),
            Does.Contain("nullable union schemas are not supported"));
    }

    [Test]
    public void Scalar_union_with_discriminator_reports_MOA025()
    {
        const string spec = """
            openapi: "3.1.0"
            components:
              schemas:
                Value:
                  anyOf:
                    - type: integer
                    - type: boolean
                  discriminator:
                    propertyName: kind
            """;

        var (result, _) = RunGenerator(spec, "openapi.yaml");

        Assert.That(result.Diagnostics.Single(diagnostic => diagnostic.Id == "MOA025").GetMessage(),
            Does.Contain("discriminators are only supported for object alternatives"));
    }

    private const string DomainTypes = """
        namespace Domain
        {
            public sealed record Money(decimal Amount);
            public enum Status { Active, Closed }
            public sealed record Shape(string Kind);
        }
        """;

    [Test]
    public void Object_alternative_mapped_with_MinimalOpenApiType_uses_the_existing_clr_type()
    {
        const string spec = """
            openapi: "3.1.0"
            components:
              schemas:
                Money:
                  type: object
                  required: [amount]
                  properties:
                    amount: { type: number }
                Card:
                  type: object
                  required: [pan]
                  properties:
                    pan: { type: string }
                Payment:
                  oneOf:
                    - $ref: '#/components/schemas/Money'
                    - $ref: '#/components/schemas/Card'
            """;

        var (result, _) = GeneratorTestHelper.RunGenerator(DomainTypes, [("openapi.yaml", spec)],
            typeMappings: [(null, "Money", "Domain.Money")], includeJsonUnionReference: true);
        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(result.Diagnostics, Is.Empty);
        Assert.That(source, Does.Contain("public union Payment(global::Domain.Money, Card);"));
        Assert.That(source, Does.Contain("JsonUnionTypeStructuralClassifier"));
        Assert.That(source, Does.Not.Match(@"\brecord Money\b"));
    }

    [Test]
    public void Object_alternative_mapped_with_MinimalOpenApiType_is_used_by_the_discriminator_classifier()
    {
        const string spec = """
            openapi: "3.1.0"
            components:
              schemas:
                Money:
                  type: object
                  required: [kind]
                  properties:
                    kind: { type: string }
                Card:
                  type: object
                  required: [kind]
                  properties:
                    kind: { type: string }
                Payment:
                  oneOf:
                    - $ref: '#/components/schemas/Money'
                    - $ref: '#/components/schemas/Card'
                  discriminator:
                    propertyName: kind
                    mapping:
                      money: '#/components/schemas/Money'
                      card: '#/components/schemas/Card'
            """;

        var (result, _) = GeneratorTestHelper.RunGenerator(DomainTypes, [("openapi.yaml", spec)],
            typeMappings: [(null, "Money", "Domain.Money")], includeJsonUnionReference: true);
        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(result.Diagnostics, Is.Empty);
        Assert.That(source, Does.Contain("public union Payment(global::Domain.Money, Card);"));
        Assert.That(source, Does.Contain("typeof(global::Domain.Money)"));
    }

    [Test]
    public void Scalar_alternative_mapped_with_MinimalOpenApiType_reports_MOA025()
    {
        const string spec = """
            openapi: "3.1.0"
            components:
              schemas:
                Code: { type: string }
                Value:
                  oneOf:
                    - $ref: '#/components/schemas/Code'
                    - type: boolean
            """;

        var (result, _) = GeneratorTestHelper.RunGenerator(DomainTypes, [("openapi.yaml", spec)],
            typeMappings: [(null, "Code", "Domain.Shape")], includeJsonUnionReference: true);

        Assert.That(result.Diagnostics.Single(diagnostic => diagnostic.Id == "MOA025").GetMessage(),
            Does.Contain("alternative 'Code' is mapped to an existing CLR type with <MinimalOpenApiType>; only object and enum alternatives can be mapped"));
    }

    private const string StatusOrBooleanSpec = """
        openapi: "3.1.0"
        components:
          schemas:
            Status:
              type: string
              enum: [active, closed]
            Value:
              oneOf:
                - $ref: '#/components/schemas/Status'
                - type: boolean
        """;

    [Test]
    public void Enum_alternative_mapped_to_an_enum_without_a_string_converter_reports_MOA025()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(DomainTypes, [("openapi.yaml", StatusOrBooleanSpec)],
            typeMappings: [(null, "Status", "Domain.Status")], includeJsonUnionReference: true);

        Assert.That(result.Diagnostics.Single(diagnostic => diagnostic.Id == "MOA025").GetMessage(),
            Does.Contain("alternative 'Status' is mapped to 'global::Domain.Status', which must be an enum declaring [JsonConverter(typeof(JsonStringEnumConverter))]"));
    }

    [TestCase("[JsonConverter(typeof(JsonStringEnumConverter))]")]
    [TestCase("[JsonConverter(typeof(JsonStringEnumConverter<StringStatus>))]")]
    [TestCase("[JsonConverter(typeof(StatusConverter))]")]
    public void Enum_alternative_mapped_to_a_string_enum_uses_the_existing_clr_type(string attribute)
    {
        var domain = $$"""
            using System.Text.Json.Serialization;
            namespace Domain
            {
                {{attribute}}
                public enum StringStatus { Active, Closed }
                public sealed class StatusConverter : JsonStringEnumConverter<StringStatus>;
            }
            """;

        var (result, _) = GeneratorTestHelper.RunGenerator(domain, [("openapi.yaml", StatusOrBooleanSpec)],
            typeMappings: [(null, "Status", "Domain.StringStatus")], includeJsonUnionReference: true);
        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(result.Diagnostics, Is.Empty);
        Assert.That(source, Does.Contain("public union Value(global::Domain.StringStatus, bool);"));
        Assert.That(source, Does.Not.Match(@"\benum Status\b"));
    }

    [Test]
    public void Endpoints_only_project_accepts_an_enum_alternative_mapped_in_the_referenced_contracts()
    {
        const string spec = """
            openapi: "3.1.0"
            paths:
              /values:
                post:
                  operationId: postValue
                  requestBody:
                    required: true
                    content:
                      application/json:
                        schema: { $ref: '#/components/schemas/Value' }
                  responses:
                    '204': { description: Accepted }
            components:
              schemas:
                Status:
                  type: string
                  enum: [active, closed]
                Value:
                  oneOf:
                    - $ref: '#/components/schemas/Status'
                    - type: boolean
            """;
        const string domain = """
            using System.Text.Json.Serialization;
            namespace Domain
            {
                [JsonConverter(typeof(JsonStringEnumConverter))]
                public enum StringStatus { Active, Closed }
            }
            """;
        var runtime = MetadataReference.CreateFromFile(typeof(MinimalOpenAPI.MinimalOpenApiDocumentAttribute).Assembly.Location);
        var library = new Dictionary<string, string> { ["OutputType"] = "Library" };

        var (contracts, contractsOutput) = GeneratorTestHelper.RunGenerator(domain, [("openapi.yaml", spec)],
            rootNamespace: "Dto", specNameOverride: "Spec", schemaId: "42", additionalReferences: [runtime], globalProperties: library,
            itemMetadata: new Dictionary<string, string> { ["MinimalOpenApiGenerate"] = "Contracts" },
            typeMappings: [(null, "Status", "Domain.StringStatus")], includeJsonUnionReference: true);
        Assert.That(contracts.Diagnostics, Is.Empty, "contracts");
        Assert.That(GeneratorTestHelper.GetGeneratedSource(contracts, "Dtos.g.cs"),
            Does.Contain("public union Value(global::Domain.StringStatus, bool);"));

        var (endpoints, _) = GeneratorTestHelper.RunGenerator("// no handler", [("openapi.yaml", spec)],
            rootNamespace: "Api", specNameOverride: "Spec", schemaId: "42", additionalReferences: [runtime, contractsOutput.ToMetadataReference()],
            globalProperties: library,
            itemMetadata: new Dictionary<string, string> { ["MinimalOpenApiGenerate"] = "Endpoints" },
            includeJsonUnionReference: true);

        Assert.That(endpoints.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error), Is.Empty, "endpoints");
        Assert.That(GeneratorTestHelper.GetGeneratedSource(endpoints, "PostValueEndpointBase.g.cs"),
            Does.Contain("global::Dto.Spec.Contracts.Value"));
    }

    private const string PetComponents = """
            Dog:
              type: object
              required: [name, breed]
              properties:
                name: { type: string }
                breed: { type: string }
            Cat:
              type: object
              required: [name, lives]
              properties:
                name: { type: string }
                lives: { type: integer }
            Status:
              type: string
              enum: [active, closed]
        """;

    private static string PetSpec(string alternatives, string? extra = null) => $$"""
        openapi: "3.1.0"
        components:
          schemas:
        {{PetComponents}}
            Value:
              oneOf:
        {{alternatives}}
        {{extra ?? string.Empty}}
        """;

    [TestCase("- type: string", "string")]
    [TestCase("- type: integer", "int")]
    [TestCase("- type: boolean", "bool")]
    public void Scalar_and_one_object_alternative_emit_a_token_classified_union(string scalar, string scalarType)
    {
        var spec = PetSpec($"""
                    {scalar}
                    - $ref: '#/components/schemas/Dog'
            """);

        var (result, _) = RunGenerator(spec, "openapi.yaml");
        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(result.Diagnostics, Is.Empty);
        Assert.That(source, Does.Contain($"public union Value({scalarType}, Dog);"));
        Assert.That(source, Does.Contain("[global::System.Text.Json.Serialization.JsonUnion]"));
        Assert.That(source, Does.Not.Contain("JsonUnionTypeStructuralClassifier"));
    }

    [TestCase("- $ref: '#/components/schemas/Status'", "Status")]
    [TestCase("- type: string", "string")]
    public void Scalar_or_enum_and_several_object_alternatives_use_the_structural_classifier(string scalar, string scalarType)
    {
        var spec = PetSpec($"""
                    {scalar}
                    - $ref: '#/components/schemas/Dog'
                    - $ref: '#/components/schemas/Cat'
            """);

        var (result, _) = RunGenerator(spec, "openapi.yaml");
        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(result.Diagnostics, Is.Empty);
        Assert.That(source, Does.Contain($"public union Value({scalarType}, Dog, Cat);"));
        Assert.That(source, Does.Contain("JsonUnionTypeStructuralClassifier"));
    }

    [Test]
    public void Enum_and_boolean_alternatives_emit_a_native_union()
    {
        var (result, _) = RunGenerator(StatusOrBooleanSpec, "openapi.yaml");
        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(result.Diagnostics, Is.Empty);
        Assert.That(source, Does.Contain("public union Value(Status, bool);"));
    }

    [Test]
    public void Enum_alternative_and_other_enums_keep_their_authored_values()
    {
        // #141: the union reads JSON strings into the enum case with the enum's codec; enums the union
        // does not read use the same codec-based wire format.
        const string spec = """
            openapi: 3.1.0
            components:
              schemas:
                State: { type: string, enum: [in-transit] }
                Size: { type: string, enum: [x-large] }
                StateOrFlag:
                  oneOf:
                    - $ref: '#/components/schemas/State'
                    - type: boolean
            """;

        var (result, _) = RunGenerator(spec, "openapi.yaml");
        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(result.Diagnostics, Is.Empty);
        Assert.That(source, Does.Contain("public union StateOrFlag(State, bool);"));
        Assert.That(source, Does.Contain("[JsonStringEnumMemberName(\"in-transit\")]"));
        Assert.That(source, Does.Contain("[JsonStringEnumMemberName(\"x-large\")]"));
    }

    [TestCase("- type: string")]
    [TestCase("- type: integer")]
    [TestCase("- type: number")]
    [TestCase("- $ref: '#/components/schemas/Other'")]
    public void Enum_alternative_with_a_string_number_or_enum_alternative_reports_MOA025(string other)
    {
        var spec = PetSpec($"""
                    - $ref: '#/components/schemas/Status'
                    {other}
            """, """
                Other:
                  type: string
                  enum: [x, y]
            """);

        var (result, _) = RunGenerator(spec, "openapi.yaml");

        Assert.That(result.Diagnostics.Single(diagnostic => diagnostic.Id == "MOA025").GetMessage(),
            Does.Contain("an enum alternative reads JSON strings and numbers"));
    }

    [Test]
    public void Integer_enum_alternative_reports_MOA025()
    {
        var spec = PetSpec("""
                    - $ref: '#/components/schemas/Level'
                    - $ref: '#/components/schemas/Dog'
            """, """
                Level:
                  type: integer
                  enum: [1, 2]
            """);

        var (result, _) = RunGenerator(spec, "openapi.yaml");

        Assert.That(result.Diagnostics.Single(diagnostic => diagnostic.Id == "MOA025").GetMessage(),
            Does.Contain("enum alternative 'Level' must be a string enum"));
    }

    [Test]
    public void Inline_enum_alternative_reports_MOA025()
    {
        var spec = PetSpec("""
                    - type: string
                      enum: [a, b]
                    - $ref: '#/components/schemas/Dog'
            """);

        var (result, _) = RunGenerator(spec, "openapi.yaml");

        Assert.That(result.Diagnostics.Single(diagnostic => diagnostic.Id == "MOA025").GetMessage(),
            Does.Contain("inline enum alternatives are not supported; reference an enum component schema instead"));
    }

    [Test]
    public void Scalar_alternative_with_a_discriminator_reports_MOA025()
    {
        var spec = PetSpec("""
                    - type: string
                    - $ref: '#/components/schemas/Dog'
                    - $ref: '#/components/schemas/Cat'
                  discriminator:
                    propertyName: name
            """);

        var (result, _) = RunGenerator(spec, "openapi.yaml");

        Assert.That(result.Diagnostics.Single(diagnostic => diagnostic.Id == "MOA025").GetMessage(),
            Does.Contain("discriminators are only supported for object alternatives"));
    }

    [TestCase("Level: { enum: [low, high] }", "no type")]
    [TestCase("Level: { type: integer, enum: [1, 2] }", "integer")]
    public void Enum_alternative_without_type_string_reports_MOA025(string level, string _)
    {
        var spec = $$"""
            openapi: "3.1.0"
            components:
              schemas:
                {{level}}
                Value:
                  oneOf:
                    - $ref: '#/components/schemas/Level'
                    - type: boolean
            """;

        var (result, _) = RunGenerator(spec, "openapi.yaml");

        Assert.That(result.Diagnostics.Single(diagnostic => diagnostic.Id == "MOA025").GetMessage(),
            Does.Contain("enum alternative 'Level' must be a string enum declaring `type: string`"));
    }

    [Test]
    public void Mapped_alias_of_an_object_is_classified_by_its_target()
    {
        const string spec = """
            openapi: "3.1.0"
            components:
              schemas:
                Amount:
                  type: object
                  required: [amount]
                  properties:
                    amount: { type: number }
                Money:
                  $ref: '#/components/schemas/Amount'
                Card:
                  type: object
                  required: [pan]
                  properties:
                    pan: { type: string }
                Payment:
                  oneOf:
                    - $ref: '#/components/schemas/Money'
                    - $ref: '#/components/schemas/Card'
            """;

        var (result, _) = GeneratorTestHelper.RunGenerator(DomainTypes, [("openapi.yaml", spec)],
            typeMappings: [(null, "Money", "Domain.Money")], includeJsonUnionReference: true);
        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(result.Diagnostics, Is.Empty);
        Assert.That(source, Does.Contain("public union Payment(global::Domain.Money, Card);"));
        Assert.That(source, Does.Contain("JsonUnionTypeStructuralClassifier"));
    }

    [Test]
    public void Mapped_alias_of_a_string_enum_is_classified_by_its_target()
    {
        const string spec = """
            openapi: "3.1.0"
            components:
              schemas:
                StatusCode:
                  type: string
                  enum: [active, closed]
                Status:
                  $ref: '#/components/schemas/StatusCode'
                Value:
                  oneOf:
                    - $ref: '#/components/schemas/Status'
                    - type: boolean
            """;
        const string domain = """
            using System.Text.Json.Serialization;
            namespace Domain
            {
                [JsonConverter(typeof(JsonStringEnumConverter))]
                public enum StringStatus { Active, Closed }
            }
            """;

        var (result, _) = GeneratorTestHelper.RunGenerator(domain, [("openapi.yaml", spec)],
            typeMappings: [(null, "Status", "Domain.StringStatus")], includeJsonUnionReference: true);
        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(result.Diagnostics, Is.Empty);
        Assert.That(source, Does.Contain("public union Value(global::Domain.StringStatus, bool);"));
    }

    [Test]
    public void Mapped_alias_of_a_scalar_still_reports_MOA025()
    {
        const string spec = """
            openapi: "3.1.0"
            components:
              schemas:
                Text: { type: string }
                Code:
                  $ref: '#/components/schemas/Text'
                Value:
                  oneOf:
                    - $ref: '#/components/schemas/Code'
                    - type: boolean
            """;

        var (result, _) = GeneratorTestHelper.RunGenerator(DomainTypes, [("openapi.yaml", spec)],
            typeMappings: [(null, "Code", "Domain.Shape")], includeJsonUnionReference: true);

        Assert.That(result.Diagnostics.Single(diagnostic => diagnostic.Id == "MOA025").GetMessage(),
            Does.Contain("alternative 'Code' is mapped to an existing CLR type with <MinimalOpenApiType>; only object and enum alternatives can be mapped"));
    }

    [Test]
    public void Scalar_alternative_with_indistinguishable_objects_reports_MOA025()
    {
        var spec = PetSpec("""
                    - type: boolean
                    - $ref: '#/components/schemas/Dog'
                    - $ref: '#/components/schemas/Twin'
            """, """
                Twin:
                  type: object
                  required: [name, breed]
                  properties:
                    name: { type: string }
                    breed: { type: string }
            """);

        var (result, _) = RunGenerator(spec, "openapi.yaml");

        Assert.That(result.Diagnostics.Single(diagnostic => diagnostic.Id == "MOA025").GetMessage(),
            Does.Contain("distinct required properties or an authored discriminator mapping"));
    }

    [Test]
    public void Inline_scalar_and_object_union_property_emits_a_nested_union()
    {
        var spec = PetSpec("""
                    - type: string
                    - $ref: '#/components/schemas/Dog'
            """, """
                Owner:
                  type: object
                  required: [pet]
                  properties:
                    pet:
                      anyOf:
                        - type: string
                        - $ref: '#/components/schemas/Dog'
                        - type: object
                          required: [id]
                          properties:
                            id: { type: integer }
            """);

        var (result, _) = RunGenerator(spec, "openapi.yaml");
        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(result.Diagnostics, Is.Empty);
        Assert.That(source, Does.Match(@"public union OwnerPet\w*\(string, Dog, OwnerPet\w*Case3\);"));
        Assert.That(source, Does.Contain("JsonUnionTypeStructuralClassifier"));
    }

    [Test]
    public void Union_component_mapped_with_MinimalOpenApiType_generates_no_union_and_needs_no_json_union_support()
    {
        const string spec = """
            openapi: "3.1.0"
            components:
              schemas:
                Circle:
                  type: object
                  required: [radius]
                  properties:
                    radius: { type: number }
                Square:
                  type: object
                  required: [side]
                  properties:
                    side: { type: number }
                Shape:
                  oneOf:
                    - $ref: '#/components/schemas/Circle'
                    - $ref: '#/components/schemas/Square'
                Drawing:
                  type: object
                  required: [shape]
                  properties:
                    shape: { $ref: '#/components/schemas/Shape' }
            """;

        var (result, _) = GeneratorTestHelper.RunGenerator(DomainTypes, [("openapi.yaml", spec)],
            typeMappings: [(null, "Shape", "Domain.Shape")]);
        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(result.Diagnostics, Is.Empty);
        Assert.That(source, Does.Not.Contain("union "));
        Assert.That(source, Does.Contain("public required global::Domain.Shape Shape { get; init; }"));
        Assert.That(result.GeneratedTrees.Any(tree => tree.FilePath.EndsWith("UnionPolyfills.g.cs", StringComparison.Ordinal)), Is.False);
    }

    [Test]
    public void Alternative_referencing_a_named_scalar_component_uses_its_clr_type()
    {
        const string spec = """
            openapi: "3.1.0"
            components:
              schemas:
                Code: { type: string }
                Value:
                  oneOf:
                    - $ref: '#/components/schemas/Code'
                    - type: boolean
            """;

        var (result, _) = RunGenerator(spec, "openapi.yaml");
        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(result.Diagnostics, Is.Empty);
        Assert.That(source, Does.Contain("public union Value(string, bool);"));
        Assert.That(source, Does.Not.Match(@"\b(record|class) Code\b"));
    }

    [TestCase("schema: { $ref: '#/components/schemas/Value' }", "global::TestProject.Openapi.Contracts.Value request")]
    [TestCase("schema: { $ref: '#/components/schemas/Holder' }", "global::TestProject.Openapi.Contracts.Holder request")]
    [TestCase("schema: { $ref: '#/components/schemas/Alias' }", "global::TestProject.Openapi.Contracts.Value request")]
    public void Component_union_referenced_by_an_operation_is_used_as_its_generated_type(string body, string parameter)
    {
        var spec = $$"""
            openapi: "3.1.0"
            paths:
              /values:
                post:
                  operationId: postValue
                  requestBody:
                    required: true
                    content:
                      application/json:
                        {{body}}
                  responses:
                    '204': { description: Accepted }
            components:
              schemas:
                Holder:
                  type: object
                  required: [value]
                  properties:
                    value: { $ref: '#/components/schemas/Value' }
                Alias:
                  $ref: '#/components/schemas/Value'
                Value:
                  oneOf:
                    - type: integer
                    - type: boolean
            """;

        var (result, _) = RunGenerator(spec, "openapi.yaml");
        var dtos = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");
        var handler = GeneratorTestHelper.GetGeneratedSource(result, "PostValueEndpointBase.g.cs");

        Assert.That(result.Diagnostics.Where(diagnostic => diagnostic.Id != "MOA001"), Is.Empty);
        Assert.That(dtos, Does.Contain("public union Value(int, bool);"));
        Assert.That(dtos, Does.Contain("public required Value Value { get; init; }"));
        Assert.That(handler, Does.Contain(parameter));
        Assert.That(dtos, Does.Not.Match(@"\b(record|union) Alias\b"));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Component_named_like_a_discriminator_classifier_reports_MOA014(bool componentFirst)
    {
        const string union = """
                Dog: { type: object, required: [kind], properties: { kind: { type: string } } }
                Cat: { type: object, required: [kind], properties: { kind: { type: string } } }
                Pet:
                  oneOf: [ { $ref: '#/components/schemas/Dog' }, { $ref: '#/components/schemas/Cat' } ]
                  discriminator: { propertyName: kind, mapping: { dog: '#/components/schemas/Dog', cat: '#/components/schemas/Cat' } }
            """;
        const string component = """
                PetJsonClassifier: { type: object, properties: { note: { type: string } } }
            """;
        var schemas = componentFirst ? component + "\n" + union : union + "\n" + component;
        var spec = $"""
            openapi: "3.1.0"
            components:
              schemas:
            {schemas}
            """;

        var (result, _) = RunGenerator(spec, "openapi.yaml");

        Assert.That(result.Diagnostics.Single(diagnostic => diagnostic.Id == "MOA014").GetMessage(), Does.Contain("'PetJsonClassifier'"));
    }

    [Test]
    public void Union_in_a_problem_response_reports_MOA025_without_failing_generation()
    {
        const string spec = """
            openapi: "3.1.0"
            paths:
              /values:
                get:
                  operationId: getValue
                  responses:
                    '200': { description: OK }
                    '400':
                      description: Bad request
                      content:
                        application/problem+json:
                          schema:
                            oneOf:
                              - type: string
                              - type: boolean
            """;

        var (result, _) = RunGenerator(spec, "openapi.yaml");

        Assert.That(result.Diagnostics.Select(diagnostic => diagnostic.Id), Has.None.EqualTo("CS8785"));
        Assert.That(result.Diagnostics.Single(diagnostic => diagnostic.Id == "MOA025").GetMessage(),
            Does.Contain("operations/getValue/responses/400").And.Contain("only supported in application/json request and response bodies"));
    }

    [TestCase("Value")]
    [TestCase("Alias")]
    [TestCase("AliasOfAlias")]
    public void AllOf_branch_referencing_a_union_or_its_alias_reports_MOA025(string branch)
    {
        var spec = $$"""
            openapi: "3.1.0"
            components:
              schemas:
                Value:
                  oneOf:
                    - type: integer
                    - type: boolean
                Alias:
                  $ref: '#/components/schemas/Value'
                AliasOfAlias:
                  $ref: '#/components/schemas/Alias'
                Holder:
                  allOf:
                    - $ref: '#/components/schemas/{{branch}}'
                    - type: object
                      properties:
                        name: { type: string }
            """;

        var (result, _) = RunGenerator(spec, "openapi.yaml");

        Assert.That(result.Diagnostics.Single(diagnostic => diagnostic.Id == "MOA025").GetMessage(),
            Does.Contain("components/schemas/Holder/allOf[0]").And.Contain("a schema union cannot be an allOf branch"));
    }

    [Test]
    public void Generated_enum_and_one_object_alternative_emit_a_token_classifier()
    {
        // #141: the enum case is read by the codec converter, which native classification cannot reason
        // about, so the union gets a generated classifier routing JSON tokens like the default one.
        var spec = PetSpec("""
                    - $ref: '#/components/schemas/Status'
                    - $ref: '#/components/schemas/Dog'
            """);

        var (result, _) = RunGenerator(spec, "openapi.yaml");
        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(result.Diagnostics, Is.Empty);
        Assert.That(source, Does.Contain("[global::System.Text.Json.Serialization.JsonUnion(TypeClassifier = typeof(ValueJsonClassifier))]"));
        Assert.That(source, Does.Contain("public union Value(Status, Dog);"));
        Assert.That(source, Does.Contain("public sealed class ValueJsonClassifier : global::System.Text.Json.Serialization.JsonTypeClassifierFactory<Value>"));
        Assert.That(source, Does.Contain("var codecs = global::MinimalOpenAPI.Enums.EnumCodec.UsesCodecConverter<global::TestProject.Openapi.Contracts.Status, global::TestProject.Openapi.Contracts.MinimalOpenApiEnumCodecs.StatusCodec>(options);"));
        Assert.That(source, Does.Contain("global::System.Text.Json.JsonTokenType.String => typeof(global::TestProject.Openapi.Contracts.Status),"));
        Assert.That(source, Does.Contain("global::System.Text.Json.JsonTokenType.String or global::System.Text.Json.JsonTokenType.Number => typeof(global::TestProject.Openapi.Contracts.Status),"));
        Assert.That(source, Does.Not.Contain("JsonUnionTypeStructuralClassifier"));
    }

    [Test]
    public void Generated_enum_and_several_object_alternatives_compose_the_structural_classifier()
    {
        var spec = PetSpec("""
                    - $ref: '#/components/schemas/Status'
                    - $ref: '#/components/schemas/Dog'
                    - $ref: '#/components/schemas/Cat'
            """);

        var (result, _) = RunGenerator(spec, "openapi.yaml");
        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(result.Diagnostics, Is.Empty);
        Assert.That(source, Does.Contain("[global::System.Text.Json.Serialization.JsonUnion(TypeClassifier = typeof(ValueJsonClassifier))]"));
        Assert.That(source, Does.Contain("return new global::System.Text.Json.Serialization.JsonUnionTypeStructuralClassifier().CreateJsonClassifier(context, options);"));
        Assert.That(source, Does.Contain("var classification = new global::System.Text.Json.JsonSerializerOptions(options);"));
        Assert.That(source, Does.Contain("classification.Converters.Insert(0, new global::System.Text.Json.Serialization.JsonStringEnumConverter<global::TestProject.Openapi.Contracts.Status>(namingPolicy: null, allowIntegerValues: false));"));
        Assert.That(source, Does.Contain("return new global::System.Text.Json.Serialization.JsonUnionTypeStructuralClassifier().CreateJsonClassifier(context, classification);"));
    }

    [Test]
    public void Mapped_enum_alternatives_keep_native_classification()
    {
        var spec = PetSpec("""
                    - $ref: '#/components/schemas/Status'
                    - $ref: '#/components/schemas/Dog'
            """);
        var mappedEnum = """
            namespace Domain;
            [System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
            public enum Status { Active, Closed }
            """;

        var (result, _) = GeneratorTestHelper.RunGenerator(mappedEnum, [("openapi.yaml", spec)], includeJsonUnionReference: true,
            typeMappings: [("openapi.yaml", "Status", "Domain.Status")]);
        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(source, Does.Contain("[global::System.Text.Json.Serialization.JsonUnion]"));
        Assert.That(source, Does.Not.Contain("ValueJsonClassifier"));
    }

    [Test]
    public void Discriminators_on_generated_enum_properties_resolve_aliases_with_the_codecs()
    {
        const string spec = """
            openapi: 3.1.0
            components:
              schemas:
                Cat:
                  type: object
                  properties:
                    kind: { type: string, enum: [house-cat] }
                Dog:
                  type: object
                  properties:
                    kind: { type: string }
                Pet:
                  oneOf:
                    - $ref: '#/components/schemas/Cat'
                    - $ref: '#/components/schemas/Dog'
                  discriminator:
                    propertyName: kind
                    mapping: { house-cat: '#/components/schemas/Cat', sea-dog: '#/components/schemas/Dog' }
            """;

        var (result, _) = RunGenerator(spec, "openapi.yaml");
        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(source, Does.Contain("\"house-cat\" => typeof(Cat),"), "exact mapping keys first");
        Assert.That(source, Does.Contain("_ => ResolveAlias(text) ?? throw new global::System.Text.Json.JsonException(null, new global::System.Text.Json.JsonException(\"Unknown 'kind' discriminator.\")),"));
        Assert.That(source, Does.Contain("var codec0 = global::MinimalOpenAPI.Enums.EnumCodec.UsesCodecConverter<global::TestProject.Openapi.Contracts.CatKind, global::TestProject.Openapi.Contracts.MinimalOpenApiEnumCodecs.CatKindCodec>(options);"));
        Assert.That(source, Does.Contain("value0 == global::TestProject.Openapi.Contracts.CatKind.HouseCat"));
        Assert.That(source, Does.Not.Contain("DogKind"), "a plain string discriminator has no aliases");
    }

    [Test]
    public void Discriminators_on_plain_strings_keep_exact_matching()
    {
        var (result, _) = RunGenerator(PetSpec("""
                    - $ref: '#/components/schemas/Dog'
                    - $ref: '#/components/schemas/Cat'
            """), "openapi.yaml");

        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(source, Does.Not.Contain("ResolveAlias"));
    }

    private static (Microsoft.CodeAnalysis.GeneratorDriverRunResult Result, Microsoft.CodeAnalysis.Compilation OutputCompilation)
        RunGenerator(string spec, string fileName)
        => GeneratorTestHelper.RunGenerator("// no handler", [(fileName, spec)], includeJsonUnionReference: true);
}