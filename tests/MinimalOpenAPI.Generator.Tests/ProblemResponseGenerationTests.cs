namespace MinimalOpenAPI.Generator.Tests;

[TestFixture]
public class ProblemResponseGenerationTests
{
    [Test]
    public void ApplicationProblemJsonResponses_GenerateStatusSpecificProblemWrappers_WithStronglyTypedPayloads()
    {
        var (result, output) = GeneratorTestHelper.RunGenerator(
            userSource: "",
            additionalFiles: [("openapi.yaml", ProblemResponsesYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "GetBookEndpointBase.g.cs");

        Assert.That(source, Does.Contain("public virtual"));
        Assert.That(source, Does.Contain("HandleAsync("));
        Assert.That(source, Does.Contain("Results<"));
        Assert.That(source, Does.Contain("Ok<global::TestProject.Openapi.Contracts.Book>"));
        Assert.That(source, Does.Contain("BadRequestProblem"));
        Assert.That(source, Does.Contain("NotFoundProblem"));
        Assert.That(source, Does.Contain("ConflictProblem"));
        Assert.That(source, Does.Not.Contain("HttpResults.BadRequest<"));
        Assert.That(source, Does.Not.Contain("HttpResults.NotFound<"));
        Assert.That(source, Does.Not.Contain("HttpResults.Conflict<"));

        Assert.That(source, Does.Contain("public sealed class BadRequestProblem"));
        Assert.That(source, Does.Contain("IValueHttpResult<global::Microsoft.AspNetCore.Mvc.ProblemDetails>"));
        Assert.That(source, Does.Contain("Value.Status ??= global::Microsoft.AspNetCore.Http.StatusCodes.Status400BadRequest;"));

        Assert.That(source, Does.Contain("public sealed record NotFoundResponse"));
        Assert.That(source, Does.Contain("public sealed class NotFoundProblem"));
        Assert.That(source, Does.Contain("IValueHttpResult<NotFoundResponse>"));

        Assert.That(source, Does.Contain("public sealed class ConflictProblem"));
        Assert.That(source, Does.Contain("IValueHttpResult<global::TestProject.Openapi.Contracts.BookLockedProblem>"));

        Assert.That(source, Does.Contain("httpContext.Response.StatusCode = global::Microsoft.AspNetCore.Http.StatusCodes.Status400BadRequest;"));
        Assert.That(source, Does.Contain("httpContext.Response.StatusCode = global::Microsoft.AspNetCore.Http.StatusCodes.Status404NotFound;"));
        Assert.That(source, Does.Contain("httpContext.Response.StatusCode = global::Microsoft.AspNetCore.Http.StatusCodes.Status409Conflict;"));
        Assert.That(source, Does.Contain("global::Microsoft.AspNetCore.Http.HttpResponseJsonExtensions.WriteAsJsonAsync("));
        Assert.That(source, Does.Not.Contain("httpContext.Response.WriteAsJsonAsync("));
        Assert.That(source, Does.Contain("GetJsonTypeInfo<global::Microsoft.AspNetCore.Mvc.ProblemDetails>(options)"));
        Assert.That(source, Does.Contain("GetJsonTypeInfo<NotFoundResponse>(options)"));
        Assert.That(source, Does.Not.Contain("options: null"));
        Assert.That(source, Does.Contain("contentType: \"application/problem+json\""));
        // #202: ProblemDetails payloads go through the application's IProblemDetailsService first, as in ProblemHttpResult.
        Assert.That(source, Does.Contain("(object?)Value is global::Microsoft.AspNetCore.Mvc.ProblemDetails problemDetails"));
        Assert.That(source, Does.Contain("GetService<global::Microsoft.AspNetCore.Http.IProblemDetailsService>(httpContext.RequestServices)"));
        Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
    }

    [Test]
    public void ApplicationProblemJsonResponses_GenerateProblemMetadataPayloadTypeAndContentType()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: "",
            additionalFiles: [("openapi.yaml", ProblemResponsesYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "EndpointMapping.g.cs");

        Assert.That(source, Does.Contain(".Produces<global::TestProject.Openapi.Contracts.Book>(global::Microsoft.AspNetCore.Http.StatusCodes.Status200OK)"));
        Assert.That(source, Does.Contain(".Produces<global::Microsoft.AspNetCore.Mvc.ProblemDetails>(global::Microsoft.AspNetCore.Http.StatusCodes.Status400BadRequest, \"application/problem+json\")"));
        Assert.That(source, Does.Contain(".Produces<global::TestProject.Openapi.Endpoints.GetBookEndpointBase.NotFoundResponse>(global::Microsoft.AspNetCore.Http.StatusCodes.Status404NotFound, \"application/problem+json\")"));
        Assert.That(source, Does.Contain(".Produces<global::TestProject.Openapi.Contracts.BookLockedProblem>(global::Microsoft.AspNetCore.Http.StatusCodes.Status409Conflict, \"application/problem+json\")"));
    }

    [Test]
    public void NullableProblemPayloads_CompileAndKeepNullableValueTypeMetadata()
    {
        // A nullable reference payload cannot appear in typeof (CS8639); the wrapper resolves metadata through typeof(T)
        // in a generic helper, which keeps Nullable<int> for a nullable value-type payload.
        const string yaml = """
            openapi: "3.0.0"
            info: { title: Problems, version: "1" }
            paths:
              /things:
                get:
                  operationId: getThing
                  responses:
                    "204": { description: Done. }
                    "409":
                      description: Conflict details.
                      content:
                        application/problem+json:
                          schema:
                            type: object
                            nullable: true
                            additionalProperties: { type: string }
                    "422":
                      description: A code.
                      content:
                        application/problem+json:
                          schema: { type: integer, format: int32, nullable: true }
            """;
        var (result, output) = GeneratorTestHelper.RunGenerator(userSource: "", additionalFiles: [("openapi.yaml", yaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "GetThingEndpointBase.g.cs");
        Assert.Multiple(() =>
        {
            Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
            Assert.That(source, Does.Contain("GetJsonTypeInfo<global::System.Collections.Generic.Dictionary<string, string>?>(options)"));
            Assert.That(source, Does.Contain("GetJsonTypeInfo<int?>(options)"));
            Assert.That(source, Does.Not.Contain("typeof(global::System.Collections.Generic.Dictionary<string, string>?)"));
        });
    }

    [Test]
    public void MappedProblemComponents_UseTheMappedClrTypes_InWrappersMetadataAndJsonContext()
    {
        // #201: a problem payload resolves <MinimalOpenApiType> like every other response payload.
        var (result, output) = GeneratorTestHelper.RunGenerator(
            userSource: "",
            additionalFiles: [("openapi.yaml", MappedProblemsYaml)],
            additionalReferences: GeneratorTestHelper.FrameworkReferences,
            typeMappings:
            [
                (null, "ProblemDetails", "Microsoft.AspNetCore.Mvc.ProblemDetails"),
                (null, "ValidationProblem", "Microsoft.AspNetCore.Http.HttpValidationProblemDetails"),
            ]);

        var handler = GeneratorTestHelper.GetGeneratedSource(result, "GetItemEndpointBase.g.cs");
        var mapping = GeneratorTestHelper.GetGeneratedSource(result, "EndpointMapping.g.cs");
        var dtos = GeneratorTestHelper.GetGeneratedSource(result, "Dtos.g.cs");
        var errors = GeneratorTestHelper.GetCompilationErrors(output);

        Assert.Multiple(() =>
        {
            Assert.That(result.Diagnostics.Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error), Is.Empty, string.Join(Environment.NewLine, result.Diagnostics));
            Assert.That(errors, Is.Empty, string.Join(Environment.NewLine, errors));
            Assert.That(dtos, Does.Not.Match(@"\brecord (ProblemDetails|ValidationProblem)\b"));
            Assert.That(handler, Does.Contain("public NotFoundProblem(global::Microsoft.AspNetCore.Mvc.ProblemDetails value)"));
            Assert.That(handler, Does.Contain("IValueHttpResult<global::Microsoft.AspNetCore.Mvc.ProblemDetails>"));
            Assert.That(handler, Does.Contain("public BadRequestProblem(global::Microsoft.AspNetCore.Http.HttpValidationProblemDetails value)"));
            Assert.That(handler, Does.Contain("public ConflictProblem(global::Microsoft.AspNetCore.Mvc.ProblemDetails? value)"), "nullable reference wrapper");
            Assert.That(handler, Does.Not.Contain("Contracts.ProblemDetails"));
            Assert.That(handler, Does.Not.Contain("Contracts.ValidationProblem"));
            Assert.That(mapping, Does.Contain(".Produces<global::Microsoft.AspNetCore.Mvc.ProblemDetails>(global::Microsoft.AspNetCore.Http.StatusCodes.Status404NotFound, \"application/problem+json\")"));
            Assert.That(mapping, Does.Contain(".Produces<global::Microsoft.AspNetCore.Http.HttpValidationProblemDetails>(global::Microsoft.AspNetCore.Http.StatusCodes.Status400BadRequest, \"application/problem+json\")"));
        });
    }

    [TestCase("Auto")]
    [TestCase("Split")]
    public void DirectionalProblemComponents_UseTheResponseVariant(string readWriteSchemaHandling)
    {
        var (result, output) = GeneratorTestHelper.RunGenerator(
            userSource: "",
            additionalFiles: [("openapi.yaml", DirectionalProblemYaml)],
            readWriteSchemaHandling: readWriteSchemaHandling);

        var handler = GeneratorTestHelper.GetGeneratedSource(result, "SubmitReportEndpointBase.g.cs");
        var mapping = GeneratorTestHelper.GetGeneratedSource(result, "EndpointMapping.g.cs");
        var errors = GeneratorTestHelper.GetCompilationErrors(output);

        Assert.Multiple(() =>
        {
            Assert.That(errors, Is.Empty, string.Join(Environment.NewLine, errors));
            Assert.That(handler, Does.Contain("public ConflictProblem(global::TestProject.Openapi.Contracts.ReportResponse value)"));
            Assert.That(mapping, Does.Contain(".Produces<global::TestProject.Openapi.Contracts.ReportResponse>(global::Microsoft.AspNetCore.Http.StatusCodes.Status409Conflict, \"application/problem+json\")"));
        });
    }

    [Test]
    public void ProblemPayloadsReferencingNamedScalarAndDictionarySchemas_UseTheirClrTypes()
    {
        const string yaml = """
            openapi: "3.0.3"
            info: { title: Problems, version: "1" }
            paths:
              /things:
                get:
                  operationId: getThing
                  responses:
                    "204": { description: Done. }
                    "409":
                      description: Conflict details.
                      content:
                        application/problem+json:
                          schema: { $ref: "#/components/schemas/ProblemFields" }
                    "422":
                      description: A code.
                      content:
                        application/problem+json:
                          schema: { $ref: "#/components/schemas/ProblemCode" }
            components:
              schemas:
                ProblemFields:
                  type: object
                  additionalProperties: { type: string }
                ProblemCode: { type: string }
            """;
        var (result, output) = GeneratorTestHelper.RunGenerator(userSource: "", additionalFiles: [("openapi.yaml", yaml)]);

        var handler = GeneratorTestHelper.GetGeneratedSource(result, "GetThingEndpointBase.g.cs");
        var errors = GeneratorTestHelper.GetCompilationErrors(output);
        Assert.Multiple(() =>
        {
            Assert.That(errors, Is.Empty, string.Join(Environment.NewLine, errors));
            Assert.That(handler, Does.Contain("public ConflictProblem(global::System.Collections.Generic.Dictionary<string, string> value)"));
            Assert.That(handler, Does.Contain("public UnprocessableEntityProblem(string value)"));
        });
    }

    [Test]
    public void UnknownProblemStatus_UsesStatusCodeFallbackName()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: "",
            additionalFiles: [("openapi.yaml", UnknownProblemStatusYaml)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "RedirectHintEndpointBase.g.cs");

        Assert.That(source, Does.Contain("Status302Problem"));
        Assert.That(source, Does.Not.Contain("RedirectProblem"));
        Assert.That(source, Does.Contain("public int? StatusCode => global::Microsoft.AspNetCore.Http.StatusCodes.Status302Found;"));
        Assert.That(source, Does.Contain("contentType: \"application/problem+json\""));
    }

    [Test]
    public void ApplicationJsonResponses_RemainUnchanged_AndDoNotGenerateProblemWrappers()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: "",
            additionalFiles: [("openapi.yaml", JsonOnlyResponsesYaml)]);

        var handlerBaseSource = GeneratorTestHelper.GetGeneratedSource(result, "GetOrderEndpointBase.g.cs");
        var endpointMappingSource = GeneratorTestHelper.GetGeneratedSource(result, "EndpointMapping.g.cs");

        Assert.That(handlerBaseSource, Does.Contain("HttpResults.BadRequest<global::TestProject.Openapi.Contracts.OrderValidationError>"));
        Assert.That(handlerBaseSource, Does.Not.Contain("BadRequestProblem"));
        Assert.That(endpointMappingSource, Does.Contain(".Produces<global::TestProject.Openapi.Contracts.OrderValidationError>(global::Microsoft.AspNetCore.Http.StatusCodes.Status400BadRequest)"));
        Assert.That(endpointMappingSource, Does.Not.Contain("application/problem+json"));
    }

    [Test]
    public void JsonParser_PreservesProblemContentType_ForProblemWrapperGeneration()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: "",
            additionalFiles: [("openapi.json", ProblemResponsesJson)]);

        var source = GeneratorTestHelper.GetGeneratedSource(result, "GetBookEndpointBase.g.cs");

        Assert.That(source, Does.Contain("BadRequestProblem"));
        Assert.That(source, Does.Contain("IValueHttpResult<global::Microsoft.AspNetCore.Mvc.ProblemDetails>"));
    }

    private const string ProblemResponsesYaml = """
        openapi: "3.0.0"
        info:
          title: Test
          version: "1.0"
        paths:
          /books/{bookId}:
            get:
              operationId: getBook
              parameters:
                - name: bookId
                  in: path
                  required: true
                  schema:
                    type: string
                    format: uuid
              responses:
                "200":
                  description: Book found
                  content:
                    application/json:
                      schema:
                        $ref: "#/components/schemas/Book"
                "400":
                  description: Invalid request
                  content:
                    application/problem+json: {}
                "404":
                  description: Book not found
                  content:
                    application/problem+json:
                      schema:
                        type: object
                        required: [title, status, missingBookId]
                        properties:
                          title:
                            type: string
                          status:
                            type: integer
                            format: int32
                          detail:
                            type: string
                            nullable: true
                          missingBookId:
                            type: string
                            format: uuid
                "409":
                  description: Book is locked
                  content:
                    application/problem+json:
                      schema:
                        $ref: "#/components/schemas/BookLockedProblem"
        components:
          schemas:
            Book:
              type: object
              required: [id, title]
              properties:
                id:
                  type: string
                  format: uuid
                title:
                  type: string
            BookLockedProblem:
              type: object
              required: [title, status, lockOwner]
              properties:
                title:
                  type: string
                status:
                  type: integer
                  format: int32
                detail:
                  type: string
                  nullable: true
                lockOwner:
                  type: string
        """;

    // The DocDrop reproduction of #201, extended with a validation problem and a nullable reference wrapper.
    private const string MappedProblemsYaml = """
        openapi: "3.0.3"
        info: { title: Repro, version: "1.0.0" }
        paths:
          /items/{id}:
            get:
              operationId: getItem
              parameters:
                - name: id
                  in: path
                  required: true
                  schema: { type: string, format: uuid }
              responses:
                "204": { description: Found }
                "400":
                  description: Invalid
                  content:
                    application/problem+json:
                      schema: { $ref: "#/components/schemas/ValidationProblem" }
                "404":
                  description: Not found
                  content:
                    application/problem+json:
                      schema: { $ref: "#/components/schemas/ProblemDetails" }
                "409":
                  description: Conflict
                  content:
                    application/problem+json:
                      schema:
                        nullable: true
                        allOf:
                          - $ref: "#/components/schemas/ProblemDetails"
        components:
          schemas:
            ProblemDetails:
              type: object
              properties:
                type: { type: string }
                title: { type: string }
                status: { type: integer, format: int32 }
                detail: { type: string }
                instance: { type: string }
            ValidationProblem:
              allOf:
                - $ref: "#/components/schemas/ProblemDetails"
                - type: object
                  properties:
                    errors:
                      type: object
                      additionalProperties:
                        type: array
                        items: { type: string }
        """;

    private const string DirectionalProblemYaml = """
        openapi: "3.0.3"
        info: { title: Directional, version: "1.0.0" }
        paths:
          /reports:
            post:
              operationId: submitReport
              requestBody:
                required: true
                content:
                  application/json:
                    schema: { $ref: "#/components/schemas/Report" }
              responses:
                "204": { description: Accepted }
                "409":
                  description: A conflicting report
                  content:
                    application/problem+json:
                      schema: { $ref: "#/components/schemas/Report" }
        components:
          schemas:
            Report:
              type: object
              required: [title]
              properties:
                id: { type: string, readOnly: true }
                title: { type: string }
                secret: { type: string, writeOnly: true }
        """;

    private const string UnknownProblemStatusYaml = """
        openapi: "3.0.0"
        info:
          title: Test
          version: "1.0"
        paths:
          /redirect-hint:
            get:
              operationId: redirectHint
              responses:
                "302":
                  description: Redirect represented as problem response
                  content:
                    application/problem+json: {}
        """;

    private const string JsonOnlyResponsesYaml = """
        openapi: "3.0.0"
        info:
          title: Test
          version: "1.0"
        paths:
          /orders/{id}:
            get:
              operationId: getOrder
              parameters:
                - name: id
                  in: path
                  required: true
                  schema:
                    type: string
                    format: uuid
              responses:
                "200":
                  description: Ok
                  content:
                    application/json:
                      schema:
                        $ref: "#/components/schemas/Order"
                "400":
                  description: Validation error
                  content:
                    application/json:
                      schema:
                        $ref: "#/components/schemas/OrderValidationError"
        components:
          schemas:
            Order:
              type: object
              required: [id]
              properties:
                id:
                  type: string
                  format: uuid
            OrderValidationError:
              type: object
              required: [message]
              properties:
                message:
                  type: string
        """;

    private const string ProblemResponsesJson = """
        {
          "openapi": "3.0.0",
          "info": {
            "title": "Test",
            "version": "1.0"
          },
          "paths": {
            "/books/{bookId}": {
              "get": {
                "operationId": "getBook",
                "parameters": [
                  {
                    "name": "bookId",
                    "in": "path",
                    "required": true,
                    "schema": {
                      "type": "string",
                      "format": "uuid"
                    }
                  }
                ],
                "responses": {
                  "400": {
                    "description": "Invalid request",
                    "content": {
                      "application/problem+json": {}
                    }
                  }
                }
              }
            }
          }
        }
        """;
}