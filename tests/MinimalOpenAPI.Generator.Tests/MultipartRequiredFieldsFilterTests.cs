namespace MinimalOpenAPI.Generator.Tests;

/// <summary>
/// The endpoint mapping enforces the OpenAPI <c>required</c> list of multipart form bodies with a
/// generated endpoint filter, so handlers never receive a <see langword="null"/> or incomplete
/// <c>Request</c> (#121).
/// </summary>
[TestFixture]
public class MultipartRequiredFieldsFilterTests
{
    private const string Contract = """
        openapi: "3.0.0"
        info: { title: Uploads, version: "1" }
        paths:
          /albums/{albumId}/photos:
            post:
              operationId: uploadPhotos
              parameters:
                - { name: albumId, in: path, required: true, schema: { type: integer } }
                - { name: overwrite, in: query, schema: { type: boolean } }
              requestBody:
                required: true
                content:
                  multipart/form-data:
                    schema:
                      type: object
                      required: [cover, pages, count, details]
                      properties:
                        cover: { type: string, format: binary }
                        pages:
                          type: array
                          items: { type: string, format: binary }
                        count: { type: integer }
                        caption: { type: string }
                        details:
                          type: object
                          required: [title]
                          properties:
                            title: { type: string }
                            notes: { type: string }
                        location: { $ref: '#/components/schemas/Location' }
              responses:
                "204": { description: Uploaded. }
          /notes:
            post:
              operationId: uploadNote
              requestBody:
                required: true
                content:
                  multipart/form-data:
                    schema:
                      type: object
                      properties:
                        note: { type: string }
              responses:
                "204": { description: Uploaded. }
          /json:
            post:
              operationId: postJson
              requestBody:
                required: true
                content:
                  application/json:
                    schema:
                      type: object
                      required: [name]
                      properties:
                        name: { type: string }
              responses:
                "204": { description: Created. }
        components:
          schemas:
            Location:
              type: object
              required: [latitude, longitude]
              properties:
                latitude: { type: number }
                longitude: { type: number }
        """;

    private static string Mapping()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator("", [("openapi.yaml", Contract)]);
        return GeneratorTestHelper.GetGeneratedSource(result, "EndpointMapping.g.cs");
    }

    private static string Section(string mapping, string operationId, string nextOperationId)
    {
        var start = mapping.IndexOf($"// {operationId}", StringComparison.Ordinal);
        var end = mapping.IndexOf($"// {nextOperationId}", start, StringComparison.Ordinal);
        Assert.That(start, Is.GreaterThanOrEqualTo(0));
        Assert.That(end, Is.GreaterThan(start));
        return mapping[start..end];
    }

    [Test]
    public void MultipartOperation_ChecksEachRequiredFieldKind()
    {
        var section = Section(Mapping(), "uploadPhotos", "uploadNote");

        Assert.Multiple(() =>
        {
            Assert.That(section, Does.Contain("global::Microsoft.AspNetCore.Http.EndpointFilterExtensions.AddEndpointFilter(uploadPhotosEndpointBase, static async (context, next) =>"));
            Assert.That(section, Does.Contain("if (form.Files.GetFile(\"cover\") is null)"));
            Assert.That(section, Does.Contain("if (form.Files.GetFiles(\"pages\").Count == 0)"));
            Assert.That(section, Does.Contain("if (!form.ContainsKey(\"count\") || HasEmptyFormValue(form, \"count\"))"), "value-type fields are checked by key presence and must not be empty");
            Assert.That(section, Does.Not.Contain("\"caption\""), "optional fields are not checked");
            Assert.That(section, Does.Contain("return global::Microsoft.AspNetCore.Http.TypedResults.ValidationProblem(errors);"));
        });
    }

    [Test]
    public void MultipartOperation_ChecksNestedObjects()
    {
        var section = Section(Mapping(), "uploadPhotos", "uploadNote");

        Assert.Multiple(() =>
        {
            // Required nested object: must be present, and then its own required fields too.
            Assert.That(section, Does.Contain("if (!HasFormFieldsWithPrefix(form, \"details.\"))"));
            Assert.That(section, Does.Contain("if (!form.ContainsKey(\"details.title\"))"));
            Assert.That(section, Does.Not.Contain("\"details.notes\""));

            // Optional $ref nested object: its required fields are checked only when it is present.
            Assert.That(section, Does.Contain("if (HasFormFieldsWithPrefix(form, \"location.\"))"));
            Assert.That(section, Does.Contain("if (!form.ContainsKey(\"location.latitude\") || HasEmptyFormValue(form, \"location.latitude\"))"));
            Assert.That(section, Does.Contain("if (!form.ContainsKey(\"location.longitude\") || HasEmptyFormValue(form, \"location.longitude\"))"));
        });
    }

    [Test]
    public void FormRecordWithRequiredMembers_IsNotReplacedWhenNull()
    {
        var section = Section(Mapping(), "uploadPhotos", "uploadNote");

        Assert.That(section, Does.Not.Contain("??= new"));
    }

    [Test]
    public void FormRecordWithoutRequiredMembers_IsAlwaysReconstructed()
    {
        // The [AsParameters] binding model is never null, so the handler always receives a record.
        var section = Section(Mapping(), "uploadNote", "postJson");

        Assert.Multiple(() =>
        {
            Assert.That(section, Does.Contain("[global::Microsoft.AspNetCore.Http.AsParameters] MinimalOpenApiEndpointBindings.UploadNoteEndpointBinding.Request request,"));
            Assert.That(section, Does.Not.Contain("??= new"));
        });
    }

    [Test]
    public void BindingModel_FollowsPathParametersAndTheParameterRecord()
    {
        var section = Section(Mapping(), "uploadPhotos", "uploadNote");

        Assert.Multiple(() =>
        {
            Assert.That(section.IndexOf("UploadPhotosEndpointBase.Parameters parameters,", StringComparison.Ordinal),
                Is.GreaterThan(0).And.LessThan(section.IndexOf("[global::Microsoft.AspNetCore.Http.AsParameters] MinimalOpenApiEndpointBindings.UploadPhotosEndpointBinding.Request request,", StringComparison.Ordinal)));
            Assert.That(section, Does.Contain("=> handler.HandleAsync(albumId, parameters, ((global::MinimalOpenAPI.IHandlerArgument<global::TestProject.Openapi.Endpoints.UploadPhotosEndpointBase.Request>)request).ToHandlerArgument(), ct));"));
        });
    }

    [Test]
    public void MultipartOperation_RejectsFailedAntiforgeryValidationWithBadRequest()
    {
        // dotnet/aspnetcore#58441: the Request Delegate Generator answers a failed antiforgery validation with a 500.
        var mapping = Mapping();

        Assert.Multiple(() =>
        {
            Assert.That(Section(mapping, "uploadPhotos", "uploadNote"), Does.Contain("((global::Microsoft.AspNetCore.Builder.IEndpointConventionBuilder)uploadPhotosEndpointBase).Finally(RejectInvalidAntiforgeryToken);"));
            Assert.That(mapping, Does.Contain("internal static void RejectInvalidAntiforgeryToken(global::Microsoft.AspNetCore.Builder.EndpointBuilder builder)"));
            Assert.That(mapping, Does.Contain("IAntiforgeryValidationFeature>() is not { IsValid: false })"));
            Assert.That(mapping[mapping.IndexOf("// postJson", StringComparison.Ordinal)..], Does.Not.Contain("RejectInvalidAntiforgeryToken(endpointBuilder)"));
        });
    }

    [Test]
    public void JsonOperation_HasNoFormFilter()
    {
        var mapping = Mapping();
        var section = mapping[mapping.IndexOf("// postJson", StringComparison.Ordinal)..];

        Assert.That(section, Does.Not.Contain("AddEndpointFilter"));
    }

    [Test]
    public void SingleValuedFields_RejectRepeatedValues()
    {
        var section = Section(Mapping(), "uploadPhotos", "uploadNote");

        Assert.Multiple(() =>
        {
            Assert.That(section, Does.Contain("if (form[\"count\"].Count > 1)"));
            Assert.That(section, Does.Contain("The count field accepts a single value."));
            Assert.That(section, Does.Not.Contain("form[\"caption\"].Count"), "repeated strings are joined, as by a handwritten endpoint");
        });
    }

    private const string SharedComponentContract = """
        openapi: "3.0.0"
        info: { title: Shipments, version: "1" }
        paths:
          /shipments:
            post:
              operationId: createShipment
              requestBody:
                required: true
                content:
                  multipart/form-data:
                    schema:
                      type: object
                      required: [sender, recipient]
                      properties:
                        sender: { $ref: '#/components/schemas/Party' }
                        recipient: { $ref: '#/components/schemas/Party' }
                        minimalOpenApiGeneratedEndpointRouteBuilderExtensions: { type: string }
                        labels: { type: array, items: { type: string } }
              responses:
                "204": { description: Created. }
        components:
          schemas:
            Party:
              type: object
              properties:
                address:
                  type: object
                  required: [city]
                  properties:
                    city: { type: string }
        """;

    [Test]
    public void ReusedNestedRecords_BindEachOccurrenceByItsPath()
    {
        var (result, output) = GeneratorTestHelper.RunGenerator("", [("openapi.yaml", SharedComponentContract)]);
        var mapping = GeneratorTestHelper.GetGeneratedSource(result, "EndpointMapping.g.cs");

        Assert.Multiple(() =>
        {
            Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
            Assert.That(mapping, Does.Contain("[global::Microsoft.AspNetCore.Mvc.FromForm(Name = \"sender.address.city\")]"));
            Assert.That(mapping, Does.Contain("[global::Microsoft.AspNetCore.Mvc.FromForm(Name = \"recipient.address.city\")]"));
            Assert.That(mapping, Does.Contain("City = Sender_Address_City!,"));
            Assert.That(mapping, Does.Contain("City = Recipient_Address_City!,"));
            Assert.That(mapping, Does.Contain("public string? MinimalOpenApiGeneratedEndpointRouteBuilderExtensions2 { get; init; }"),
                "a field cannot shadow the class of the helpers the projection calls");
        });
    }

    [Test]
    public void FormPrefixHelper_IsEmittedOnlyWhenMultipartOperationsExist()
    {
        Assert.That(Mapping(), Does.Contain("internal static bool HasFormFieldsWithPrefix("));

        var (result, _) = GeneratorTestHelper.RunGenerator("", [("openapi.yaml", OpenApiFixtures.GetClientYaml)]);
        Assert.That(GeneratorTestHelper.GetGeneratedSource(result, "EndpointMapping.g.cs"), Does.Not.Contain("HasFormFieldsWithPrefix"));
    }
}