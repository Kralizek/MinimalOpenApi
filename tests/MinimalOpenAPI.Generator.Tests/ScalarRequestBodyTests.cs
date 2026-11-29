namespace MinimalOpenAPI.Generator.Tests;

/// <summary>
/// JSON request bodies are bound explicitly from the body. Minimal APIs otherwise infer the route or
/// query string for types they can parse from text, so scalar bodies (strings, numbers, enums) were
/// never read from the request body.
/// </summary>
[TestFixture]
public class ScalarRequestBodyTests
{
    private const string Spec = """
        openapi: 3.0.3
        info: { title: Bodies, version: "1" }
        paths:
          /string:
            post:
              operationId: postString
              requestBody:
                required: true
                content:
                  application/json:
                    schema: { type: string }
              responses:
                "204": { description: Done }
          /number:
            post:
              operationId: postNumber
              requestBody:
                required: true
                content:
                  application/json:
                    schema: { type: integer }
              responses:
                "204": { description: Done }
          /state:
            post:
              operationId: postState
              requestBody:
                required: true
                content:
                  application/json:
                    schema: { $ref: '#/components/schemas/State' }
              responses:
                "204": { description: Done }
          /states:
            post:
              operationId: postStates
              requestBody:
                required: true
                content:
                  application/json:
                    schema:
                      type: array
                      items: { $ref: '#/components/schemas/State' }
              responses:
                "204": { description: Done }
          /order:
            post:
              operationId: postOrder
              requestBody:
                required: true
                content:
                  application/json:
                    schema: { $ref: '#/components/schemas/Order' }
              responses:
                "204": { description: Done }
        components:
          schemas:
            State: { type: string, enum: [in-transit, delivered] }
            Order:
              type: object
              properties:
                id: { type: integer }
        """;

    [TestCase("PostStringEndpointBase", "string request")]
    [TestCase("PostNumberEndpointBase", "int request")]
    [TestCase("PostStateEndpointBase", "global::TestProject.Openapi.Contracts.State request")]
    [TestCase("PostStatesEndpointBase", "global::TestProject.Openapi.Contracts.State[] request")]
    [TestCase("PostOrderEndpointBase", "global::TestProject.Openapi.Contracts.Order request")]
    public void Json_request_bodies_are_bound_from_the_body(string handler, string parameter)
    {
        var (result, compilation) = GeneratorTestHelper.RunGenerator(string.Empty, [("openapi.yaml", Spec)]);

        var mapping = GeneratorTestHelper.GetGeneratedSource(result, "EndpointMapping.g.cs");
        Assert.That(mapping, Does.Contain($"[global::Microsoft.AspNetCore.Mvc.FromBody] {parameter},"));
        Assert.That(GeneratorTestHelper.GetCompilationErrors(compilation), Is.Empty);

        // The handler signature is unchanged: the attribute only appears in the mapping delegate.
        var handlerSource = result.GeneratedTrees.Single(t => t.FilePath.EndsWith($"{handler}.g.cs", StringComparison.Ordinal)).GetText().ToString();
        Assert.That(handlerSource, Does.Not.Contain("FromBody"));
    }
}