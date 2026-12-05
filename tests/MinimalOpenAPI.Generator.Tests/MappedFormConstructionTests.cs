using Microsoft.CodeAnalysis;

namespace MinimalOpenAPI.Generator.Tests;

/// <summary>
/// The checked conventional construction of mapped multipart components (#128, phase 5): every consumer type shape
/// the construction cannot call exactly as written falls back to the framework's complex form mapper, and the
/// generated code always compiles. Required wire fields of mapped components are enforced, and a component is never
/// constructed without them.
/// </summary>
[TestFixture]
public class MappedFormConstructionTests
{
    private static readonly MetadataReference Runtime =
        MetadataReference.CreateFromFile(typeof(MinimalOpenAPI.MinimalOpenApiDocumentAttribute).Assembly.Location);

    private static string Contract(string formProperties, string contactProperties, string required = "[]", string extraSchemas = "") => $$"""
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
        {{formProperties}}
              responses:
                "204": { description: Uploaded. }
        components:
          schemas:
            Contact:
              type: object
              required: {{required}}
              properties:
        {{contactProperties}}
        {{extraSchemas}}
        """;

    private const string ContactField = "                contact: { $ref: \"#/components/schemas/Contact\" }";

    private const string NameAndAge = """
                name: { type: string }
                age: { type: integer, format: int32 }
        """;

    private static (GeneratorDriverRunResult Result, Compilation Output) Run(
        string contract, string domain, params (string Schema, string Type)[] mappings)
        => GeneratorTestHelper.RunGenerator(
            domain, [("openapi.yaml", contract)], rootNamespace: "App", specNameOverride: "Contacts",
            additionalReferences: [Runtime],
            globalProperties: new Dictionary<string, string> { ["OutputType"] = "Exe" },
            typeMappings: (mappings.Length == 0 ? [("Contact", "Domain.ContactCard")] : mappings)
                .Select(static m => ((string?)null, (string?)m.Schema, (string?)m.Type)).ToList());

    private static string MappedForms(GeneratorDriverRunResult result) => GeneratorTestHelper.GetGeneratedSource(result, "Contacts.MappedForms.g.cs");

    private static string Mapping(GeneratorDriverRunResult result) => GeneratorTestHelper.GetGeneratedSource(result, "Contacts.EndpointMapping.g.cs");

    private static void AssertFallsBack(string contract, string domain, string reason, params (string Schema, string Type)[] mappings)
    {
        var (result, output) = Run(contract, domain, mappings);
        Assert.Multiple(() =>
        {
            Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
            Assert.That(MappedForms(result), Does.Contain("// uploadContact: bound by the framework's complex form mapper, because"));
            Assert.That(MappedForms(result), Does.Contain(reason));
        });
    }

    private static string AssertConstructed(string contract, string domain, params (string Schema, string Type)[] mappings)
    {
        var (result, output) = Run(contract, domain, mappings);
        Assert.Multiple(() =>
        {
            Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
            Assert.That(MappedForms(result), Does.Contain("// uploadContact: bound field by field."));
        });
        return MappedForms(result);
    }

    [Test]
    public void Required_properties_of_a_present_mapped_component_are_enforced_as_wire_fields()
    {
        var contract = Contract(ContactField, """
                    name: { type: string }
                    age: { type: integer, format: int32 }
                    address: { $ref: "#/components/schemas/Address" }
            """, required: "[name, address]", extraSchemas: """
                Address:
                  type: object
                  required: [street]
                  properties:
                    street: { type: string }
                    zip: { type: string }
            """);
        const string domain = """
            namespace Domain
            {
                public sealed class ContactCard { public string? Name { get; set; } public int Age { get; set; } public AddressCard? Address { get; set; } }
                public sealed class AddressCard { public string? Street { get; set; } public string? Zip { get; set; } }
            }
            """;

        var (result, output) = Run(contract, domain, ("Contact", "Domain.ContactCard"), ("Address", "Domain.AddressCard"));
        var mapping = Mapping(result);

        Assert.Multiple(() =>
        {
            Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
            Assert.That(mapping, Does.Contain("\"The contact.name field is required.\""));
            Assert.That(mapping, Does.Contain("\"The contact.address field is required.\""));
            Assert.That(mapping, Does.Contain("\"The contact.address.street field is required.\""));
            Assert.That(mapping, Does.Not.Contain("\"The contact.age field is required.\""));
            Assert.That(mapping, Does.Not.Contain("\"The contact field is required.\""), "the form does not require contact");
            // The component is constructed only with its required fields, also when a filter reads the arguments first.
            Assert.That(MappedForms(result), Does.Contain("internal static partial bool CanConstructUploadContactEndpointBinding_Contact(")
                .And.Contain("model.Form.ContainsKey(\"contact.name\")"));
            Assert.That(mapping, Does.Contain("&& MinimalOpenApiGeneratedEndpointRouteBuilderExtensions.CanConstructUploadContactEndpointBinding_Contact(this) ? ConstructContact()"));
        });
    }

    [Test]
    public void A_constructor_with_by_reference_parameters_falls_back()
        => AssertFallsBack(Contract(ContactField, NameAndAge), """
            namespace Domain
            {
                public sealed class ContactCard
                {
                    public ContactCard(ref string name, int age) => (Name, Age) = (name, age);
                    public string Name { get; }
                    public int Age { get; }
                }
            }
            """, "its accessible constructors take parameters by reference");

    [TestCase("public void Add(ref int item) { }", TestName = "An Add method taking its item by reference falls back")]
    [TestCase("public void Add<T>(int item) { }", TestName = "A generic Add method falls back")]
    public void An_Add_method_the_construction_cannot_call_falls_back(string add)
        => AssertFallsBack(
            Contract("                tally: { $ref: \"#/components/schemas/Tally\" }", NameAndAge, extraSchemas: "    Tally: { type: array, items: { type: integer, format: int32 } }"),
            $$"""
            namespace Domain
            {
                public sealed class ContactCard { public string? Name { get; set; } public int Age { get; set; } }
                public sealed class Tally : System.Collections.Generic.IEnumerable<int>
                {
                    {{add}}
                    public System.Collections.Generic.IEnumerator<int> GetEnumerator() => throw null!;
                    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => throw null!;
                }
            }
            """,
            "it is not an enumerable type with an accessible Add(int) method",
            ("Contact", "Domain.ContactCard"), ("Tally", "Domain.Tally"));

    [Test]
    public void Constructor_defaults_are_emitted_as_valid_literals()
    {
        var forms = AssertConstructed(Contract(ContactField, NameAndAge), """
            namespace Domain
            {
                public sealed class ContactCard
                {
                    public ContactCard(string name, double ratio = double.NaN, float scale = float.NegativeInfinity,
                        decimal limit = decimal.MaxValue, ulong large = ulong.MaxValue, long small = long.MinValue,
                        double negativeZero = -0.0, double tiny = double.Epsilon, uint unsigned = uint.MaxValue)
                        => Name = name;
                    public string Name { get; }
                    public int Age { get; set; }
                }
            }
            """);

        Assert.That(forms, Does.Contain("(double)(double.NaN)").And.Contain("(float)(float.NegativeInfinity)")
            .And.Contain("(decimal)(79228162514264337593543950335M)").And.Contain("(ulong)(18446744073709551615UL)")
            .And.Contain("(long)(-9223372036854775808L)").And.Contain("(double)(-0.0D)").And.Contain("(double)(5E-324D)")
            .And.Contain("(uint)(4294967295U)"));
    }

    [Test]
    public void A_collection_with_required_members_falls_back()
        => AssertFallsBack(
            Contract("                scores: { $ref: \"#/components/schemas/Scores\" }", NameAndAge, extraSchemas: "    Scores: { type: array, items: { type: integer, format: int32 } }"),
            """
            namespace Domain
            {
                public sealed class ContactCard { public string? Name { get; set; } public int Age { get; set; } }
                public sealed class ScoreList : System.Collections.Generic.List<int> { public required string Label { get; set; } }
            }
            """,
            "it has required member(s) 'Label', which a collection's items do not assign",
            ("Contact", "Domain.ContactCard"), ("Scores", "Domain.ScoreList"));

    [Test]
    public void A_collection_whose_parameterless_constructor_sets_its_required_members_is_constructed()
        => AssertConstructed(
            Contract("                scores: { $ref: \"#/components/schemas/Scores\" }", NameAndAge, extraSchemas: "    Scores: { type: array, items: { type: integer, format: int32 } }"),
            """
            namespace Domain
            {
                public sealed class ContactCard { public string? Name { get; set; } public int Age { get; set; } }
                public sealed class ScoreList : System.Collections.Generic.List<int>
                {
                    [System.Diagnostics.CodeAnalysis.SetsRequiredMembers]
                    public ScoreList() => Label = "scores";
                    public required string Label { get; set; }
                }
            }
            """,
            ("Contact", "Domain.ContactCard"), ("Scores", "Domain.ScoreList"));

    [Test]
    public void Keyword_member_names_are_escaped()
    {
        var forms = AssertConstructed(Contract(ContactField, """
                    class: { type: string }
                    event: { type: string }
            """, required: "[event]"), """
            namespace Domain
            {
                public sealed class ContactCard
                {
                    public string? @class { get; set; }
                    public required string @event { get; init; }
                }
            }
            """);

        Assert.That(forms, Does.Contain("value.@class = ").And.Contain("@event = "));
    }

    [Test]
    public void A_field_named_as_the_construction_method_does_not_collide_with_it()
    {
        var (result, output) = Run(
            Contract("                construct-contact: { type: string }\n" + ContactField, NameAndAge),
            "namespace Domain { public sealed class ContactCard { public string? Name { get; set; } public int Age { get; set; } } }");

        Assert.Multiple(() =>
        {
            Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
            Assert.That(MappedForms(result), Does.Contain("// uploadContact: bound field by field."));
            Assert.That(Mapping(result), Does.Contain("ConstructContact2()"));
        });
    }

    [Test]
    public void A_mapped_collection_of_files_falls_back()
        => AssertFallsBack(
            Contract("                bundle: { $ref: \"#/components/schemas/Bundle\" }", NameAndAge,
                extraSchemas: "    Bundle: { type: array, items: { type: string, format: binary } }"),
            """
            namespace Domain
            {
                public sealed class ContactCard { public string? Name { get; set; } public int Age { get; set; } }
                public sealed class FileBundle : MinimalOpenAPI.IMinimalOpenApiFactory<FileBundle, System.Collections.Generic.IReadOnlyList<Microsoft.AspNetCore.Http.IFormFile>>
                {
                    public static FileBundle Create(System.Collections.Generic.IReadOnlyList<Microsoft.AspNetCore.Http.IFormFile> input) => new();
                }
            }
            """,
            "the form field(s) 'bundle' cannot be bound field by field",
            ("Contact", "Domain.ContactCard"), ("Bundle", "Domain.FileBundle"));

    [Test]
    public void An_optional_field_of_a_required_member_falls_back()
        => AssertFallsBack(Contract(ContactField, NameAndAge), """
            namespace Domain
            {
                public sealed class ContactCard
                {
                    public required string Name { get; init; } = "guest";
                    public int Age { get; set; }
                }
            }
            """, "'Name' is a required member and the schema's field 'name' is optional");

    [Test]
    public void An_optional_field_of_a_required_member_set_by_the_constructor_is_assigned_when_present()
    {
        var forms = AssertConstructed(Contract(ContactField, NameAndAge), """
            namespace Domain
            {
                public sealed class ContactCard
                {
                    [System.Diagnostics.CodeAnalysis.SetsRequiredMembers]
                    public ContactCard() => Name = "guest";
                    public required string Name { get; set; }
                    public int Age { get; set; }
                }
            }
            """);

        Assert.That(forms, Does.Contain("if (model.Form.ContainsKey(\"contact.name\"))").And.Contain("value.Name = "));
    }

    private const string AddressField = """
                name: { type: string }
                address: { $ref: "#/components/schemas/Address" }
        """;

    private const string AddressSchema = """
            Address:
              type: object
              properties:
                street: { type: string }
        """;

    // An optional nested mapped struct assigned to a non-nullable member or constructor parameter: the absent branch
    // of the conditional is typed, so the generated code compiles (an untyped null and a struct have no common type).
    [TestCase("public sealed class ContactCard { public string? Name { get; set; } public AddressValue Address { get; set; } }",
        TestName = "An optional nested struct assigned to a non-nullable property compiles")]
    [TestCase("public sealed class ContactCard { public ContactCard(string? name, AddressValue address) => (Name, Address) = (name, address); public string? Name { get; } public AddressValue Address { get; } }",
        TestName = "An optional nested struct passed to a non-nullable constructor parameter compiles")]
    public void An_optional_nested_struct_of_a_non_nullable_member_compiles(string contact)
    {
        var forms = AssertConstructed(Contract(ContactField, AddressField, extraSchemas: AddressSchema), $$"""
            namespace Domain
            {
                {{contact}}
                public struct AddressValue { public string? Street { get; set; } }
            }
            """, ("Contact", "Domain.ContactCard"), ("Address", "Domain.AddressValue"));

        Assert.That(forms, Does.Contain("(global::Domain.AddressValue?)null"));
    }

    // Discovery records the members value.Name and value.Add(item) bind to: a base member hidden by a derived member
    // of another kind is not used, and the form falls back instead of emitting code that does not compile.
    [Test]
    public void A_base_property_hidden_by_a_derived_method_falls_back()
        => AssertFallsBack(Contract(ContactField, NameAndAge), """
            namespace Domain
            {
                public class ContactBase { public string? Name { get; set; } }
                public sealed class ContactCard : ContactBase
                {
                    public new void Name() { }
                    public int Age { get; set; }
                }
            }
            """, "the schema's field 'name' matches no property, field or constructor parameter");

    [Test]
    public void A_base_property_hidden_by_a_derived_static_property_falls_back()
        => AssertFallsBack(Contract(ContactField, NameAndAge), """
            namespace Domain
            {
                public class ContactBase { public string? Name { get; set; } }
                public sealed class ContactCard : ContactBase
                {
                    public static new string? Name { get; set; }
                    public int Age { get; set; }
                }
            }
            """, "the schema's field 'name' matches no property, field or constructor parameter");

    [Test]
    public void An_inherited_Add_method_hidden_by_a_derived_property_falls_back()
        => AssertFallsBack(
            Contract("                tally: { $ref: \"#/components/schemas/Tally\" }", NameAndAge, extraSchemas: "    Tally: { type: array, items: { type: integer, format: int32 } }"),
            """
            namespace Domain
            {
                public sealed class ContactCard { public string? Name { get; set; } public int Age { get; set; } }
                public sealed class Tally : System.Collections.Generic.List<int> { public new int Add { get; set; } }
            }
            """,
            "it is not an enumerable type with an accessible Add(int) method",
            ("Contact", "Domain.ContactCard"), ("Tally", "Domain.Tally"));

    [Test]
    public void An_inherited_property_not_hidden_is_still_assigned()
    {
        var forms = AssertConstructed(Contract(ContactField, NameAndAge), """
            namespace Domain
            {
                public class ContactBase { public string? Name { get; set; } }
                public sealed class ContactCard : ContactBase { public int Age { get; set; } }
            }
            """);

        Assert.That(forms, Does.Contain("value.Name = "));
    }
}