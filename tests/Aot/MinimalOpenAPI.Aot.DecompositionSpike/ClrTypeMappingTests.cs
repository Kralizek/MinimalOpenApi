using System.Collections.Immutable;
using System.Text;

using Microsoft.CodeAnalysis;

using NUnit.Framework;

namespace AotProbe.DecompositionSpike;

/// <summary>
/// Experiment 3: can a pre-compilation phase reproduce the current generator's output for valid
/// <c>&lt;MinimalOpenApiType&gt;</c> mappings?
/// <para>
/// Each case runs the production generator twice. <b>Current</b>: against the real consumer and referenced
/// types. <b>Pre-compilation emulation</b>: consumer-declared types (invisible before compilation) are
/// replaced by stubs built only from what that phase knows (the <c>ClrType</c> string, the schema kind from
/// the OpenAPI document, the metadata references); facts it cannot know, such as class versus struct, are
/// deliberately guessed. Identical generated sources prove the knowable facts suffice.
/// </para>
/// </summary>
[TestFixture]
public sealed class ClrTypeMappingTests
{
    public sealed record MappingCase(string Name, string ClrType, string SchemaKind, bool InUnion, string? ConsumerSource, string? ReferencedSource)
    {
        public override string ToString() => Name;
    }

    private const string StringEnumAttribute = "[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]";

    public static IEnumerable<MappingCase> ValidCases()
    {
        yield return new("consumer class", "App.Model.Money", "object", true, "namespace App.Model; public sealed class Money { public decimal Amount { get; init; } }", null);
        yield return new("consumer struct", "App.Model.Money", "object", true, "namespace App.Model; public readonly record struct Money(decimal Amount);", null);
        yield return new("consumer string enum", "App.Model.Level", "enum", true, $"namespace App.Model; {StringEnumAttribute} public enum Level {{ Low, High }}", null);
        yield return new("consumer enum without converter (no union)", "App.Model.Level", "enum", false, "namespace App.Model; public enum Level { Low, High }", null);
        yield return new("consumer nested type", "App.Model.Outer+Money", "object", true, "namespace App.Model; public static class Outer { public sealed class Money { public decimal Amount { get; init; } } }", null);
        yield return new("consumer keyword namespace", "App.event.Money", "object", false, "namespace App.@event; public sealed class Money { public decimal Amount { get; init; } }", null);
        yield return new("referenced class", "Model.Money", "object", true, null, "namespace Model; public sealed class Money { public decimal Amount { get; init; } }");
        yield return new("referenced struct", "Model.Money", "object", true, null, "namespace Model; public readonly record struct Money(decimal Amount);");
        yield return new("referenced string enum", "Model.Level", "enum", true, null, $"namespace Model; {StringEnumAttribute} public enum Level {{ Low, High }}");
        yield return new("referenced nested type", "Model.Outer+Money", "object", true, null, "namespace Model; public static class Outer { public sealed class Money { public decimal Amount { get; init; } } }");
        yield return new("special type (System.Guid)", "System.Guid", "object", false, null, null);
    }

    /// <summary>The prototype's facts equal the current generator's facts for every valid mapping.</summary>
    [TestCaseSource(nameof(ValidCases))]
    public void Pre_compilation_facts_match_current_facts(MappingCase mapping)
    {
        var references = References(mapping);
        var current = MoaHarness.Compilation("App", references, Sources(mapping.ConsumerSource));
        var symbol = current.GetTypeByMetadataName(mapping.ClrType)!;
        var expected = PreCompilationMetadata.FromSymbol(symbol);

        // Before compilation, only the metadata references exist (not the consumer's declarations).
        var facts = PreCompilationMetadata.ResolveClrType(mapping.ClrType, [.. MoaHarness.FrameworkReferences.Value, .. references]);
        TestContext.Out.WriteLine($"current: {expected}; pre-compilation: {facts}");

        Assert.Multiple(() =>
        {
            Assert.That(facts.TypeName, Is.EqualTo(expected.TypeName));
            if (facts.Source == "declaration")
            {
                // Unknowable before compilation: only declarations remain, and the schema kind decides.
                Assert.That(facts.IsValueType, Is.Null);
                Assert.That(facts.IsStringEnum, Is.Null);
            }
            else
            {
                Assert.That(facts.IsValueType, Is.EqualTo(expected.IsValueType));
                Assert.That(facts.IsStringEnum, Is.EqualTo(expected.IsStringEnum));
            }
        });
    }

    /// <summary>The production generator emits byte-identical sources from the pre-compilation facts.</summary>
    [TestCaseSource(nameof(ValidCases))]
    public void Pre_compilation_facts_reproduce_current_generated_source(MappingCase mapping)
    {
        var references = References(mapping);
        var items = Items(mapping);

        var (currentOutput, currentDiagnostics, currentResult) = MoaHarness.Run(MoaHarness.Compilation("App", references, Sources(mapping.ConsumerSource)), items);
        Assert.Multiple(() =>
        {
            Assert.That(MoaHarness.Errors(currentOutput), Is.Empty, "the current generator accepts the mapping");
            Assert.That(currentDiagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
        });

        var facts = PreCompilationMetadata.ResolveClrType(mapping.ClrType, [.. MoaHarness.FrameworkReferences.Value, .. references]);
        var stubs = facts.Source == "declaration" ? Stub(mapping.ClrType, mapping.SchemaKind) : null;
        var (_, emulatedDiagnostics, emulatedResult) = MoaHarness.Run(MoaHarness.Compilation("App", references, Sources(stubs)), items);

        var current = MoaHarness.MoaSources(currentResult);
        var emulated = MoaHarness.MoaSources(emulatedResult);
        Assert.Multiple(() =>
        {
            Assert.That(emulatedDiagnostics.Select(static d => d.Id), Is.EquivalentTo(currentDiagnostics.Select(static d => d.Id)));
            Assert.That(emulated.Keys, Is.EquivalentTo(current.Keys));
            foreach (var (hint, source) in current)
            {
                Assert.That(emulated.GetValueOrDefault(hint), Is.EqualTo(source), hint);
            }
        });
    }

    /// <summary>
    /// A generated enum of a referenced MinimalOpenAPI library can be mapped as a property: its facts come
    /// from metadata exactly. It is not a string enum for union purposes (its converter is the codec
    /// converter), so as today it cannot be a union case; the pre-compilation facts preserve that.
    /// </summary>
    [Test]
    public void Generated_enum_of_a_referenced_library()
    {
        var contracts = ReferencedContractsTests.BuildContracts("contracts-assembly", out _, out _, out _);
        var reference = MetadataReference.CreateFromImage(ReferencedContractsTests.Emit(contracts));
        var generated = contracts.GetTypeByMetadataName("Lib.Shop.Contracts.Price");
        Assert.That(generated, Is.Not.Null);

        // A generated enum of the library: map App's enum schema to Lib's generated one.
        var library = MoaHarness.Run(
            MoaHarness.Compilation("Lib2", null),
            [MoaHarness.OpenApi("/repo/levels.yaml", Document("enum", inUnion: false), "Levels", "Contracts")]);
        Assert.That(MoaHarness.Errors(library.Output), Is.Empty);
        var libraryReference = MetadataReference.CreateFromImage(ReferencedContractsTests.Emit(library.Output));
        var mapping = new MappingCase("generated enum", "Lib2.Levels.Contracts.Target", "enum", false, null, null);

        var (output, diagnostics, _) = MoaHarness.Run(MoaHarness.Compilation("App", [libraryReference]), Items(mapping));
        var expected = PreCompilationMetadata.FromSymbol(output.GetTypeByMetadataName(mapping.ClrType)!);
        var facts = PreCompilationMetadata.ResolveClrType(mapping.ClrType, [.. MoaHarness.FrameworkReferences.Value, libraryReference, reference]);
        Assert.Multiple(() =>
        {
            Assert.That(MoaHarness.Errors(output), Is.Empty);
            Assert.That(diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
            Assert.That((facts.TypeName, facts.IsValueType, facts.IsStringEnum), Is.EqualTo((expected.TypeName, expected.IsValueType, expected.IsStringEnum)));
            Assert.That(facts.IsStringEnum, Is.False, "a codec-converted generated enum is not a string enum for union purposes");
        });
    }

    /// <summary>
    /// Mappings inherited through the Contracts/Endpoints split: the Endpoints project's sources are the same
    /// whether the contracts library arrives as a file, an in-memory image or a compilation reference.
    /// </summary>
    [Test]
    public void Inherited_mappings_generate_the_same_endpoints_for_every_reference_kind()
    {
        var contracts = ReferencedContractsTests.BuildContracts("separate-assembly", out var model, out _, out _);
        var sources = new[] { "file", "image", "compilation" }.Select(kind =>
        {
            var (output, _, result) = MoaHarness.Run(
                MoaHarness.Compilation("App", [ReferencedContractsTests.AsReference(contracts, kind), .. model]),
                [MoaHarness.OpenApi("/repo/shop.yaml", ReferencedContractsTests.ShopYaml, "Shop", "Endpoints")],
                "Exe");
            Assert.That(MoaHarness.Errors(output), Is.Empty, kind);
            return MoaHarness.MoaSources(result);
        }).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(sources[1], Is.EqualTo(sources[0]), "image vs file");
            Assert.That(sources[2], Is.EqualTo(sources[0]), "compilation vs file");
            // The endpoints use the referenced contracts (whose Price.Amount is the mapped Model.Money).
            Assert.That(sources[0].Values.Any(static s => s.Contains("global::Lib.Shop.Contracts.Price", StringComparison.Ordinal)), "the endpoints use the inherited contracts");
        });
    }

    /// <summary>Generic types are rejected today (MOA024); before compilation they are recognizable by name.</summary>
    [Test]
    public void Generic_types_are_rejected_today_and_recognizable_before_compilation()
    {
        var mapping = new MappingCase("generic", "App.Model.Box`1", "object", false, "namespace App.Model; public sealed class Box<T> { public T? Value { get; init; } }", null);
        var (_, diagnostics, _) = MoaHarness.Run(MoaHarness.Compilation("App", null, mapping.ConsumerSource!), Items(mapping));
        Assert.Multiple(() =>
        {
            Assert.That(diagnostics.Select(static d => d.Id), Does.Contain("MOA024"));
            Assert.That(mapping.ClrType, Does.Contain('`'), "a generic metadata name has an arity suffix, so the pre-compilation phase can skip it");
        });
    }

    private static ImmutableArray<MetadataReference> References(MappingCase mapping)
    {
        if (mapping.ReferencedSource is null)
        {
            return [];
        }

        var model = MoaHarness.Compilation("Model", null, mapping.ReferencedSource);
        Assert.That(MoaHarness.Errors(model), Is.Empty);
        return [MetadataReference.CreateFromImage(ReferencedContractsTests.Emit(model))];
    }

    private static string[] Sources(string? source) => source is null ? [] : [source];

    private static IEnumerable<MoaHarness.Item> Items(MappingCase mapping)
        =>
        [
            MoaHarness.OpenApi("/repo/things.yaml", Document(mapping.SchemaKind, mapping.InUnion), "Things"),
            MoaHarness.TypeMapping("/repo/things.yaml", "Target", mapping.ClrType),
        ];

    /// <summary>
    /// A stand-in for a consumer-declared type, from the facts known before compilation: the metadata name
    /// and the schema kind. Class versus struct is unknown; a class is assumed.
    /// </summary>
    private static string Stub(string clrType, string schemaKind)
    {
        var dot = clrType.LastIndexOf('.');
        var ns = string.Join(".", clrType[..dot].Split('.').Select(static s => Microsoft.CodeAnalysis.CSharp.SyntaxFacts.GetKeywordKind(s) != Microsoft.CodeAnalysis.CSharp.SyntaxKind.None ? "@" + s : s));
        var nesting = clrType[(dot + 1)..].Split('+');
        var builder = new StringBuilder($"namespace {ns};\n");
        foreach (var outer in nesting[..^1])
        {
            builder.Append($"public partial class {outer} {{ ");
        }

        builder.Append(schemaKind == "enum"
            ? $"{StringEnumAttribute} public enum {nesting[^1]} {{ }}"
            : $"public sealed class {nesting[^1]} {{ }}");
        builder.Append(string.Concat(Enumerable.Repeat(" }", nesting.Length - 1)));
        return builder.ToString();
    }

    /// <summary>A document whose <c>Target</c> schema is mapped, used required, optional, in arrays, maps and optionally a union.</summary>
    private static string Document(string schemaKind, bool inUnion)
    {
        var target = schemaKind == "enum"
            ? "      type: string\n      enum: [low, high]"
            : "      type: object\n      required: [amount]\n      properties:\n        amount: { type: number }";
        var union = inUnion
            ? "\n        choice:\n          oneOf:\n            - $ref: '#/components/schemas/Target'\n            - type: boolean"
            : string.Empty;
        return $$"""
            openapi: 3.0.3
            info: { title: Things, version: "1" }
            paths:
              /things:
                post:
                  operationId: postThing
                  requestBody:
                    required: true
                    content:
                      application/json:
                        schema: { $ref: '#/components/schemas/Holder' }
                  responses:
                    "200":
                      description: OK
                      content:
                        application/json:
                          schema: { $ref: '#/components/schemas/Holder' }
            components:
              schemas:
                Target:
            {{target}}
                Holder:
                  type: object
                  required: [required]
                  properties:
                    required: { $ref: '#/components/schemas/Target' }
                    optional: { $ref: '#/components/schemas/Target' }
                    list:
                      type: array
                      items: { $ref: '#/components/schemas/Target' }
                    map:
                      type: object
                      additionalProperties: { $ref: '#/components/schemas/Target' }{{union}}
            """;
    }
}