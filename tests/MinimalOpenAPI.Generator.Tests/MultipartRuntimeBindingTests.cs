using Microsoft.CodeAnalysis;

namespace MinimalOpenAPI.Generator.Tests;

/// <summary>
/// Multipart fields of components mapped to existing CLR types: bound field by field and
/// constructed with the consumer's constructor, initializer or <c>Add</c> method when the CLR type allows it, or
/// bound by the framework's complex form mapper.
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
        string domain, Dictionary<string, string>? properties = null, string root = "App", string contract = Contract)
        => GeneratorTestHelper.RunGenerator(
            domain, [("openapi.yaml", contract)], rootNamespace: root, specNameOverride: "Contacts",
            additionalReferences: [Runtime], globalProperties: properties ?? new Dictionary<string, string> { ["OutputType"] = "Exe" },
            typeMappings: [(null, "Contact", "Domain.ContactCard")]);

    private static string MappedForms(GeneratorDriverRunResult result) => GeneratorTestHelper.GetGeneratedSource(result, "Contacts.MappedForms.g.cs");

    [Test]
    public void A_constructible_mapped_type_is_constructed_field_by_field()
    {
        var (result, output) = Run(Constructible, new() { ["OutputType"] = "Exe", ["EnableRequestDelegateGenerator"] = "true" });

        Assert.Multiple(() =>
        {
            Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
            Assert.That(MappedForms(result), Does.Contain("// uploadContact: bound field by field."));
            Assert.That(MappedForms(result), Does.Contain("new global::Domain.ContactCard"));
            Assert.That(MappedForms(result), Does.Contain("UseRuntimeBindingUploadContactEndpointBinding() => false;"));
            Assert.That(result.Diagnostics.Select(d => d.Id), Has.None.EqualTo("MOA036"));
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
            Assert.That(result.Diagnostics.Select(d => d.Id), Has.None.EqualTo("MOA036"), "RDG is disabled");
        });
    }

    // RDG cannot generate complex form binders (RDG003), so only the model is visible in the early phase with RDG.
    [TestCase(null, true)]
    [TestCase("EnableRequestDelegateGenerator", false)]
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

    [TestCase("head", false)]
    [TestCase("head", true)]
    [TestCase("options", false)]
    [TestCase("options", true)]
    public void Nonstandard_methods_with_a_mapped_form_fallback_compile_with_and_without_RDG(string method, bool rdg)
    {
        var properties = new Dictionary<string, string> { ["OutputType"] = "Exe", ["EnableRequestDelegateGenerator"] = rdg ? "true" : "false" };
        var contract = Contract.Replace("\"3.0.0\"", "\"3.1.0\"").Replace("post:", $"{method}:");
        var (result, output) = Run(NotConstructible, properties, contract: contract);
        var early = GeneratorTestHelper.GetGeneratedSource(result, "Contacts.EndpointMapping.g.cs");
        var late = MappedForms(result);
        var methods = $"new[] {{ \"{method.ToUpperInvariant()}\" }}";

        Assert.Multiple(() =>
        {
            Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
            Assert.That(early, Does.Contain(": group.MapMethods(").And.Contain(methods));
            Assert.That(rdg ? late : early, Does.Contain(rdg ? "EndpointRouteBuilderExtensions.MapMethods(" : "? group.MapMethods(")
                .And.Contain(methods));
        });
    }

    [Test]
    public void Competing_constructors_fall_back_without_generating_an_ambiguous_call()
    {
        const string domain = """
            namespace Domain
            {
                public class ContactCard
                {
                    public ContactCard(string name, int age = 0) { }
                    public ContactCard(string name, long age = 0) { }
                }
            }
            """;
        var (result, output) = Run(domain);
        Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
        Assert.That(MappedForms(result), Does.Contain("it has several accessible constructors and none without parameters"));
    }

    [Test]
    public void A_mapped_collection_can_have_an_optional_constructor_and_nullable_elements()
    {
        var contract = Contract[..Contract.IndexOf("    Contact:", StringComparison.Ordinal)] + """
                Contact:
                  type: array
                  items: { type: integer, format: int32, nullable: true }
            """;
        const string domain = """
            namespace Domain
            {
                public class ContactCard : System.Collections.Generic.List<int?>
                {
                    public ContactCard(int capacity = 8) : base(capacity) { }
                }
            }
            """;
        var (result, output) = Run(domain, contract: contract);
        Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
        Assert.That(MappedForms(result), Does.Contain("bound field by field").And.Contain("List<int?>)value).Add(item)"));
    }

    [Test]
    public void A_mapped_struct_uses_parameterless_construction_and_member_assignment()
    {
        const string domain = """
            namespace Domain
            {
                public struct ContactCard
                {
                    public ContactCard(int age = 8) { Name = "default"; Age = age; }
                    public string Name { get; set; }
                    public int Age { get; set; }
                }
            }
            """;
        var (result, output) = Run(domain);
        Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
        Assert.That(MappedForms(result), Does.Contain("bound field by field").And.Contain("new global::Domain.ContactCard()"));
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

    [TestCase(null, false)]
    [TestCase("EnableRequestDelegateGenerator", true)]
    [TestCase("Library", true)]
    public void Late_multipart_fallback_exposes_its_model_for_framework_validation(string? setting, bool lateMapping)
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
                break;
        }

        var (result, _) = Run(NotConstructible, properties, root: setting == "Library" ? "Lib" : "App");
        var mapping = GeneratorTestHelper.GetGeneratedSource(result, "Contacts.EndpointMapping.g.cs");
#if !PRECOMPILATION
        lateMapping = false;
#endif
        Assert.That(mapping, lateMapping
            ? Does.Contain("[global::Microsoft.Extensions.Validation.ValidatableType]")
            : Does.Not.Contain("[global::Microsoft.Extensions.Validation.ValidatableType]"));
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