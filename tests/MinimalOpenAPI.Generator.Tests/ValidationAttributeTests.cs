namespace MinimalOpenAPI.Generator.Tests;

/// <summary>
/// Tests verifying that OpenAPI constraint keywords (<c>minLength</c>, <c>maxLength</c>,
/// <c>pattern</c>, <c>minimum</c>, <c>maximum</c>, <c>minItems</c>, <c>maxItems</c>)
/// emit the correct <c>System.ComponentModel.DataAnnotations</c> attributes on generated
/// DTO properties and <c>Parameters</c> record properties.
/// </summary>
[TestFixture]
public class ValidationAttributeTests
{
    // ── YAML fixtures ─────────────────────────────────────────────────────

    private const string StringConstraintsYaml = """
        openapi: "3.0.0"
        info:
          title: Test API
          version: "1.0.0"
        paths:
          /items:
            post:
              operationId: createItem
              requestBody:
                required: true
                content:
                  application/json:
                    schema:
                      $ref: '#/components/schemas/CreateItemRequest'
              responses:
                "201":
                  description: Created
        components:
          schemas:
            CreateItemRequest:
              type: object
              required:
                - name
                - code
                - notes
              properties:
                name:
                  type: string
                  minLength: 1
                  maxLength: 100
                code:
                  type: string
                  maxLength: 10
                shortTag:
                  type: string
                  minLength: 2
                notes:
                  type: string
                  pattern: '^[\w\s]+$'
        """;

    private const string NumericConstraintsYaml = """
        openapi: "3.0.0"
        info:
          title: Test API
          version: "1.0.0"
        paths:
          /orders:
            post:
              operationId: createOrder
              requestBody:
                required: true
                content:
                  application/json:
                    schema:
                      $ref: '#/components/schemas/CreateOrderRequest'
              responses:
                "201":
                  description: Created
        components:
          schemas:
            CreateOrderRequest:
              type: object
              required:
                - quantity
                - price
                - score
              properties:
                quantity:
                  type: integer
                  minimum: 1
                  maximum: 1000
                price:
                  type: number
                  minimum: 0.01
                  maximum: 9999.99
                score:
                  type: integer
                  minimum: 0
        """;

    private const string ArrayConstraintsYaml = """
        openapi: "3.0.0"
        info:
          title: Test API
          version: "1.0.0"
        paths:
          /batch:
            post:
              operationId: createBatch
              requestBody:
                required: true
                content:
                  application/json:
                    schema:
                      $ref: '#/components/schemas/CreateBatchRequest'
              responses:
                "201":
                  description: Created
        components:
          schemas:
            CreateBatchRequest:
              type: object
              required:
                - items
                - tags
                - labels
              properties:
                items:
                  type: array
                  minItems: 1
                  maxItems: 50
                  items:
                    type: string
                tags:
                  type: array
                  minItems: 1
                  items:
                    type: string
                labels:
                  type: array
                  maxItems: 20
                  items:
                    type: string
        """;

    private const string QueryParameterConstraintsYaml = """
        openapi: "3.0.0"
        info:
          title: Test API
          version: "1.0.0"
        paths:
          /search:
            get:
              operationId: search
              parameters:
                - name: query
                  in: query
                  required: false
                  schema:
                    type: string
                    minLength: 1
                    maxLength: 200
                - name: pageSize
                  in: query
                  required: false
                  schema:
                    type: integer
                    minimum: 1
                    maximum: 100
                - name: filter
                  in: query
                  required: false
                  schema:
                    type: string
                    pattern: '^[a-z]+$'
              responses:
                "200":
                  description: OK
        """;

    private const string JsonStringConstraints = """
        {
          "openapi": "3.0.0",
          "info": { "title": "Test API", "version": "1.0.0" },
          "paths": {
            "/items": {
              "post": {
                "operationId": "createItem",
                "requestBody": {
                  "required": true,
                  "content": {
                    "application/json": {
                      "schema": { "$ref": "#/components/schemas/CreateItemRequest" }
                    }
                  }
                },
                "responses": { "201": { "description": "Created" } }
              }
            }
          },
          "components": {
            "schemas": {
              "CreateItemRequest": {
                "type": "object",
                "required": ["name"],
                "properties": {
                  "name": { "type": "string", "minLength": 1, "maxLength": 100 }
                }
              }
            }
          }
        }
        """;

    private const string NoOpHandlerImpl = "// no handler needed";

    // ── String constraint tests (YAML) ────────────────────────────────────

    [Test]
    public void StringPropertyWithBothMinAndMaxLengthEmitsStringLength()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", StringConstraintsYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(source, Does.Contain("[global::System.ComponentModel.DataAnnotations.StringLength(100, MinimumLength = 1)]"));
    }

    [Test]
    public void StringPropertyWithOnlyMaxLengthEmitsStringLength()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", StringConstraintsYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(source, Does.Contain("[global::System.ComponentModel.DataAnnotations.StringLength(10)]"));
    }

    [Test]
    public void StringPropertyWithOnlyMinLengthEmitsStringLength()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", StringConstraintsYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(source, Does.Contain("[global::System.ComponentModel.DataAnnotations.StringLength(int.MaxValue, MinimumLength = 2)]"));
    }

    [Test]
    public void StringPropertyWithPatternEmitsRegularExpression()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", StringConstraintsYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(source, Does.Contain("[global::System.ComponentModel.DataAnnotations.RegularExpression("));
        Assert.That(source, Does.Contain(@"[\w\s]+"));
    }

    // ── Numeric constraint tests (YAML) ───────────────────────────────────

    [Test]
    public void IntegerPropertyWithBothMinAndMaxEmitsRange()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", NumericConstraintsYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(source, Does.Contain("[global::System.ComponentModel.DataAnnotations.Range(1, 1000)]"));
    }

    [Test]
    public void NumberPropertyWithBothMinAndMaxEmitsRange()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", NumericConstraintsYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(source, Does.Contain("[global::System.ComponentModel.DataAnnotations.Range("));
        Assert.That(source, Does.Contain("0.01"));
        Assert.That(source, Does.Contain("9999.99"));
    }

    [Test]
    public void IntegerPropertyWithOnlyMinimumEmitsRangeWithIntMaxValue()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", NumericConstraintsYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(source, Does.Contain("[global::System.ComponentModel.DataAnnotations.Range(0, int.MaxValue)]"));
    }

    [TestCase("9007199254740993", "9007199254740993", "9007199254740993L", "9007199254740993L")]
    [TestCase("9223372036854775805", "9223372036854775806", "9223372036854775805L", "9223372036854775806L")]
    [TestCase("-9223372036854775807", "-9223372036854775806", "-9223372036854775807L", "-9223372036854775806L")]
    [TestCase("9007199254740992.00000000000000001", "9007199254740993.00000000000000001", "9007199254740993L", "9007199254740993L")]
    [TestCase("-1.000000000000000000001", "-0.000000000000000000001", "-1L", "-1L")]
    [TestCase("9.007199254740993e15", "9.007199254740993E+15", "9007199254740993L", "9007199254740993L")]
    [TestCase("-1e100", "1e100", "long.MinValue", "long.MaxValue")]
    [TestCase("9223372036854775808", "1e100", "long.MaxValue", "long.MinValue")]
    [TestCase("-1e100", "-9223372036854775809", "long.MaxValue", "long.MinValue")]
    [TestCase("1e1000", "1e1001", "long.MaxValue", "long.MinValue")]
    [TestCase("1e-1000", "1", "1L", "1L")]
    public void Int64_bounds_remain_exact_through_both_parsers_and_schema_cloning(string minimum, string maximum, string expectedMin, string expectedMax)
    {
        var yaml = $$"""
            openapi: "3.0.0"
            info: { title: Exact integers, version: "1" }
            paths: {}
            components:
              schemas:
                Request:
                  type: object
                  properties:
                    value: { type: integer, format: int64, minimum: {{minimum}}, maximum: {{maximum}} }
            """;
        var json = """
            {"openapi":"3.0.0","info":{"title":"Exact integers","version":"1"},"paths":{},
             "components":{"schemas":{"Request":{"type":"object","properties":{
               "value":{"type":"integer","format":"int64","minimum":$min,"maximum":$max}
             }}}}}
            """.Replace("$min", minimum).Replace("$max", maximum);

        foreach (var file in new[] { ("openapi.yaml", yaml), ("openapi.json", json) })
        {
            var (result, _) = GeneratorTestHelper.RunGenerator(NoOpHandlerImpl, [file]);
            var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");
            Assert.That(source, Does.Contain($"[global::MinimalOpenAPI.Int64Range({expectedMin}, {expectedMax})]"), file.Item1);
        }
    }

    // int32 shares the exact calculation: fractional bounds round inward (never truncate toward zero), the result
    // is intersected with the int range, and an empty intersection rejects every supplied value.
    [TestCase("1.5", "10", "global::System.ComponentModel.DataAnnotations.Range(2, 10)")]
    [TestCase("-1.5", "-0.5", "global::System.ComponentModel.DataAnnotations.Range(-1, -1)")]
    [TestCase("-10.5", "-1.5", "global::System.ComponentModel.DataAnnotations.Range(-10, -2)")]
    [TestCase("0.1", "0.9", "global::MinimalOpenAPI.Int64Range(long.MaxValue, long.MinValue)")]
    [TestCase("1.5e1", "2.05E+1", "global::System.ComponentModel.DataAnnotations.Range(15, 20)")]
    [TestCase("2147483646.5", "1e100", "global::System.ComponentModel.DataAnnotations.Range(int.MaxValue, int.MaxValue)")]
    [TestCase("-1e100", "-2147483647.5", "global::System.ComponentModel.DataAnnotations.Range(int.MinValue, int.MinValue)")]
    [TestCase("-2147483648", "2147483647", "global::System.ComponentModel.DataAnnotations.Range(int.MinValue, int.MaxValue)")]
    [TestCase("2147483648", "9e9", "global::MinimalOpenAPI.Int64Range(long.MaxValue, long.MinValue)")]
    [TestCase("-9e9", "-2147483649", "global::MinimalOpenAPI.Int64Range(long.MaxValue, long.MinValue)")]
    [TestCase("2147483647.00000000000000001", "1e10", "global::MinimalOpenAPI.Int64Range(long.MaxValue, long.MinValue)")]
    [TestCase("1e-1000", "1e1000", "global::System.ComponentModel.DataAnnotations.Range(1, int.MaxValue)")]
    public void Int32_bounds_use_the_same_exact_inward_rounding(string minimum, string maximum, string expected)
    {
        foreach (var format in new[] { "int32", null })
        {
            var formatText = format is null ? "" : $", format: {format}";
            var yaml = $$"""
                openapi: "3.0.0"
                info: { title: Exact integers, version: "1" }
                paths: {}
                components:
                  schemas:
                    Request:
                      type: object
                      properties:
                        value: { type: integer{{formatText}}, minimum: {{minimum}}, maximum: {{maximum}} }
                """;
            var jsonFormat = format is null ? "" : $",\"format\":\"{format}\"";
            var json = """
                {"openapi":"3.0.0","info":{"title":"Exact integers","version":"1"},"paths":{},
                 "components":{"schemas":{"Request":{"type":"object","properties":{
                   "value":{"type":"integer"$format,"minimum":$min,"maximum":$max}
                 }}}}}
                """.Replace("$format", jsonFormat).Replace("$min", minimum).Replace("$max", maximum);

            foreach (var file in new[] { ("openapi.yaml", yaml), ("openapi.json", json) })
            {
                var (result, _) = GeneratorTestHelper.RunGenerator(NoOpHandlerImpl, [file]);
                var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");
                Assert.That(source, Does.Contain($"[{expected}]"), $"{file.Item1} format={format ?? "(none)"}");
                Assert.That(source, Does.Contain("public int? Value").Or.Contain("public int Value"), file.Item1);
            }
        }
    }

    [Test]
    public void One_sided_fractional_int32_bounds_round_inward()
    {
        var yaml = """
            openapi: "3.0.0"
            info: { title: Exact integers, version: "1" }
            paths: {}
            components:
              schemas:
                Request:
                  type: object
                  properties:
                    low: { type: integer, format: int32, minimum: 1.5 }
                    high: { type: integer, format: int32, maximum: -1.5 }
            """;
        var (result, _) = GeneratorTestHelper.RunGenerator(NoOpHandlerImpl, [("openapi.yaml", yaml)]);
        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");
        Assert.That(source, Does.Contain("[global::System.ComponentModel.DataAnnotations.Range(2, int.MaxValue)]"));
        Assert.That(source, Does.Contain("[global::System.ComponentModel.DataAnnotations.Range(int.MinValue, -2)]"));
    }

    [TestCase("9007199254740992", "9007199254740993", true)]
    [TestCase("9007199254740993", "9007199254740993.0", false)]
    // Beyond the Int64 range: distinct values that saturate to the same emitted bound still conflict.
    [TestCase("100000000000000000000", "100000000000000000001", true)]
    [TestCase("-100000000000000000000", "-100000000000000000001", true)]
    [TestCase("100000000000000000000", "1e20", false)]
    [TestCase("1e400", "1e401", true)]
    [TestCase("1e400", "10e399", false)]
    [TestCase("100000000000000000000.5", "100000000000000000001", false)]
    public void AllOf_compares_integral_bounds_without_losing_precision_or_rejecting_equivalent_spellings(string first, string second, bool conflict)
    {
        var yaml = $$"""
            openapi: "3.0.0"
            info: { title: Composed integers, version: "1" }
            paths: {}
            components:
              schemas:
                Request:
                  allOf:
                    - type: object
                      properties:
                        value: { type: integer, format: int64, minimum: {{first}} }
                    - type: object
                      properties:
                        value: { type: integer, format: int64, minimum: {{second}} }
            """;

        var (result, _) = GeneratorTestHelper.RunGenerator(NoOpHandlerImpl, [("openapi.yaml", yaml)]);
        Assert.That(result.Diagnostics.Any(static diagnostic => diagnostic.Id == "MOA007"), Is.EqualTo(conflict));
    }

    [TestCase("1.00000000000000001", "1.00000000000000002", true)]
    [TestCase("1.00000000000000001", "100000000000000001e-17", false)]
    [TestCase("1e-400", "2e-400", true)]
    [TestCase("1e-400", "10e-401", false)]
    public void AllOf_compares_number_bounds_exactly(string first, string second, bool conflict)
    {
        var json = $$"""
            {
              "openapi": "3.0.0",
              "info": { "title": "Composed numbers", "version": "1" },
              "paths": {},
              "components": { "schemas": { "Request": { "allOf": [
                { "type": "object", "properties": { "value": { "type": "number", "maximum": {{first}} } } },
                { "type": "object", "properties": { "value": { "type": "number", "maximum": {{second}} } } }
              ] } } }
            }
            """;

        var (result, _) = GeneratorTestHelper.RunGenerator(NoOpHandlerImpl, [("openapi.json", json)]);
        Assert.That(result.Diagnostics.Any(static diagnostic => diagnostic.Id == "MOA007"), Is.EqualTo(conflict));
    }

    // Integer allOf bounds are compared in the integer domain only (rounded inward), on both sides of zero and
    // with both parsers: equivalent bounds keep the typed property and its range attribute, distinct ones conflict.
    [TestCase("minimum", "1.5", "2", null, "Range(2, int.MaxValue)")]
    [TestCase("minimum", "-1.5", "-1", null, "Range(-1, int.MaxValue)")]
    [TestCase("maximum", "-1.5", "-2", null, "Range(int.MinValue, -2)")]
    [TestCase("maximum", "1.5", "1", null, "Range(int.MinValue, 1)")]
    [TestCase("minimum", "1.5", "3", "conflict", null)]
    [TestCase("minimum", "-2.5", "-3", "conflict", null)]
    [TestCase("maximum", "-1.5", "-3", "conflict", null)]
    [TestCase("maximum", "2.5", "3", "conflict", null)]
    public void AllOf_integer_bounds_are_equivalent_when_they_permit_the_same_integers(
        string keyword, string first, string second, string? conflict, string? attribute)
    {
        foreach (var json in new[] { false, true })
        {
            var document = json
                ? $$"""
                    {
                      "openapi": "3.0.0",
                      "info": { "title": "Composed integers", "version": "1" },
                      "paths": {},
                      "components": { "schemas": { "Request": { "allOf": [
                        { "type": "object", "properties": { "value": { "type": "integer", "format": "int32", "{{keyword}}": {{first}} } } },
                        { "type": "object", "properties": { "value": { "type": "integer", "format": "int32", "{{keyword}}": {{second}} } } }
                      ] } } }
                    }
                    """
                : $$"""
                    openapi: "3.0.0"
                    info: { title: Composed integers, version: "1" }
                    paths: {}
                    components:
                      schemas:
                        Request:
                          allOf:
                            - type: object
                              properties:
                                value: { type: integer, format: int32, {{keyword}}: {{first}} }
                            - type: object
                              properties:
                                value: { type: integer, format: int32, {{keyword}}: {{second}} }
                    """;

            var (result, _) = GeneratorTestHelper.RunGenerator(NoOpHandlerImpl, [(json ? "openapi.json" : "openapi.yaml", document)]);
            var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");
            Assert.Multiple(() =>
            {
                Assert.That(result.Diagnostics.Any(static diagnostic => diagnostic.Id == "MOA007"), Is.EqualTo(conflict is not null), json ? "JSON" : "YAML");
                if (attribute is not null)
                {
                    Assert.That(source, Does.Contain($"[global::System.ComponentModel.DataAnnotations.{attribute}]"), json ? "JSON" : "YAML");
                    Assert.That(source, Does.Contain("int? Value"), json ? "JSON" : "YAML");
                    Assert.That(source, Does.Not.Contain("JsonElement"), json ? "JSON" : "YAML");
                }
            });
        }
    }

    // A numeric schema with enum generates a C# enum read and written by its authored values; range attributes
    // would compare CLR ordinals (or, for Int64Range, reject every enum value), so none is emitted.
    [TestCase("int32")]
    [TestCase("int64")]
    public void Integer_enums_have_no_range_attribute(string format)
    {
        var yaml = $$"""
            openapi: "3.0.0"
            info: { title: Integer enums, version: "1" }
            paths: {}
            components:
              schemas:
                Request:
                  type: object
                  properties:
                    level: { type: integer, format: {{format}}, enum: [5, 10], minimum: 5, maximum: 10 }
            """;

        var (result, _) = GeneratorTestHelper.RunGenerator(NoOpHandlerImpl, [("openapi.yaml", yaml)]);
        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");
        Assert.That(source, Does.Not.Contain("Range("));
        Assert.That(source, Does.Contain("enum RequestLevel"));
    }

    // ── Array constraint tests (YAML) ─────────────────────────────────────

    [Test]
    public void ArrayPropertyWithBothMinAndMaxItemsEmitsCollectionLength()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", ArrayConstraintsYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(source, Does.Contain("[global::MinimalOpenAPI.CollectionLength(1, 50)]"));
    }

    [Test]
    public void ArrayPropertyWithOnlyMinItemsEmitsCollectionLength()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", ArrayConstraintsYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(source, Does.Contain("[global::MinimalOpenAPI.CollectionLength(1, int.MaxValue)]"));
    }

    [Test]
    public void ArrayPropertyWithOnlyMaxItemsEmitsCollectionLength()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", ArrayConstraintsYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(source, Does.Contain("[global::MinimalOpenAPI.CollectionLength(0, 20)]"));
    }

    // ── Parameters record constraint tests (YAML) ─────────────────────────

    [Test]
    public void QueryStringParameterWithLengthConstraintsEmitsStringLength()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", QueryParameterConstraintsYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "SearchEndpointBase.g.cs");

        Assert.That(source, Does.Contain("[global::System.ComponentModel.DataAnnotations.StringLength(200, MinimumLength = 1)]"));
    }

    [Test]
    public void QueryIntegerParameterWithRangeEmitsRangeAttribute()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", QueryParameterConstraintsYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "SearchEndpointBase.g.cs");

        Assert.That(source, Does.Contain("[global::System.ComponentModel.DataAnnotations.Range(1, 100)]"));
    }

    [Test]
    public void QueryStringParameterWithPatternEmitsRegularExpression()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", QueryParameterConstraintsYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "SearchEndpointBase.g.cs");

        Assert.That(source, Does.Contain("[global::System.ComponentModel.DataAnnotations.RegularExpression("));
        Assert.That(source, Does.Contain("^[a-z]+$"));
    }

    // ── JSON parser parity test ───────────────────────────────────────────

    [Test]
    public void JsonParserEmitsStringLengthAttributeLikeYamlParser()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.json", JsonStringConstraints)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(source, Does.Contain("[global::System.ComponentModel.DataAnnotations.StringLength(100, MinimumLength = 1)]"));
    }

    // ── No constraint: attributes must not appear ─────────────────────────

    [Test]
    public void PropertyWithNoConstraintsEmitsNoValidationAttributes()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: NoOpHandlerImpl,
            additionalFiles: [("openapi.yaml", OpenApiFixtures.GetClientYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");

        Assert.That(source, Does.Not.Contain("DataAnnotations"));
    }
}