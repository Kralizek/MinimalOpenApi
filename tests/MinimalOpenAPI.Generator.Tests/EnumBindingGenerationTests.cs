namespace MinimalOpenAPI.Generator.Tests;

/// <summary>
/// Route, query, header, cookie and form inputs of generated enums are bound with codec adapters
/// through binding models in the endpoint mapping (#141); handler signatures are unchanged.
/// </summary>
[TestFixture]
public class EnumBindingGenerationTests
{
    private const string Adapter = "global::MinimalOpenAPI.Enums.EnumParameter<global::TestProject.Openapi.Contracts.State, global::TestProject.Openapi.Contracts.MinimalOpenApiEnumCodecs.StateCodec>";

    private const string Spec = """
        openapi: 3.0.3
        info: { title: Binding, version: "1" }
        paths:
          /items/{state}:
            get:
              operationId: getItems
              parameters:
                - { name: state, in: path, required: true, schema: { $ref: '#/components/schemas/State' } }
                - { name: filter, in: query, schema: { $ref: '#/components/schemas/State' } }
                - name: many
                  in: query
                  required: true
                  schema: { type: array, items: { $ref: '#/components/schemas/State' } }
                - { name: X-State, in: header, required: true, schema: { $ref: '#/components/schemas/State' } }
                - { name: page, in: query, schema: { type: integer, default: 1, minimum: 1 } }
                - { name: mapped, in: query, schema: { $ref: '#/components/schemas/Mapped' } }
                - { name: inline, in: query, schema: { type: string, enum: [a, b] } }
              responses:
                "204": { description: Done }
          /plain/{id}:
            get:
              operationId: getPlain
              parameters:
                - { name: id, in: path, required: true, schema: { type: integer } }
                - { name: inline, in: query, schema: { type: string, enum: [a, b] } }
              responses:
                "204": { description: Done }
          /upload-optional:
            post:
              operationId: uploadOptional
              requestBody:
                content:
                  multipart/form-data:
                    schema:
                      type: object
                      properties:
                        optional: { $ref: '#/components/schemas/State' }
              responses:
                "204": { description: Done }
          /upload:
            post:
              operationId: upload
              requestBody:
                content:
                  multipart/form-data:
                    schema:
                      type: object
                      required: [state]
                      properties:
                        state: { $ref: '#/components/schemas/State' }
                        optional: { $ref: '#/components/schemas/State' }
                        meta:
                          type: object
                          properties:
                            kind: { $ref: '#/components/schemas/State' }
                        other:
                          type: object
                          properties:
                            note: { type: string }
              responses:
                "204": { description: Done }
        components:
          schemas:
            State: { type: string, enum: [in-transit, delivered] }
            Mapped: { type: string, enum: [x, y] }
        """;

    private static (string Mapping, string Handler) Generate()
    {
        var mapped = "namespace Domain; public enum Mapped { X, Y }";
        var (result, compilation) = GeneratorTestHelper.RunGenerator(mapped, [("openapi.yaml", Spec)],
            typeMappings: [("openapi.yaml", "Mapped", "Domain.Mapped")]);
        Assert.That(GeneratorTestHelper.GetCompilationErrors(compilation), Is.Empty);
        return (
            GeneratorTestHelper.GetGeneratedSource(result, "EndpointMapping.g.cs"),
            GeneratorTestHelper.GetGeneratedSource(result, "GetItemsEndpointBase.g.cs"));
    }

    [Test]
    public void Path_enums_bind_the_adapter_and_pass_its_value()
    {
        var (mapping, _) = Generate();

        Assert.That(mapping, Does.Contain($"static ({Adapter} state,"));
        Assert.That(mapping, Does.Contain("=> handler.HandleAsync(state, ((global::MinimalOpenAPI.IHandlerArgument<global::TestProject.Openapi.Endpoints.GetItemsEndpointBase.Parameters>)parameters).ToHandlerArgument(), ct));"));
    }

    [Test]
    public void Parameters_with_enums_bind_a_binding_model_projected_to_the_handler_record()
    {
        var (generated, handler) = Generate();
        var mapping = generated.ReplaceLineEndings("\n");
        const string Hidden = "[global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]";

        Assert.That(mapping, Does.Contain("[global::Microsoft.AspNetCore.Http.AsParameters] MinimalOpenApiEndpointBindings.GetItemsEndpointBinding.Parameters parameters,"));
        // Binding models are public, so the validation generator sees them on every SDK, but hidden from IntelliSense.
        Assert.That(mapping, Does.Contain("public static class MinimalOpenApiEndpointBindings"));
        Assert.That(mapping, Does.Contain(Hidden + "\n    public static class GetItemsEndpointBinding"));
        Assert.That(mapping, Does.Contain(Hidden + "\n        public sealed class Parameters"));
        Assert.That(mapping, Does.Not.Contain("internal static class GetItemsEndpointBinding"));
        Assert.That(mapping, Does.Contain("[global::Microsoft.AspNetCore.Mvc.FromQuery(Name = \"filter\")]"));
        Assert.That(mapping, Does.Contain($"public {Adapter}? Filter {{ get; init; }}"));
        Assert.That(mapping, Does.Contain($"public {Adapter}[] Many {{ get; init; }} = default!;"));
        Assert.That(mapping, Does.Contain("[global::Microsoft.AspNetCore.Mvc.FromHeader(Name = \"X-State\")]"));
        Assert.That(mapping, Does.Contain($"public {Adapter} XState {{ get; init; }} = default!;"));
        Assert.That(mapping, Does.Contain("public int? Page { get; init; } = 1;"), "non-enum parameters keep their type and default");
        Assert.That(mapping, Does.Contain("[global::System.ComponentModel.DataAnnotations.Range("), "and their validation attributes");
        Assert.That(mapping, Does.Contain("public global::Domain.Mapped? Mapped { get; init; }"), "mapped enums are not adapted");
        Assert.That(mapping, Does.Contain("public string? Inline { get; init; }"), "inline enum parameters are strings");
        Assert.That(mapping, Does.Contain("global::TestProject.Openapi.Endpoints.GetItemsEndpointBase.Parameters global::MinimalOpenAPI.IHandlerArgument<global::TestProject.Openapi.Endpoints.GetItemsEndpointBase.Parameters>.ToHandlerArgument() => new()"));
        Assert.That(mapping, Does.Contain("Filter = Filter,"));
        Assert.That(mapping, Does.Contain("Many = global::MinimalOpenAPI.Enums.EnumParameter.Unwrap(Many),"));
        Assert.That(mapping, Does.Contain("XState = XState,"));
        Assert.That(mapping, Does.Contain("Page = Page,"));

        // The handler's public types are unchanged.
        Assert.That(handler, Does.Contain("HandleAsync(global::TestProject.Openapi.Contracts.State state, Parameters parameters, global::System.Threading.CancellationToken cancellationToken)"));
        Assert.That(handler, Does.Contain("public global::TestProject.Openapi.Contracts.State? Filter { get; init; }"));
        Assert.That(handler, Does.Not.Contain("EnumParameter"));
    }

    [Test]
    public void Operations_without_generated_enum_inputs_are_mapped_as_before()
    {
        var (mapping, _) = Generate();

        Assert.That(mapping, Does.Contain("static (int id,"));
        Assert.That(mapping, Does.Contain("[global::Microsoft.AspNetCore.Http.AsParameters] global::TestProject.Openapi.Endpoints.GetPlainEndpointBase.Parameters parameters,"));
        Assert.That(mapping, Does.Contain("=> handler.HandleAsync(id, parameters, ct));"));
        Assert.That(mapping, Does.Not.Contain("GetPlainEndpointBinding"));
    }

    [Test]
    public void Multipart_enums_bind_field_by_field_and_reconstruct_the_handler_records()
    {
        var (mapping, _) = Generate();
        const string Optional = "global::MinimalOpenAPI.Enums.OptionalEnumParameter<global::TestProject.Openapi.Contracts.State, global::TestProject.Openapi.Contracts.MinimalOpenApiEnumCodecs.StateCodec>?";

        Assert.Multiple(() =>
        {
            Assert.That(mapping, Does.Contain("[global::Microsoft.AspNetCore.Http.AsParameters] MinimalOpenApiEndpointBindings.UploadEndpointBinding.Request request,"));
            Assert.That(mapping, Does.Contain("=> handler.HandleAsync(((global::MinimalOpenAPI.IHandlerArgument<global::TestProject.Openapi.Endpoints.UploadEndpointBase.Request>)request).ToHandlerArgument(), ct));"));
            // Every enum field binds an optional adapter: presence and emptiness of required fields are checked by the filter.
            Assert.That(mapping, Does.Contain($"public {Optional} State {{ get; init; }}"));
            Assert.That(mapping, Does.Contain("[global::Microsoft.AspNetCore.Mvc.FromForm(Name = \"state\")]"));
            Assert.That(mapping, Does.Contain($"public {Optional} Optional {{ get; init; }}"));
            Assert.That(mapping, Does.Contain($"public {Optional} Meta_Kind {{ get; init; }}"), "nested fields bind under their dotted form name");
            Assert.That(mapping, Does.Contain("[global::Microsoft.AspNetCore.Mvc.FromForm(Name = \"meta.kind\")]"));
            Assert.That(mapping, Does.Contain("public string? Other_Note { get; init; }"));
            Assert.That(mapping, Does.Contain("State = (State?.Value).GetValueOrDefault(),"));
            Assert.That(mapping, Does.Contain("Optional = Optional?.Value,"));
            Assert.That(mapping, Does.Contain("Meta = MinimalOpenApiGeneratedEndpointRouteBuilderExtensions.HasFormFieldsWithPrefix(Form, \"meta.\")"), "a nested record exists when any of its fields is posted");
            Assert.That(mapping, Does.Contain("new global::TestProject.Openapi.Endpoints.UploadEndpointBase.RequestOther"));
            Assert.That(mapping, Does.Not.Contain("[global::Microsoft.AspNetCore.Mvc.FromForm] "), "no complex form binding (RDG003)");
        });
    }

    [Test]
    public void The_required_field_filter_checks_the_form_itself()
    {
        var (mapping, _) = Generate();

        // An [AsParameters] binding model is never null, so no empty record has to be substituted.
        Assert.That(mapping, Does.Contain("if (!form.ContainsKey(\"state\") || HasEmptyFormValue(form, \"state\"))"));
        Assert.That(mapping, Does.Not.Contain("??= new"));
    }

    [Test]
    public void Inputs_named_like_the_projection_method_still_compile()
    {
        // Binding models implement IHandlerArgument<T>.ToHandlerArgument explicitly, so authored names
        // that become a ToHandlerArgument property do not collide with it.
        const string spec = """
            openapi: 3.0.3
            info: { title: Collision, version: "1" }
            paths:
              /items:
                get:
                  operationId: getItems
                  parameters:
                    - { name: state, in: query, schema: { $ref: '#/components/schemas/State' } }
                    - { name: toHandlerArgument, in: query, schema: { type: string } }
                  responses:
                    "204": { description: Done }
              /upload:
                post:
                  operationId: upload
                  requestBody:
                    content:
                      multipart/form-data:
                        schema:
                          type: object
                          properties:
                            state: { $ref: '#/components/schemas/State' }
                            toHandlerArgument: { type: string }
                            meta:
                              type: object
                              properties:
                                kind: { $ref: '#/components/schemas/State' }
                                ToHandlerArgument: { type: string }
                  responses:
                    "204": { description: Done }
            components:
              schemas:
                State: { type: string, enum: [in-transit, delivered] }
            """;

        var (result, compilation) = GeneratorTestHelper.RunGenerator(string.Empty, [("openapi.yaml", spec)]);
        var mapping = GeneratorTestHelper.GetGeneratedSource(result, "EndpointMapping.g.cs");

        Assert.That(mapping, Does.Contain("public string? ToHandlerArgument { get; init; }"));
        Assert.That(GeneratorTestHelper.GetCompilationErrors(compilation), Is.Empty);
    }

    [Test]
    public void Adapters_project_through_implicit_conversions_and_the_mapping_compiles()
    {
        // Required, optional and nullable-schema inputs project with the adapters' implicit conversions
        // (lifted for nullable adapters); arrays are still projected element by element.
        const string spec = """
            openapi: 3.0.3
            info: { title: Conversions, version: "1" }
            paths:
              /items/{state}:
                get:
                  operationId: getItems
                  parameters:
                    - { name: state, in: path, required: true, schema: { $ref: '#/components/schemas/State' } }
                    - { name: required, in: query, required: true, schema: { $ref: '#/components/schemas/State' } }
                    - { name: optional, in: query, schema: { $ref: '#/components/schemas/State' } }
                    - { name: nullable, in: header, required: true, schema: { $ref: '#/components/schemas/NullableState' } }
                    - { name: many, in: query, schema: { type: array, items: { $ref: '#/components/schemas/State' } } }
                  responses:
                    "204": { description: Done }
              /upload:
                post:
                  operationId: upload
                  requestBody:
                    content:
                      multipart/form-data:
                        schema:
                          type: object
                          required: [required, nullable]
                          properties:
                            required: { $ref: '#/components/schemas/State' }
                            optional: { $ref: '#/components/schemas/State' }
                            nullable: { $ref: '#/components/schemas/NullableState' }
                            many: { type: array, items: { $ref: '#/components/schemas/State' } }
                  responses:
                    "204": { description: Done }
            components:
              schemas:
                State: { type: string, enum: [in-transit, delivered] }
                NullableState: { type: string, nullable: true, enum: [in-transit, delivered] }
            """;

        var (result, compilation) = GeneratorTestHelper.RunGenerator(string.Empty, [("openapi.yaml", spec)]);
        var mapping = GeneratorTestHelper.GetGeneratedSource(result, "EndpointMapping.g.cs");

        Assert.Multiple(() =>
        {
            Assert.That(mapping, Does.Contain("=> handler.HandleAsync(state, "), "path: EnumParameter -> State");
            Assert.That(mapping, Does.Contain("Required = Required,"), "required: EnumParameter -> State");
            Assert.That(mapping, Does.Contain("Optional = Optional,"), "optional: EnumParameter? -> State? (lifted) and OptionalEnumParameter -> State?");
            Assert.That(mapping, Does.Contain("Nullable = Nullable,"));
            Assert.That(mapping, Does.Contain("Many = global::MinimalOpenAPI.Enums.EnumParameter.Unwrap(Many),"), "arrays");
            Assert.That(mapping[..mapping.IndexOf("// upload", StringComparison.Ordinal)], Does.Not.Contain(".Value"), "parameters need no unwrapping");
            Assert.That(mapping, Does.Contain("Required = (Required?.Value).GetValueOrDefault(),"), "form fields bind optional adapters");
            Assert.That(mapping, Does.Contain("Nullable = Nullable?.Value,"));
            Assert.That(GeneratorTestHelper.GetCompilationErrors(compilation), Is.Empty);
        });
    }
}