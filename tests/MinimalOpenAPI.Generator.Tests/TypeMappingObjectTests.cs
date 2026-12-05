using Microsoft.CodeAnalysis;

namespace MinimalOpenAPI.Generator.Tests;

/// <summary>
/// <c>&lt;MinimalOpenApiType&gt;</c> for object, array and dictionary components (#111): existing contracts
/// are reused without duplicate generated types, stay opaque to readOnly/writeOnly scoping and multipart
/// form binding, keep <c>allOf</c> flattening intact, and carry over to projects generating only
/// <c>Endpoints</c>.
/// </summary>
[TestFixture]
public class TypeMappingObjectTests
{
    private const string Contract = """
        openapi: "3.0.3"
        info: { title: Objects, version: "1" }
        paths:
          /addresses:
            put:
              operationId: replaceAddress
              requestBody:
                required: true
                content:
                  application/json:
                    schema: { $ref: "#/components/schemas/Address" }
              responses:
                "200":
                  description: The address.
                  content:
                    application/json:
                      schema: { $ref: "#/components/schemas/Address" }
          /addresses/all:
            get:
              operationId: listAddresses
              responses:
                "200":
                  description: All addresses.
                  content:
                    application/json:
                      schema: { $ref: "#/components/schemas/AddressList" }
          /customers:
            post:
              operationId: createCustomer
              requestBody:
                required: true
                content:
                  application/json:
                    schema: { $ref: "#/components/schemas/Customer" }
              responses:
                "201":
                  description: Created.
                  content:
                    application/json:
                      schema: { $ref: "#/components/schemas/Customer" }
          /orders:
            post:
              operationId: createOrder
              requestBody:
                required: true
                content:
                  application/json:
                    schema: { $ref: "#/components/schemas/Order" }
              responses:
                "201":
                  description: Created.
                  content:
                    application/json:
                      schema: { $ref: "#/components/schemas/Order" }
          /labels:
            post:
              operationId: uploadLabel
              requestBody:
                required: true
                content:
                  multipart/form-data:
                    schema:
                      type: object
                      required: [file, to]
                      properties:
                        file: { type: string, format: binary }
                        to: { $ref: "#/components/schemas/Address" }
                        copies: { type: array, items: { $ref: "#/components/schemas/Address" } }
              responses:
                "204": { description: Uploaded. }
        components:
          schemas:
            Address:
              type: object
              required: [street, city]
              properties:
                id: { type: integer, format: int64, readOnly: true }
                street: { type: string, minLength: 1 }
                city: { type: string }
                geo:
                  type: object
                  properties:
                    lat: { type: number }
                    lng: { type: number }
            AddressList:
              type: array
              items: { $ref: "#/components/schemas/Address" }
            AddressBook:
              type: object
              additionalProperties: { $ref: "#/components/schemas/Address" }
            Auditable:
              type: object
              properties:
                createdBy: { type: string }
            Customer:
              allOf:
                - $ref: "#/components/schemas/Auditable"
                - type: object
                  required: [name, address]
                  properties:
                    name: { type: string }
                    address: { $ref: "#/components/schemas/Address" }
                    previous: { type: array, items: { $ref: "#/components/schemas/Address" } }
                    book: { $ref: "#/components/schemas/AddressBook" }
            Order:
              type: object
              required: [total]
              properties:
                id: { type: integer, format: int64, readOnly: true }
                total: { type: number }
                shipTo: { $ref: "#/components/schemas/Address" }
            Envelope:
              allOf:
                - $ref: "#/components/schemas/Auditable"
                - type: object
                  properties:
                    payload: { type: string }
        """;

    private const string DomainTypes = """
        namespace Domain
        {
            public sealed record PostalAddress(string Line1, string Town);
            public sealed class AddressCollection : System.Collections.Generic.List<PostalAddress> { }
            public sealed class AuditInfo { }
            public sealed class Envelope { }
        }

        """;

    private static readonly (string?, string?, string?)[] Mappings =
    [
        (null, "Address", "Domain.PostalAddress"),
        (null, "AddressList", "Domain.AddressCollection"),
        (null, "Envelope", "Domain.Envelope"),
        (null, "Auditable", "Domain.AuditInfo"),
    ];

    private static (GeneratorDriverRunResult Result, Compilation Output) Run(
        string readWriteSchemaHandling = "Auto",
        IReadOnlyList<(string?, string?, string?)>? mappings = null)
        => GeneratorTestHelper.RunGenerator(DomainTypes, [("openapi.yaml", Contract)], rootNamespace: "Test", specNameOverride: "Objects",
            readWriteSchemaHandling: readWriteSchemaHandling, typeMappings: mappings ?? Mappings);

    private static string Dtos(GeneratorDriverRunResult result) => GeneratorTestHelper.GetGeneratedSource(result, "Objects.Dtos.g.cs");

    [TestCase("Auto")]
    [TestCase("Split")]
    [TestCase("Ignore")]
    public void GeneratedCode_Compiles(string readWriteSchemaHandling)
    {
        var (result, output) = Run(readWriteSchemaHandling);

        Assert.That(result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
        var errors = GeneratorTestHelper.GetCompilationErrors(output);
        Assert.That(errors, Is.Empty, string.Join(Environment.NewLine, errors));
    }

    [TestCase("Auto")]
    [TestCase("Split")]
    public void MappedComponents_GenerateNoTypes_NorDirectionalVariants_NorInlineDescendants(string readWriteSchemaHandling)
    {
        var dtos = Dtos(Run(readWriteSchemaHandling).Result);

        Assert.Multiple(() =>
        {
            foreach (var name in new[] { "Address", "AddressRequest", "AddressResponse", "AddressGeo", "AddressList", "Envelope", "Auditable" })
                Assert.That(dtos, Does.Not.Match($@"\brecord {name}\b"), name);
        });
    }

    [Test]
    public void MappedTypes_AreUsedInPropertiesCollectionsDictionariesBodiesAndResults()
    {
        var (result, _) = Run();
        var dtos = Dtos(result);
        var replace = GeneratorTestHelper.GetGeneratedSource(result, "Objects.ReplaceAddressEndpointBase.g.cs");
        var list = GeneratorTestHelper.GetGeneratedSource(result, "Objects.ListAddressesEndpointBase.g.cs");

        Assert.Multiple(() =>
        {
            Assert.That(dtos, Does.Contain("public required global::Domain.PostalAddress Address { get; init; }"), "nested property");
            Assert.That(dtos, Does.Contain("public global::Domain.PostalAddress[]? Previous { get; init; }"), "collection element");
            Assert.That(dtos, Does.Contain("public global::System.Collections.Generic.Dictionary<string, global::Domain.PostalAddress>? Book { get; init; }"),
                "dictionary value through an unmapped named dictionary");
            Assert.That(dtos, Does.Contain("public global::Domain.PostalAddress? ShipTo { get; init; }"));
            Assert.That(replace, Does.Contain("HandleAsync(global::Domain.PostalAddress request,"), "request body");
            Assert.That(replace, Does.Contain("Ok<global::Domain.PostalAddress>"), "typed result");
            Assert.That(list, Does.Contain("Ok<global::Domain.AddressCollection>"), "mapped named array schema");
        });
    }

    [Test]
    public void MappedComponentsWithReadOnlyProperties_DoNotMakeTheirUsersDirectional_UnmappedOnesStillAre()
    {
        var withMapping = Dtos(Run().Result);
        var withoutMapping = Dtos(Run(mappings: [(null, "Envelope", "Domain.Envelope")]).Result);

        Assert.Multiple(() =>
        {
            Assert.That(withoutMapping, Does.Contain("record CustomerRequest"), "baseline: Address.id (readOnly) makes Customer directional");
            Assert.That(withMapping, Does.Not.Contain("record CustomerRequest").And.Not.Contain("record CustomerResponse"),
                "a mapped Address is opaque");
            Assert.That(withMapping, Does.Contain("record OrderRequest").And.Contain("record OrderResponse"),
                "Order's own readOnly property still splits it");
        });
    }

    [Test]
    public void AllOfFlattening_StillInlinesAMappedComponentsProperties_AndAMappedComposedSchemaIsReused()
    {
        var (result, _) = Run();
        var dtos = Dtos(result);

        Assert.Multiple(() =>
        {
            Assert.That(dtos, Does.Contain("record Customer"));
            Assert.That(dtos, Does.Contain(" CreatedBy { get; init; }"), "Customer still flattens Auditable's properties");
            Assert.That(dtos, Does.Not.Contain("AuditInfo"), "flattening does not inherit from or reference the mapped type");
            Assert.That(dtos, Does.Not.Match(@"\brecord Envelope\b"), "a mapped composed schema generates nothing");
        });
    }

    [Test]
    public void MultipartFields_OfAMappedObjectType_BindAsThatType()
    {
        var (result, _) = Run();
        var upload = GeneratorTestHelper.GetGeneratedSource(result, "Objects.UploadLabelEndpointBase.g.cs");
        var mapping = GeneratorTestHelper.GetGeneratedSource(result, "Objects.EndpointMapping.g.cs");
        var runtime = GeneratorTestHelper.GetGeneratedSource(result, "Objects.MappedForms.g.cs");

        Assert.Multiple(() =>
        {
            Assert.That(upload, Does.Contain("public required global::Domain.PostalAddress To { get; init; }"));
            Assert.That(upload, Does.Contain("public global::Domain.PostalAddress[]? Copies { get; init; }"), "not an unsupported shape (MOA011)");
            Assert.That(upload, Does.Not.Contain("record RequestTo"), "no nested form record built from the component's properties");
            Assert.That(result.Diagnostics.Where(d => d.Id == "MOA011"), Is.Empty);
            // An array of objects cannot be bound field by field: the whole form uses the complex form mapper. Without the
            // Request Delegate Generator it is mapped with the other endpoints (otherwise in the regular phase, where that
            // generator does not see it; MOA029 under Native AOT).
            Assert.That(mapping, Does.Contain("var uploadLabelEndpointBase = group.MapPost("));
            Assert.That(mapping, Does.Contain("[global::Microsoft.AspNetCore.Mvc.FromForm] MinimalOpenApiEndpointBindings.UploadLabelEndpointBinding.Request request"));
            Assert.That(runtime, Does.Contain("because the form field(s) 'to', 'copies' cannot be bound field by field"),
                "Address has an inline nested object (geo), so it needs the mapper as well");
            Assert.That(mapping, Does.Contain("if (argument is MinimalOpenApiEndpointBindings.UploadLabelEndpointBinding.Request candidate)"));
            Assert.That(mapping, Does.Contain("if (bound?.To is null)"), "a required mapped object is present when the complex mapper created it");
            Assert.That(mapping, Does.Not.Contain("Form.ContainsKey(\"copies\")"), "complex arrays use indexed keys and are not scalar-array projections");
        });
    }

    [Test]
    public void MultipartFields_OfAMappedScalarCollection_AreConstructedFromTheirElements()
    {
        const string contract = """
            openapi: "3.0.0"
            info: { title: Scores, version: "1" }
            paths:
              /scores:
                post:
                  operationId: uploadScores
                  requestBody:
                    required: true
                    content:
                      multipart/form-data:
                        schema:
                          type: object
                          properties:
                            scores: { $ref: "#/components/schemas/ScoreList" }
                  responses:
                    "204": { description: Uploaded. }
            components:
              schemas:
                ScoreList: { type: array, items: { type: integer, format: int32 } }
            """;
        var (result, output) = GeneratorTestHelper.RunGenerator(
            "namespace Domain { public sealed class ScoreList : System.Collections.Generic.List<int> { } }",
            [("openapi.yaml", contract)], rootNamespace: "Test", specNameOverride: "Scores",
            typeMappings: [(null, "ScoreList", "Domain.ScoreList")]);
        var mapping = GeneratorTestHelper.GetGeneratedSource(result, "Scores.EndpointMapping.g.cs");
        var construction = GeneratorTestHelper.GetGeneratedSource(result, "Scores.MappedForms.g.cs");

        Assert.Multiple(() =>
        {
            Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
            Assert.That(mapping, Does.Contain("[global::Microsoft.AspNetCore.Mvc.FromForm(Name = \"scores\")]"),
                "the elements are bound as a scalar array inside [AsParameters]");
            Assert.That(construction, Does.Contain("uploadScores: bound field by field."), "and added to a new ScoreList");
            Assert.That(construction, Does.Contain(".Add("));
            Assert.That(mapping, Does.Contain("var uploadScoresEndpointBase = UseRuntimeBindingUploadScoresEndpointBinding()"));
        });
    }

    // ── Contracts / Endpoints split ──────────────────────────────────────

    private static readonly MetadataReference Runtime =
        MetadataReference.CreateFromFile(typeof(MinimalOpenAPI.MinimalOpenApiDocumentAttribute).Assembly.Location);

    private static (GeneratorDriverRunResult Result, Compilation Output) RunLayer(
        string root, string generate, string userSource, IReadOnlyList<(string?, string?, string?)> mappings, params MetadataReference[] references)
        => GeneratorTestHelper.RunGenerator(userSource, [("openapi.yaml", Contract)], rootNamespace: root, specNameOverride: "Objects",
            additionalReferences: [Runtime, .. references], globalProperties: new Dictionary<string, string> { ["OutputType"] = "Library" },
            itemMetadata: new Dictionary<string, string> { ["MinimalOpenApiGenerate"] = generate }, typeMappings: mappings);

    [Test]
    public void ContractsLayer_RecordsItsMappings_AndTheEndpointsLayerUsesThem()
    {
        var contracts = RunLayer("Dto", "Contracts", DomainTypes, Mappings);
        var contractsReference = GeneratorTestHelper.WithFrameworkReferences(contracts.Output).ToMetadataReference();

        var endpoints = RunLayer("Api", "Endpoints", "", [], contractsReference);

        Assert.Multiple(() =>
        {
            Assert.That(GeneratorTestHelper.GetGeneratedSource(contracts.Result, "Objects.Contracts.g.cs"), Does.Contain(
                "MappedSchemas = new string[] { \"Address\", \"AddressList\", \"Auditable\", \"Envelope\" }, " +
                "MappedTypes = new global::System.Type[] { typeof(global::Domain.PostalAddress), typeof(global::Domain.AddressCollection), " +
                "typeof(global::Domain.AuditInfo), typeof(global::Domain.Envelope) }"));
            Assert.That(endpoints.Result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
            Assert.That(GeneratorTestHelper.GetGeneratedSource(endpoints.Result, "Objects.ReplaceAddressEndpointBase.g.cs"),
                Does.Contain("HandleAsync(global::Domain.PostalAddress request,"));
            Assert.That(GeneratorTestHelper.GetGeneratedSource(endpoints.Result, "Objects.CreateCustomerEndpointBase.g.cs"),
                Does.Contain("global::Dto.Objects.Contracts.Customer request"), "no directional variant, as in the Contracts layer");
        });

        var errors = GeneratorTestHelper.WithFrameworkReferences(endpoints.Output, contractsReference)
            .GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.That(errors, Is.Empty, string.Join(Environment.NewLine, errors));
    }

    [Test]
    public void MappingsDeclaredInAnEndpointsOnlyProject_ReportMoa023()
    {
        var contracts = RunLayer("Dto", "Contracts", DomainTypes, []);
        var contractsReference = GeneratorTestHelper.WithFrameworkReferences(contracts.Output).ToMetadataReference();

        var endpoints = RunLayer("Api", "Endpoints", DomainTypes, [(null, "Address", "Domain.PostalAddress")], contractsReference);

        Assert.That(endpoints.Result.Diagnostics.Single(d => d.Id == "MOA023").GetMessage(), Does.StartWith(
            "MinimalOpenApiType 'Address' maps a component of OpenAPI document 'openapi.yaml', which generates only Endpoints."));
    }
}