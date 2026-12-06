using Microsoft.CodeAnalysis;

namespace MinimalOpenAPI.Generator.Tests;

/// <summary>
/// Native compatibility diagnostics (#128): a requested Native AOT or trimmed deployment that MinimalOpenAPI cannot
/// support fails the build; a JIT build that still runs but loses a capability is a warning; ordinary JIT builds and
/// IDE design-time builds report nothing. This suite runs without pre-compilation output (Roslyn 4.11, single phase)
/// and, as <c>Generator.PreCompilationTests</c>, with it (two-phase).
/// </summary>
[TestFixture]
public class NativePublishingDiagnosticsTests
{
    private const string HandlerSource = """
        using System.Threading;
        using System.Threading.Tasks;
        using Microsoft.AspNetCore.Http.HttpResults;
        namespace TestApp.Clients.Endpoints
        {
            public sealed class GetClientEndpoint : GetClientEndpointBase
            {
                public override Task<Results<Ok<TestApp.Clients.Contracts.Client>, NotFound>> HandleAsync(Request request, CancellationToken cancellationToken)
                    => Task.FromResult<Results<Ok<TestApp.Clients.Contracts.Client>, NotFound>>(TypedResults.NotFound());
            }
        }
        """;

    private static GeneratorDriverRunResult Run(params (string Key, string Value)[] properties)
        => Run(OpenApiFixtures.GetClientYaml, null, properties);

    private static GeneratorDriverRunResult Run(string yaml, Dictionary<string, string>? itemMetadata, params (string Key, string Value)[] properties)
    {
        var global = new Dictionary<string, string> { ["OutputType"] = "Exe" };
        foreach (var (key, value) in properties)
            global[key] = value;
        return GeneratorTestHelper.RunGenerator(
            HandlerSource, [("openapi.yaml", yaml)], specNameOverride: "Clients", globalProperties: global,
            itemMetadata: itemMetadata).Result;
    }

    private static List<Diagnostic> Find(GeneratorDriverRunResult result, string id)
        => result.Diagnostics.Where(d => d.Id == id).ToList();

    // The single phase is the default here without pre-compilation output, and the opt-out with it.
    private static (string, string)[] SinglePhase(params (string, string)[] properties)
#if PRECOMPILATION
        => [("MinimalOpenApiPreCompilation", "false"), .. properties];
#else
        => properties;
#endif

    [TestCase("PublishAot", TestName = "MOA027 is an error for a single-phase PublishAot build")]
    [TestCase("PublishTrimmed", TestName = "MOA027 is an error for a single-phase PublishTrimmed build (trimming only)")]
    public void A_single_phase_native_build_fails_with_MOA027(string property)
    {
        var moa027 = Find(Run(SinglePhase((property, "true"))), "MOA027");

        Assert.Multiple(() =>
        {
            Assert.That(moa027, Has.Count.EqualTo(1));
            Assert.That(moa027[0].Severity, Is.EqualTo(DiagnosticSeverity.Error));
            Assert.That(moa027[0].GetMessage(), Does.Contain("publishes with Native AOT or trimming (PublishAot or PublishTrimmed)"));
#if PRECOMPILATION
            Assert.That(moa027[0].GetMessage(), Does.Contain("MinimalOpenApiPreCompilation is set to false"));
#else
            Assert.That(moa027[0].GetMessage(), Does.Contain("the compiler does not support pre-compilation source output"));
#endif
        });
    }

    [Test]
    public void MOA027_is_a_warning_for_an_explicit_Request_Delegate_Generator_request_in_a_single_phase_JIT_build()
    {
        var moa027 = Find(Run(SinglePhase(("EnableRequestDelegateGenerator", "true"))), "MOA027");

        Assert.Multiple(() =>
        {
            Assert.That(moa027, Has.Count.EqualTo(1));
            Assert.That(moa027[0].Severity, Is.EqualTo(DiagnosticSeverity.Warning));
            Assert.That(moa027[0].GetMessage(), Does.Contain("They still run under JIT"));
        });
    }

    [Test]
    public void An_ordinary_single_phase_JIT_build_reports_no_native_diagnostic()
    {
        var result = Run(SinglePhase());

        Assert.That(result.Diagnostics.Select(static d => d.Id), Has.None.AnyOf("MOA027", "MOA028", "MOA029", "MOA030"));
    }

    [TestCase("PublishAot")]
    [TestCase("PublishTrimmed")]
    public void A_single_phase_native_design_time_build_reports_nothing(string property)
    {
        var result = Run(SinglePhase((property, "true"), ("DesignTimeBuild", "true")));

        Assert.That(result.Diagnostics.Select(static d => d.Id), Has.None.AnyOf("MOA027", "MOA030"));
    }

#if PRECOMPILATION
    [TestCase("PublishAot")]
    [TestCase("PublishTrimmed")]
    public void A_two_phase_native_build_reports_no_MOA027(string property)
        => Assert.That(Find(Run((property, "true")), "MOA027"), Is.Empty);
#endif

    // An executable that publishes natively but turns the Request Delegate Generator off would build its generated
    // endpoints with reflection: MOA030 fails the build and says how to enable it, in either orchestration.
    [TestCase("PublishAot", TestName = "MOA030 is an error for PublishAot with the Request Delegate Generator disabled")]
    [TestCase("PublishTrimmed", TestName = "MOA030 is an error for PublishTrimmed with the Request Delegate Generator disabled")]
    public void Native_publishing_with_the_Request_Delegate_Generator_disabled_fails_with_MOA030(string property)
    {
        var moa030 = Find(Run((property, "true"), ("EnableRequestDelegateGenerator", "false")), "MOA030");

        Assert.Multiple(() =>
        {
            Assert.That(moa030, Has.Count.EqualTo(1));
            Assert.That(moa030[0].Severity, Is.EqualTo(DiagnosticSeverity.Error));
            Assert.That(moa030[0].GetMessage(), Does.Contain("'openapi.yaml'")
                .And.Contain("Remove the EnableRequestDelegateGenerator setting (the SDK enables it for PublishAot and PublishTrimmed) or set it to true"));
        });
    }

    [TestCase(false, null, TestName = "MOA030 is not reported for a JIT build with the Request Delegate Generator disabled")]
    [TestCase(true, "DesignTimeBuild", TestName = "MOA030 is not reported in a native design-time build")]
    [TestCase(true, "Contracts", TestName = "MOA030 is not reported for a native build that generates only contracts")]
    public void MOA030_is_not_reported_without_native_endpoints(bool native, string? setting)
    {
        var properties = new List<(string, string)> { ("EnableRequestDelegateGenerator", "false") };
        if (native)
            properties.Add(("PublishAot", "true"));
        if (setting == "DesignTimeBuild")
            properties.Add(("DesignTimeBuild", "true"));
        var metadata = setting == "Contracts" ? new Dictionary<string, string> { ["MinimalOpenApiGenerate"] = "Contracts" } : null;

        var result = Run(OpenApiFixtures.GetClientYaml, metadata, [.. properties]);

        Assert.That(Find(result, "MOA030"), Is.Empty);
    }
}