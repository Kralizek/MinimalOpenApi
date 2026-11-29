namespace MinimalOpenAPI.Generator.Tests;

[TestFixture]
public sealed class UnionGenerationTests
{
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
    public void Inline_union_reports_MOA025_instead_of_falling_back_to_object()
    {
        const string spec = """
            openapi: "3.1.0"
            components:
              schemas:
                Container:
                  type: object
                  properties:
                    value:
                      oneOf:
                        - type: string
                        - type: integer
            """;

        var (result, _) = RunGenerator(spec, "openapi.yaml");

        var diagnostic = result.Diagnostics.Single(diagnostic => diagnostic.Id == "MOA025");
        Assert.That(diagnostic.GetMessage(), Does.Contain("components/schemas/Container/properties/value"));
        Assert.That(result.GeneratedTrees.Any(source => source.FilePath.EndsWith("Dtos.g.cs", StringComparison.Ordinal)), Is.False);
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

    private static (Microsoft.CodeAnalysis.GeneratorDriverRunResult Result, Microsoft.CodeAnalysis.Compilation OutputCompilation)
        RunGenerator(string spec, string fileName)
        => GeneratorTestHelper.RunGenerator("// no handler", [(fileName, spec)]);
}