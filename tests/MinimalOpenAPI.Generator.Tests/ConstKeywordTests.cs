namespace MinimalOpenAPI.Generator.Tests;

/// <summary>
/// Tests for the OpenAPI 3.1 <c>const</c> keyword: scalar constants on request inputs are translated to
/// <c>[AllowedValues]</c> validation without changing generated CLR types or adding default values.
/// </summary>
[TestFixture]
public class ConstKeywordTests
{
    private const string AllowedValues = "[global::System.ComponentModel.DataAnnotations.AllowedValues(";

    private const string ConstYaml = """
        openapi: "3.1.0"
        info:
          title: Test API
          version: "1.0.0"
        paths:
          /items:
            post:
              operationId: createItem
              parameters:
                - { name: mode, in: query, schema: { type: string, const: fast } }
                - { name: X-Version, in: header, required: true, schema: { type: integer, format: int32, const: 2 } }
              requestBody:
                required: true
                content:
                  application/json:
                    schema:
                      $ref: '#/components/schemas/ConstItem'
              responses:
                "201":
                  description: Created
        components:
          schemas:
            ConstItem:
              type: object
              required: [kind, flag, count]
              properties:
                kind: { type: string, const: "item" }
                flag: { type: boolean, const: true }
                count: { type: integer, format: int32, const: 7 }
                version: { type: integer, format: int64, const: 3 }
                ratio: { type: number, const: 1.5 }
                scale: { type: number, format: float, const: 0.5 }
                note: { type: [string, "null"], const: n }
                status: { type: string, enum: [open], const: open }
                id: { type: string, format: uuid, const: 3fa85f64-5717-4562-b3fc-2c963f66afa6 }
                mismatch: { type: string, const: 5 }
                anything: { const: x }
        """;

    private static string GenerateDtos(string fileName, string document, out Microsoft.CodeAnalysis.GeneratorDriverRunResult result)
    {
        (result, var compilation) = GeneratorTestHelper.RunGenerator("// no handler", [(fileName, document)]);
        Assert.That(GeneratorTestHelper.GetCompilationErrors(compilation), Is.Empty);
        return GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");
    }

    private static string? AttributeBefore(string source, string propertyDeclaration)
    {
        var index = source.IndexOf(propertyDeclaration, StringComparison.Ordinal);
        Assert.That(index, Is.GreaterThanOrEqualTo(0), propertyDeclaration);
        var lineStart = source.LastIndexOf('\n', index) + 1;
        var previousLineStart = source.LastIndexOf('\n', lineStart - 2) + 1;
        var previousLine = source[previousLineStart..lineStart].Trim();
        return previousLine.StartsWith(AllowedValues, StringComparison.Ordinal) ? previousLine : null;
    }

    [Test]
    public void Scalar_const_emits_AllowedValues_with_the_member_CLR_type()
    {
        var source = GenerateDtos("openapi.yaml", ConstYaml, out _);

        Assert.Multiple(() =>
        {
            Assert.That(AttributeBefore(source, " string Kind {"), Is.EqualTo(AllowedValues + "\"item\")]"));
            Assert.That(AttributeBefore(source, " bool Flag {"), Is.EqualTo(AllowedValues + "true)]"));
            Assert.That(AttributeBefore(source, " int Count {"), Is.EqualTo(AllowedValues + "7)]"));
            Assert.That(AttributeBefore(source, " long? Version {"), Is.EqualTo(AllowedValues + "3L, null)]"));
            Assert.That(AttributeBefore(source, " double? Ratio {"), Is.EqualTo(AllowedValues + "1.5d, null)]"));
            Assert.That(AttributeBefore(source, " float? Scale {"), Is.EqualTo(AllowedValues + "0.5f, null)]"));
            Assert.That(AttributeBefore(source, " string? Note {"), Is.EqualTo(AllowedValues + "\"n\", null)]"));
        });
    }

    [Test]
    public void Const_is_not_turned_into_a_default_or_fixed_value()
    {
        var source = GenerateDtos("openapi.yaml", ConstYaml, out _);

        Assert.That(source, Does.Not.Match(@"\b(Kind|Flag|Count|Version|Ratio|Scale|Note) \{ get; init; \} ="));
    }

    [Test]
    public void Untranslatable_const_is_left_unvalidated()
    {
        var source = GenerateDtos("openapi.yaml", ConstYaml, out var result);

        Assert.Multiple(() =>
        {
            Assert.That(AttributeBefore(source, " Status { get; init; }"), Is.Null, "enum");
            Assert.That(AttributeBefore(source, " global::System.Guid? Id {"), Is.Null, "uuid");
            Assert.That(AttributeBefore(source, " string? Mismatch {"), Is.Null, "value of another type");
            Assert.That(AttributeBefore(source, " object? Anything {"), Is.Null, "untyped");
            Assert.That(result.Diagnostics.Where(d => d.Id != "MOA001"), Is.Empty);
        });
    }

    [Test]
    public void Const_on_query_and_header_parameters_is_validated()
    {
        var (result, compilation) = GeneratorTestHelper.RunGenerator("// no handler", [("openapi.yaml", ConstYaml)]);
        Assert.That(GeneratorTestHelper.GetCompilationErrors(compilation), Is.Empty);
        var source = GeneratorTestHelper.GetGeneratedSource(result, "CreateItemEndpointBase.g.cs");

        Assert.Multiple(() =>
        {
            Assert.That(source, Does.Contain(AllowedValues + "\"fast\", null)]"));
            Assert.That(source, Does.Contain(AllowedValues + "2)]"));
        });
    }

    [Test]
    public void Json_documents_translate_const_like_yaml()
    {
        const string json = """
            {
              "openapi": "3.1.0",
              "info": { "title": "Test API", "version": "1.0.0" },
              "paths": {},
              "components": {
                "schemas": {
                  "ConstItem": {
                    "type": "object",
                    "required": ["kind", "flag", "count"],
                    "properties": {
                      "kind": { "type": "string", "const": "item" },
                      "flag": { "type": "boolean", "const": true },
                      "count": { "type": "integer", "format": "int32", "const": 7 },
                      "mismatch": { "type": "string", "const": 5 }
                    }
                  }
                }
              }
            }
            """;

        var source = GenerateDtos("openapi.json", json, out _);

        Assert.Multiple(() =>
        {
            Assert.That(AttributeBefore(source, " string Kind {"), Is.EqualTo(AllowedValues + "\"item\")]"));
            Assert.That(AttributeBefore(source, " bool Flag {"), Is.EqualTo(AllowedValues + "true)]"));
            Assert.That(AttributeBefore(source, " int Count {"), Is.EqualTo(AllowedValues + "7)]"));
            Assert.That(AttributeBefore(source, " string? Mismatch {"), Is.Null);
        });
    }

    [Test]
    public void OpenApi_30_documents_ignore_const()
    {
        var source = GenerateDtos("openapi.yaml", ConstYaml.Replace("openapi: \"3.1.0\"", "openapi: \"3.0.3\"", StringComparison.Ordinal)
            .Replace("type: [string, \"null\"]", "type: string, nullable: true", StringComparison.Ordinal), out _);

        Assert.That(source, Does.Not.Contain(AllowedValues));
    }

    [Test]
    public void Const_from_an_allOf_branch_is_kept()
    {
        const string yaml = """
            openapi: "3.1.0"
            info:
              title: Test API
              version: "1.0.0"
            paths: {}
            components:
              schemas:
                Base:
                  type: object
                  required: [kind]
                  properties:
                    kind: { type: string }
                Cat:
                  allOf:
                    - $ref: '#/components/schemas/Base'
                    - type: object
                      properties:
                        kind: { type: string, const: cat }
            """;

        var source = GenerateDtos("openapi.yaml", yaml, out var result);

        Assert.That(source, Does.Contain(AllowedValues + "\"cat\")]"));
        Assert.That(result.Diagnostics.Where(d => d.Id == "MOA007"), Is.Empty);
    }

    [Test]
    public void Const_does_not_select_union_cases()
    {
        const string yaml = """
            openapi: "3.1.0"
            info:
              title: Test API
              version: "1.0.0"
            paths: {}
            components:
              schemas:
                Pet:
                  oneOf:
                    - $ref: '#/components/schemas/Cat'
                    - $ref: '#/components/schemas/Dog'
                Cat:
                  type: object
                  required: [kind]
                  properties:
                    kind: { type: string, const: cat }
                Dog:
                  type: object
                  required: [kind]
                  properties:
                    kind: { type: string, const: dog }
            """;

        var (result, _) = GeneratorTestHelper.RunGenerator("// no handler", [("openapi.yaml", yaml)], includeJsonUnionReference: true);

        Assert.That(result.Diagnostics.Any(d => d.Id == "MOA025"), Is.True);
    }
}