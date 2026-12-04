namespace MinimalOpenAPI.Generator.Tests;

/// <summary>
/// The multipart binding model carries the authored constraints, so ASP.NET Core validation
/// (<c>AddValidation()</c>) validates multipart requests like any other bound model (#151).
/// </summary>
[TestFixture]
public class MultipartValidationAttributeTests
{
    private const string Contract = """
        openapi: "3.0.0"
        info: { title: Uploads, version: "1" }
        paths:
          /uploads:
            post:
              operationId: upload
              requestBody:
                required: true
                content:
                  multipart/form-data:
                    schema:
                      type: object
                      properties:
                        title: { type: string, minLength: 3 }
                        count: { type: integer, minimum: 1, maximum: 10 }
                        scores:
                          type: array
                          maxItems: 2
                          items: { type: integer }
                        tags:
                          type: array
                          maxItems: 2
                          items: { type: string }
                        labels:
                          type: array
                          items: { type: string }
                        attachments:
                          type: array
                          maxItems: 1
                          items: { type: string, format: binary }
                        details:
                          type: object
                          properties:
                            name: { type: string, maxLength: 5 }
              responses:
                "204": { description: Uploaded. }
        """;

    private static string Mapping()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator("", [("openapi.yaml", Contract)]);
        return GeneratorTestHelper.GetGeneratedSource(result, "EndpointMapping.g.cs").ReplaceLineEndings("\n");
    }

    [Test]
    public void Bound_leaves_carry_their_constraints()
    {
        var mapping = Mapping();
        const string Indent = "            ";

        Assert.Multiple(() =>
        {
            Assert.That(mapping, Does.Contain($"{Indent}[global::Microsoft.AspNetCore.Mvc.FromForm(Name = \"title\")]\n{Indent}[global::System.ComponentModel.DataAnnotations.MinLength(3)]\n{Indent}public string? Title {{ get; init; }}"));
            Assert.That(mapping, Does.Contain($"{Indent}[global::Microsoft.AspNetCore.Mvc.FromForm(Name = \"count\")]\n{Indent}[global::System.ComponentModel.DataAnnotations.Range(1, 10)]\n"));
            Assert.That(mapping, Does.Contain($"{Indent}[global::System.ComponentModel.DataAnnotations.MaxLength(2)]\n{Indent}public int[]? Scores => (Form.ContainsKey(\"scores\") ? ScoresBound : null);"));
            Assert.That(mapping, Does.Contain($"{Indent}[global::Microsoft.AspNetCore.Mvc.FromForm(Name = \"scores\")]\n{Indent}public int[]? ScoresBound {{ get; init; }}"));
            Assert.That(mapping, Does.Contain($"{Indent}[global::Microsoft.AspNetCore.Mvc.FromForm(Name = \"details.name\")]\n{Indent}[global::System.ComponentModel.DataAnnotations.MaxLength(5)]\n{Indent}public string? Details_Name {{ get; init; }}"));
        });
    }

    [Test]
    public void Constrained_string_and_file_arrays_are_validated_through_get_only_properties()
    {
        var mapping = Mapping();

        Assert.Multiple(() =>
        {
            // Not bound (the .NET 10 string[] form-binding defect), but visible to validation.
            Assert.That(mapping, Does.Contain("[global::System.ComponentModel.DataAnnotations.MaxLength(2)]\n            public string[]? Tags => MinimalOpenApiGeneratedEndpointRouteBuilderExtensions.GetFormStrings(Form, \"tags\");"));
            Assert.That(mapping, Does.Contain("[global::System.ComponentModel.DataAnnotations.MaxLength(1)]\n            public global::System.Collections.Generic.IReadOnlyList<global::Microsoft.AspNetCore.Http.IFormFile>? Attachments => Form.Files.GetFiles(\"attachments\") is { Count: > 0 } files ? files : null;"));
            Assert.That(mapping, Does.Not.Contain("public string[]? Labels =>"), "unconstrained arrays need no property");
            Assert.That(mapping, Does.Not.Contain("FromForm(Name = \"tags\")"));
        });
    }

    [Test]
    public void The_binding_model_is_public_but_hidden()
    {
        var mapping = Mapping();

        Assert.That(mapping, Does.Contain("[global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]\n        public sealed class Request : global::MinimalOpenAPI.IHandlerArgument<global::TestProject.Openapi.Endpoints.UploadEndpointBase.Request>"));
    }
}