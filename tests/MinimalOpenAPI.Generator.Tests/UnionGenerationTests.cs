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
    public void Only_discriminator_enums_keep_their_authored_values_on_the_wire()
    {
        // Union classifiers compare the raw discriminator string, so the case record must read and
        // write the same value. Every other enum keeps master's behaviour (C# member names) until #141.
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
        Assert.That(source, Does.Not.Contain("\"short-hair\""));
        Assert.That(source, Does.Not.Contain("\"x-large\""));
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

    [TestCase("Status", "type: string\n      enum: [Active, Closed]", "Domain.Status")]
    [TestCase("Code", "type: string", "Domain.Shape")]
    public void Scalar_or_enum_alternative_mapped_with_MinimalOpenApiType_reports_MOA025(string name, string declaration, string clrType)
    {
        var spec = $$"""
            openapi: "3.1.0"
            components:
              schemas:
                {{name}}:
                  {{declaration}}
                Value:
                  oneOf:
                    - $ref: '#/components/schemas/{{name}}'
                    - type: boolean
            """;

        var (result, _) = GeneratorTestHelper.RunGenerator(DomainTypes, [("openapi.yaml", spec)],
            typeMappings: [(null, name, clrType)], includeJsonUnionReference: true);

        Assert.That(result.Diagnostics.Single(diagnostic => diagnostic.Id == "MOA025").GetMessage(),
            Does.Contain($"alternative '{name}' is mapped to an existing CLR type with <MinimalOpenApiType>"));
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

    private static (Microsoft.CodeAnalysis.GeneratorDriverRunResult Result, Microsoft.CodeAnalysis.Compilation OutputCompilation)
        RunGenerator(string spec, string fileName)
        => GeneratorTestHelper.RunGenerator("// no handler", [(fileName, spec)], includeJsonUnionReference: true);
}