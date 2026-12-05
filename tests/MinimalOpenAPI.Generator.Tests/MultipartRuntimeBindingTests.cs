using Microsoft.CodeAnalysis;

namespace MinimalOpenAPI.Generator.Tests;

/// <summary>
/// Multipart fields of components mapped to existing CLR types (#128, phase 5): bound field by field and
/// constructed with the consumer's constructor, initializer or <c>Add</c> method when the CLR type allows it, or
/// bound by the framework's complex form mapper, which Native AOT and trimming cannot run (MOA029).
/// </summary>
[TestFixture]
public class MultipartRuntimeBindingTests
{
    private const string Contract = """
        openapi: "3.0.0"
        info: { title: Contacts, version: "1" }
        paths:
          /contacts:
            post:
              operationId: uploadContact
              requestBody:
                required: true
                content:
                  multipart/form-data:
                    schema:
                      type: object
                      required: [contact]
                      properties:
                        photo: { type: string, format: binary }
                        contact: { $ref: "#/components/schemas/Contact" }
              responses:
                "204": { description: Uploaded. }
        components:
          schemas:
            Contact:
              type: object
              required: [name]
              properties:
                name: { type: string }
                age: { type: integer, format: int32 }
        """;

    private const string Constructible = """
        namespace Domain
        {
            public sealed class ContactCard
            {
                public required string Name { get; init; }
                public int Age { get; set; }
            }
        }
        """;

    // A constructor parameter the schema has no field for: the generated code cannot call it.
    private const string NotConstructible = """
        namespace Domain
        {
            public sealed class ContactCard
            {
                public ContactCard(string name, string secret) { Name = name; Age = secret.Length; }
                public string Name { get; }
                public int Age { get; }
            }
        }
        """;

    private static readonly MetadataReference Runtime =
        MetadataReference.CreateFromFile(typeof(MinimalOpenAPI.MinimalOpenApiDocumentAttribute).Assembly.Location);

    private static (GeneratorDriverRunResult Result, Compilation Output) Run(
        string domain, Dictionary<string, string>? properties = null, string root = "App")
        => GeneratorTestHelper.RunGenerator(
            domain, [("openapi.yaml", Contract)], rootNamespace: root, specNameOverride: "Contacts",
            additionalReferences: [Runtime], globalProperties: properties ?? new Dictionary<string, string> { ["OutputType"] = "Exe" },
            typeMappings: [(null, "Contact", "Domain.ContactCard")]);

    private static string MappedForms(GeneratorDriverRunResult result) => GeneratorTestHelper.GetGeneratedSource(result, "Contacts.MappedForms.g.cs");

    [Test]
    public void A_constructible_mapped_type_is_constructed_field_by_field()
    {
        var (result, output) = Run(Constructible, new() { ["OutputType"] = "Exe", ["PublishAot"] = "true" });

        Assert.Multiple(() =>
        {
            Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
            Assert.That(MappedForms(result), Does.Contain("// uploadContact: bound field by field."));
            Assert.That(MappedForms(result), Does.Contain("new global::Domain.ContactCard"));
            Assert.That(MappedForms(result), Does.Contain("UseRuntimeBindingUploadContactEndpointBinding() => false;"));
            Assert.That(result.Diagnostics.Select(d => d.Id), Has.None.EqualTo("MOA029"));
        });
    }

    [Test]
    public void A_mapped_type_that_cannot_be_constructed_falls_back_to_the_complex_form_mapper()
    {
        var (result, output) = Run(NotConstructible);

        Assert.Multiple(() =>
        {
            Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
            Assert.That(MappedForms(result), Does.Contain(
                "// uploadContact: bound by the framework's complex form mapper, because 'Domain.ContactCard' (form field 'contact') cannot be constructed from its schema:"));
            Assert.That(MappedForms(result), Does.Contain("UseRuntimeBindingUploadContactEndpointBinding() => true;"));
            Assert.That(result.Diagnostics.Select(d => d.Id), Has.None.EqualTo("MOA029"), "not published natively");
        });
    }

    // Without the Request Delegate Generator, the complex form mapping is emitted with the other endpoints, where the
    // validation generator sees it; with it, in the regular phase, where neither generator does (no RDG003).
    [TestCase(null, true)]
    [TestCase("EnableRequestDelegateGenerator", false)]
    [TestCase("PublishAot", false)]
    public void The_complex_form_mapping_is_emitted_with_the_other_endpoints_unless_the_Request_Delegate_Generator_runs(
        string? property, bool early)
    {
        var properties = new Dictionary<string, string> { ["OutputType"] = "Exe" };
        if (property is not null)
            properties[property] = "true";
        var (result, output) = Run(NotConstructible, properties);
        var mapping = GeneratorTestHelper.GetGeneratedSource(result, "Contacts.EndpointMapping.g.cs");

        Assert.Multiple(() =>
        {
            Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
            Assert.That(mapping, Does.Contain("var uploadContactEndpointBase = UseRuntimeBindingUploadContactEndpointBinding()"));
            if (early)
            {
                Assert.That(mapping, Does.Contain("? group.MapPost(").And.Contain("[global::Microsoft.AspNetCore.Mvc.FromForm]"));
                Assert.That(mapping + MappedForms(result), Does.Not.Contain("MapWithRuntimeBinding"));
            }
            else
            {
                Assert.That(mapping, Does.Contain("? MapWithRuntimeBindingUploadContactEndpointBinding(group)"));
                Assert.That(mapping, Does.Not.Contain("[global::Microsoft.AspNetCore.Mvc.FromForm]"));
            }
        });
    }

    [Test]
    public void A_member_of_a_type_generated_from_the_same_document_is_assignable()
    {
        // Without pre-compilation output (Roslyn 4.11 here), ContactState is not in the compilation when the consumer
        // type is inspected: its member type is an error type, matched by its simple name.
        const string contract = """
            openapi: "3.0.0"
            info: { title: Contacts, version: "1" }
            paths:
              /contacts:
                post:
                  operationId: uploadContact
                  requestBody:
                    required: true
                    content:
                      multipart/form-data:
                        schema:
                          type: object
                          properties:
                            contact: { $ref: "#/components/schemas/Contact" }
                  responses:
                    "204": { description: Uploaded. }
            components:
              schemas:
                ContactState: { type: string, enum: [active, retired] }
                Contact:
                  type: object
                  properties:
                    name: { type: string }
                    state: { $ref: "#/components/schemas/ContactState" }
            """;
        const string domain = """
            namespace Domain
            {
                public sealed class ContactCard
                {
                    public string? Name { get; set; }
                    public App.Contacts.Contracts.ContactState? State { get; set; }
                }
            }
            """;

        var (result, output) = GeneratorTestHelper.RunGenerator(
            domain, [("openapi.yaml", contract)], rootNamespace: "App", specNameOverride: "Contacts",
            additionalReferences: [Runtime], globalProperties: new Dictionary<string, string> { ["OutputType"] = "Exe" },
            typeMappings: [(null, "Contact", "Domain.ContactCard")]);

        Assert.Multiple(() =>
        {
            Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
            Assert.That(MappedForms(result), Does.Contain("// uploadContact: bound field by field."));
        });
    }

    [TestCase("PublishAot", false, true)]
    [TestCase("PublishTrimmed", false, true)]
    [TestCase("PublishAot", true, false)]
    [TestCase(null, false, false)]
    public void An_application_published_natively_reports_MOA029_for_a_form_bound_by_the_complex_form_mapper(
        string? publishProperty, bool designTime, bool expected)
    {
        var properties = new Dictionary<string, string> { ["OutputType"] = "Exe" };
        if (publishProperty is not null)
            properties[publishProperty] = "true";
        if (designTime)
            properties["DesignTimeBuild"] = "true";

        var (result, _) = Run(NotConstructible, properties);

        var moa029 = result.Diagnostics.Where(d => d.Id == "MOA029").ToList();
        Assert.Multiple(() =>
        {
            Assert.That(moa029, Has.Count.EqualTo(expected ? 1 : 0));
            if (expected)
            {
                Assert.That(moa029[0].Severity, Is.EqualTo(DiagnosticSeverity.Warning));
                Assert.That(moa029[0].GetMessage(), Does.Contain("uploadContact"));
                Assert.That(moa029[0].GetMessage(), Does.Contain("'Domain.ContactCard' (form field 'contact') cannot be constructed"));
            }
        });
    }

    // In a JIT build in which the Request Delegate Generator runs, a form bound by the complex form mapper is mapped
    // after the validation generator has run, so AddValidation() does not validate it: MOA029 reports the lost
    // validation, distinct from the native message. Without the Request Delegate Generator the operation is mapped
    // with the other endpoints and validated, and nothing is reported. A single-phase build (no pre-compilation
    // output) hides every generated endpoint instead (MOA027 under PublishAot), so MOA029 does not report it.
    [TestCase(null, false, TestName = "MOA029 is not reported for a validated JIT fallback (RDG off)")]
    [TestCase("EnableRequestDelegateGenerator", true, TestName = "MOA029 reports the lost validation of a JIT fallback (RDG on)")]
    [TestCase("Library", true, TestName = "MOA029 reports the lost validation of a fallback in an endpoint-generating library")]
    [TestCase("DesignTime", false, TestName = "MOA029 is not reported for a JIT fallback in a design-time build")]
    public void A_JIT_build_reports_MOA029_only_when_the_fallback_loses_validation(string? setting, bool loses)
    {
        var properties = new Dictionary<string, string> { ["OutputType"] = "Exe" };
        switch (setting)
        {
            case "EnableRequestDelegateGenerator":
                properties["EnableRequestDelegateGenerator"] = "true";
                break;
            case "Library":
                properties["OutputType"] = "Library";
                properties["EnableRequestDelegateGenerator"] = "true";
                properties["_MinimalOpenApiRequestDelegateGenerator"] = "enabled-for-library";
                break;
            case "DesignTime":
                properties["EnableRequestDelegateGenerator"] = "true";
                properties["DesignTimeBuild"] = "true";
                break;
        }

        var (result, _) = Run(NotConstructible, properties, root: setting == "Library" ? "Lib" : "App");
        var moa029 = result.Diagnostics.Where(static d => d.Id == "MOA029").ToList();
#if PRECOMPILATION
        var expected = loses;
#else
        var expected = false;
#endif

        Assert.Multiple(() =>
        {
            Assert.That(moa029, Has.Count.EqualTo(expected ? 1 : 0));
            if (expected)
            {
                var message = moa029[0].GetMessage();
                Assert.That(moa029[0].Severity, Is.EqualTo(DiagnosticSeverity.Warning));
                Assert.That(message, Does.Contain("uploadContact").And.Contain("'Domain.ContactCard' (form field 'contact') cannot be constructed"));
                Assert.That(message, Does.Contain("AddValidation() does not validate this operation's values")
                    .And.Contain("not about Native AOT compatibility"));
                Assert.That(message, Does.Not.Contain("which Native AOT and trimming do not support"));
            }
        });
    }

    [Test]
    public void A_natively_published_build_reports_the_native_MOA029_message_not_the_JIT_one()
    {
        var (result, _) = Run(NotConstructible, new() { ["OutputType"] = "Exe", ["PublishAot"] = "true" });
        var moa029 = result.Diagnostics.Where(static d => d.Id == "MOA029").ToList();

        Assert.Multiple(() =>
        {
            Assert.That(moa029, Has.Count.EqualTo(1));
            Assert.That(moa029[0].GetMessage(), Does.Contain("which Native AOT and trimming do not support")
                .And.Not.Contain("AddValidation() does not validate"));
        });
    }

    [Test]
    public void A_library_records_its_runtime_bound_forms_as_a_native_AOT_limitation()
    {
        var (result, _) = Run(NotConstructible, new()
        {
            ["OutputType"] = "Library",
            ["EnableRequestDelegateGenerator"] = "true",
            ["_MinimalOpenApiRequestDelegateGenerator"] = "enabled-for-library",
        }, root: "Lib");

        // A compiler without pre-compilation output (Roslyn 4.11) records its own limitation first.
        Assert.That(GeneratorTestHelper.GetGeneratedSource(result, "Contacts.EntryPoint.g.cs"), Does.Match(
            "NativeAotLimitation = \"([^\"]*; )?the multipart form\\(s\\) of operation\\(s\\) 'uploadContact' are bound by the framework's complex form mapper \\(MOA029\\)\""));
    }

    [Test]
    public void A_library_whose_forms_are_constructed_records_no_limitation()
    {
        var (result, _) = Run(Constructible, new()
        {
            ["OutputType"] = "Library",
            ["EnableRequestDelegateGenerator"] = "true",
            ["_MinimalOpenApiRequestDelegateGenerator"] = "enabled-for-library",
        }, root: "Lib");

        Assert.That(GeneratorTestHelper.GetGeneratedSource(result, "Contacts.EntryPoint.g.cs"), Does.Not.Contain("MOA029"));
    }

    [Test]
    public void An_Endpoints_layer_constructs_the_types_its_Contracts_layer_maps()
    {
        var library = new Dictionary<string, string> { ["OutputType"] = "Library" };
        var (_, contractsOutput) = GeneratorTestHelper.RunGenerator(
            Constructible, [("openapi.yaml", Contract)], rootNamespace: "Dto", specNameOverride: "Contacts",
            additionalReferences: [Runtime], globalProperties: library,
            itemMetadata: new Dictionary<string, string> { ["MinimalOpenApiGenerate"] = "Contracts" },
            typeMappings: [(null, "Contact", "Domain.ContactCard")]);
        var contracts = GeneratorTestHelper.WithFrameworkReferences(contractsOutput).ToMetadataReference();

        var (result, output) = GeneratorTestHelper.RunGenerator(
            "", [("openapi.yaml", Contract)], rootNamespace: "Api", specNameOverride: "Contacts",
            additionalReferences: [Runtime, contracts], globalProperties: library,
            itemMetadata: new Dictionary<string, string> { ["MinimalOpenApiGenerate"] = "Endpoints" });

        Assert.Multiple(() =>
        {
            Assert.That(GeneratorTestHelper.WithFrameworkReferences(output, contracts).GetDiagnostics()
                .Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
            Assert.That(MappedForms(result), Does.Contain("// uploadContact: bound field by field."));
        });
    }
}