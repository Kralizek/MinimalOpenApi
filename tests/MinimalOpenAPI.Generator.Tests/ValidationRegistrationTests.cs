using Microsoft.CodeAnalysis;

namespace MinimalOpenAPI.Generator.Tests;

/// <summary>
/// Framework-specific validation registration (#128, #168). On .NET 11 and later, with two-phase generation, every
/// compilation that generates endpoints gets one assembly-local <c>AddValidation()</c> call before compilation,
/// guarded by <c>NET11_0_OR_GREATER</c> and registered for <c>AddMinimalOpenApi()</c>. On .NET 10 nothing is
/// generated (a second call site fails ASP.NET Core's validation generator there) and MOA031/MOA032 report a missing
/// or duplicated registration; MOA033 reports a call that single-phase generation cannot honour.
/// <c>MinimalOpenApiValidationRegistration=false</c> omits the generated registration of that project only, and
/// silences MOA031/MOA033 there: the project does not rely on ASP.NET Core validation for its generated endpoints.
/// </summary>
[TestFixture]
public class ValidationRegistrationTests
{
    private const string HintName = "MinimalOpenApi/ValidationRegistration.g.cs";
    private static readonly string[] Net10 = ["NET", "NET10_0", "NET10_0_OR_GREATER"];
    private static readonly string[] Net11 = ["NET", "NET11_0", "NET10_0_OR_GREATER", "NET11_0_OR_GREATER"];

    private const string ConstrainedRequestYaml = """
        openapi: 3.0.1
        info: { title: Notes, version: 1.0.0 }
        paths:
          /notes:
            post:
              operationId: createNote
              requestBody:
                required: true
                content:
                  application/json:
                    schema: { $ref: '#/components/schemas/NewNote' }
              responses:
                '201': { description: Created }
        components:
          schemas:
            NewNote:
              type: object
              required: [title]
              properties:
                title: { type: string, maxLength: 20 }
        """;

    private const string ConstrainedQueryYaml = """
        openapi: 3.0.1
        info: { title: Search, version: 1.0.0 }
        paths:
          /search:
            get:
              operationId: search
              parameters:
                - { name: q, in: query, schema: { type: string, minLength: 3 } }
              responses:
                '200': { description: OK }
        """;

    private const string ReferencedPropertyConstraintsYaml = """
        openapi: 3.0.1
        info: { title: Notes, version: 1.0.0 }
        paths:
          /notes:
            post:
              operationId: saveNotes
              requestBody:
                content:
                  application/json:
                    schema:
                      type: object
                      properties:
                        titles: { $ref: '#/components/schemas/TitlesAlias' }
              responses:
                '204': { description: Saved }
        components:
          schemas:
            TitlesAlias: { $ref: '#/components/schemas/Titles' }
            Titles: { type: array, maxItems: 2, items: { type: string } }
        """;

    // Constraints only on a response, a read-only property, a path parameter and array items: none is validated
    // on a request by ASP.NET Core.
    private const string UnvalidatedRequestYaml = """
        openapi: 3.0.1
        info: { title: Items, version: 1.0.0 }
        paths:
          /items/{id}:
            put:
              operationId: putItem
              parameters:
                - { name: id, in: path, required: true, schema: { type: string, maxLength: 5 } }
              requestBody:
                content:
                  application/json:
                    schema: { $ref: '#/components/schemas/Item' }
              responses:
                '200':
                  description: OK
                  content:
                    application/json:
                      schema: { $ref: '#/components/schemas/ItemView' }
        components:
          schemas:
            Item:
              type: object
              properties:
                id: { type: string, readOnly: true, maxLength: 5 }
                tags: { type: array, items: { type: string, maxLength: 5 } }
            ItemView:
              type: object
              properties:
                name: { type: string, maxLength: 5 }
        """;

    private const string OneCall = """
        using Microsoft.Extensions.DependencyInjection;
        namespace App
        {
            public static class Setup
            {
                public static void Configure(IServiceCollection services) => services.AddValidation();
            }
        }
        """;

    private const string TwoCalls = """
        using Microsoft.Extensions.DependencyInjection;
        namespace App
        {
            public static class Setup
            {
                public static void Configure(IServiceCollection services) => services.AddValidation();
                public static void Again(IServiceCollection services) => ValidationServiceCollectionExtensions.AddValidation(services);
            }
        }
        """;

    // An unrelated method of the same name is not a registration.
    private const string UnrelatedCall = """
        namespace App
        {
            public static class Setup
            {
                public static void AddValidation() { }
                public static void Configure() => AddValidation();
            }
        }
        """;

    private static GeneratorDriverRunResult Run(
        string userSource,
        string[] symbols,
        (string Name, string Yaml)[]? documents = null,
        Dictionary<string, string>? itemMetadata = null,
        params (string Key, string Value)[] properties)
    {
        var global = new Dictionary<string, string> { ["OutputType"] = "Library" };
        foreach (var (key, value) in properties)
            global[key] = value;
        documents ??= [("notes.yaml", ConstrainedRequestYaml)];
        return GeneratorTestHelper.RunGenerator(
            userSource,
            documents.Select(static d => (d.Name, d.Yaml)),
            rootNamespace: "App",
            additionalReferences: GeneratorTestHelper.FrameworkReferences,
            globalProperties: global,
            itemMetadata: itemMetadata,
            preprocessorSymbols: symbols).Result;
    }

    private static List<Diagnostic> Find(GeneratorDriverRunResult result, string id)
        => result.Diagnostics.Where(d => d.Id == id).ToList();

    private static string? RegistrationSource(GeneratorDriverRunResult result)
        => result.Results.SelectMany(static r => r.GeneratedSources)
            .Where(static s => s.HintName == HintName)
            .Select(static s => s.SourceText.ToString())
            .SingleOrDefault();

#if PRECOMPILATION
    [Test]
    public void One_guarded_registration_is_generated_before_compilation_for_all_endpoint_documents()
    {
        var result = Run("", Net11, [("notes.yaml", ConstrainedRequestYaml), ("search.yaml", ConstrainedQueryYaml)]);
        var source = RegistrationSource(result);

        Assert.Multiple(() =>
        {
            Assert.That(source, Is.Not.Null);
            Assert.That(source, Does.Contain("#if NET11_0_OR_GREATER"));
            Assert.That(source!.Split("services.AddValidation()").Length - 1, Is.EqualTo(1), "one call site per compilation");
            Assert.That(source, Does.Contain("[global::System.Runtime.CompilerServices.ModuleInitializer]"));
            Assert.That(source, Does.Contain("global::MinimalOpenAPI.ServiceCollectionExtensions.RegisterGeneratedServices("));
            Assert.That(result.Results.SelectMany(static r => r.GeneratedSources).Count(static s => s.HintName == HintName), Is.EqualTo(1));
        });
    }

    [Test]
    public void The_registration_compiles_for_net10_and_net11_and_calls_AddValidation_only_on_net11()
    {
        foreach (var symbols in new[] { Net10, Net11 })
        {
            var (result, output) = GeneratorTestHelper.RunGenerator(
                "", [("notes.yaml", ConstrainedRequestYaml)], rootNamespace: "App",
                globalProperties: new Dictionary<string, string> { ["OutputType"] = "Library" }, preprocessorSymbols: symbols);
            var tree = output.SyntaxTrees.Single(t => t.FilePath.EndsWith("ValidationRegistration.g.cs", StringComparison.Ordinal));
            var calls = tree.GetRoot().DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.InvocationExpressionSyntax>()
                .Count(static i => i.ToString().EndsWith("AddValidation()", StringComparison.Ordinal));

            Assert.Multiple(() =>
            {
                Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
                Assert.That(calls, Is.EqualTo(symbols == Net11 ? 1 : 0), "the call is compiled only on .NET 11 and later");
            });
        }
    }

    [TestCase("false")]
    [TestCase(" False ")]
    public void MinimalOpenApiValidationRegistration_false_omits_only_the_registration(string value)
    {
        var documents = new[] { ("notes.yaml", ConstrainedRequestYaml), ("search.yaml", ConstrainedQueryYaml) };
        var enabled = Run(OneCall, Net11, documents);
        var result = Run(OneCall, Net11, documents,
            properties: ("MinimalOpenApiValidationRegistration", value));
        var sources = result.Results.SelectMany(static r => r.GeneratedSources).ToList();
        var enabledSources = enabled.Results.SelectMany(static r => r.GeneratedSources)
            .Where(static source => source.HintName != HintName).ToDictionary(static source => source.HintName, static source => source.SourceText.ToString());

        Assert.Multiple(() =>
        {
            Assert.That(RegistrationSource(result), Is.Null, "no generated AddValidation() call");
            Assert.That(sources.Count(static s => s.HintName.EndsWith(".EndpointMapping.g.cs", StringComparison.Ordinal)), Is.EqualTo(2),
                "both documents still generate their endpoints");
            Assert.That(sources.ToDictionary(static source => source.HintName, static source => source.SourceText.ToString()),
                Is.EqualTo(enabledSources), "validation attributes and other generated code are unchanged");
        });
    }

    [Test]
    public void An_opted_out_project_with_an_explicit_AddValidation_call_compiles_on_net10_and_net11()
    {
        foreach (var symbols in new[] { Net10, Net11 })
        {
            var (result, output) = GeneratorTestHelper.RunGenerator(
                OneCall, [("notes.yaml", ConstrainedRequestYaml)], rootNamespace: "App",
                additionalReferences: GeneratorTestHelper.FrameworkReferences,
                globalProperties: new Dictionary<string, string> { ["OutputType"] = "Library", ["MinimalOpenApiValidationRegistration"] = "false" },
                preprocessorSymbols: symbols);

            Assert.Multiple(() =>
            {
                Assert.That(GeneratorTestHelper.GetCompilationErrors(output), Is.Empty);
                Assert.That(RegistrationSource(result), Is.Null);
                Assert.That(Find(result, "MOA031"), Is.Empty);
                Assert.That(Find(result, "MOA032"), Is.Empty);
            });
        }
    }

    [TestCase("true")]
    [TestCase("")]
    public void Other_values_keep_the_registration(string value)
        => Assert.That(RegistrationSource(Run("", Net11, properties: ("MinimalOpenApiValidationRegistration", value))), Is.Not.Null);

    // An application that validates with its own stack (FluentValidation, filters) opts out on every framework.
    [Test]
    public void The_opt_out_silences_MOA031_on_net10_but_not_MOA032()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Find(Run("", Net10, properties: ("MinimalOpenApiValidationRegistration", "false")), "MOA031"), Is.Empty);
            Assert.That(Find(Run("", Net10, properties: ("MinimalOpenApiValidationRegistration", "true")), "MOA031"), Has.Count.EqualTo(1));
            Assert.That(
                Find(Run(TwoCalls, Net10, properties: ("MinimalOpenApiValidationRegistration", "false")), "MOA032"),
                Has.Count.EqualTo(1),
                "two call sites still break ASP.NET Core's validation generator for the whole project");
        });
    }

    [Test]
    public void No_registration_is_generated_for_contracts_only_documents()
    {
        var result = Run("", Net11, itemMetadata: new() { ["MinimalOpenApiGenerate"] = "Contracts" });

        Assert.That(RegistrationSource(result), Is.Null);
    }

    [Test]
    public void No_registration_is_generated_for_a_failed_document()
    {
        var result = Run("", Net11, itemMetadata: new() { ["MinimalOpenApiGenerate"] = "Invalid" });

        Assert.That(Find(result, "MOA022"), Has.Count.EqualTo(1));
        Assert.That(RegistrationSource(result), Is.Null);
    }
#endif

    [Test]
    public void No_registration_is_generated_in_a_single_phase()
    {
#if PRECOMPILATION
        var result = Run("", Net11, properties: ("MinimalOpenApiPreCompilation", "false"));
#else
        var result = Run("", Net11);
#endif

        Assert.That(RegistrationSource(result), Is.Null);
    }

#if PRECOMPILATION
    [TestCase("notes.yaml", ConstrainedRequestYaml)]
    [TestCase("search.yaml", ConstrainedQueryYaml)]
    [TestCase("referenced.yaml", ReferencedPropertyConstraintsYaml)]
    public void MOA031_reports_validated_request_inputs_without_an_AddValidation_call_on_net10(string name, string yaml)
    {
        var moa031 = Find(Run("", Net10, [(name, yaml)]), "MOA031");

        Assert.Multiple(() =>
        {
            Assert.That(moa031, Has.Count.EqualTo(1));
            Assert.That(moa031[0].Severity, Is.EqualTo(DiagnosticSeverity.Warning));
            Assert.That(moa031[0].GetMessage(), Does.Contain($"'{name}'").And.Contain("no AddValidation() call site was found in this project")
                .And.Contain("set the MSBuild property MinimalOpenApiValidationRegistration to false"));
        });
    }

    [Test]
    public void MOA031_is_not_reported_with_an_AddValidation_call() => Assert.That(Find(Run(OneCall, Net10), "MOA031"), Is.Empty);

    [Test]
    public void An_unrelated_AddValidation_method_is_not_a_registration() => Assert.That(Find(Run(UnrelatedCall, Net10), "MOA031"), Has.Count.EqualTo(1));

    [Test]
    public void MOA031_is_not_reported_on_net11() => Assert.That(Find(Run("", Net11), "MOA031"), Is.Empty);

    [Test]
    public void MOA031_ignores_response_only_read_only_path_and_array_item_constraints()
        => Assert.That(Find(Run("", Net10, [("items.yaml", UnvalidatedRequestYaml)]), "MOA031"), Is.Empty);

    [Test]
    public void MOA031_is_not_reported_in_design_time_builds()
        => Assert.That(Find(Run("", Net10, properties: ("DesignTimeBuild", "true")), "MOA031"), Is.Empty);

    [Test]
    public void MOA031_is_not_reported_for_contracts_only_documents()
        => Assert.That(Find(Run("", Net10, itemMetadata: new() { ["MinimalOpenApiGenerate"] = "Contracts" }), "MOA031"), Is.Empty);
#endif

    [Test]
    public void MOA032_reports_several_AddValidation_call_sites_on_net10()
    {
        var moa032 = Find(Run(TwoCalls, Net10), "MOA032");

        Assert.Multiple(() =>
        {
            Assert.That(moa032, Has.Count.EqualTo(1));
            Assert.That(moa032[0].Severity, Is.EqualTo(DiagnosticSeverity.Warning));
            Assert.That(moa032[0].GetMessage(), Does.Contain("2 AddValidation() call sites").And.Contain("'notes.yaml'"));
            Assert.That(moa032[0].Location.IsInSource, Is.True);
            Assert.That(moa032[0].AdditionalLocations, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void MOA032_is_not_reported_for_one_call_site_or_on_net11()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Find(Run(OneCall, Net10), "MOA032"), Is.Empty);
            Assert.That(Find(Run(TwoCalls, Net11), "MOA032"), Is.Empty);
        });
    }

    [Test]
    public void MOA033_reports_an_AddValidation_call_that_single_phase_generation_cannot_honour()
    {
#if PRECOMPILATION
        var result = Run(OneCall, Net11, properties: ("MinimalOpenApiPreCompilation", "false"));
#else
        var result = Run(OneCall, Net11);
#endif
        var moa033 = Find(result, "MOA033");

        Assert.Multiple(() =>
        {
            Assert.That(moa033, Has.Count.EqualTo(1));
            Assert.That(moa033[0].Severity, Is.EqualTo(DiagnosticSeverity.Warning));
            Assert.That(moa033[0].GetMessage(), Does.Contain("cannot see the endpoints generated from 'notes.yaml'"));
            Assert.That(Find(result, "MOA031"), Is.Empty);
        });
    }

    [Test]
    public void MOA033_is_not_reported_without_a_call_or_without_validated_inputs()
    {
#if PRECOMPILATION
        (string, string)[] singlePhase = [("MinimalOpenApiPreCompilation", "false")];
#else
        (string, string)[] singlePhase = [];
#endif
        Assert.Multiple(() =>
        {
            Assert.That(Find(Run("", Net10, properties: singlePhase), "MOA033"), Is.Empty);
            Assert.That(Find(Run(OneCall, Net10, [("items.yaml", UnvalidatedRequestYaml)], properties: singlePhase), "MOA033"), Is.Empty);
        });
    }

    [Test]
    public void MOA033_is_not_reported_with_the_opt_out()
    {
#if PRECOMPILATION
        var result = Run(OneCall, Net11, properties: [("MinimalOpenApiPreCompilation", "false"), ("MinimalOpenApiValidationRegistration", "false")]);
#else
        var result = Run(OneCall, Net11, properties: ("MinimalOpenApiValidationRegistration", "false"));
#endif
        Assert.That(Find(result, "MOA033"), Is.Empty);
    }

#if PRECOMPILATION
    [Test]
    public void MOA033_is_not_reported_with_two_phase_generation() => Assert.That(Find(Run(OneCall, Net10), "MOA033"), Is.Empty);
#endif
}