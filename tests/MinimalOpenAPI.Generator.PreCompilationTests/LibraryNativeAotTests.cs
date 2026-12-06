using Microsoft.CodeAnalysis;

using MinimalOpenAPI.Generator.Tests;

namespace MinimalOpenAPI.Generator.PreCompilationTests;

/// <summary>
/// Endpoint-generating class libraries (#128, phase 5): MinimalOpenAPI never enables the Request Delegate Generator
/// itself. A library opts in explicitly with <c>EnableRequestDelegateGenerator</c> set to true in its own project,
/// because the application's <c>PublishAot</c> is not visible when the library compiles. The library records in its
/// document attribute whether its compiled endpoints can run under Native AOT, and an application published with
/// Native AOT or trimming fails with MOA028 for each one that cannot.
/// </summary>
[TestFixture]
public class LibraryNativeAotTests
{
    private static Dictionary<string, string> Library(params (string Key, string Value)[] properties)
    {
        var result = new Dictionary<string, string> { ["OutputType"] = "Library" };
        foreach (var (key, value) in properties)
            result[key] = value;
        return result;
    }

    private static (GeneratorDriverRunResult Result, Compilation Output) RunLibrary(Dictionary<string, string> properties)
        => GeneratorTestHelper.RunGenerator(
            "",
            [("openapi.yaml", OpenApiFixtures.GetClientYaml)],
            rootNamespace: "Lib",
            specNameOverride: "Clients",
            additionalReferences: [Runtime],
            globalProperties: properties);

    private static MetadataReference Runtime => MetadataReference.CreateFromFile(typeof(MinimalOpenApiContractsAttribute).Assembly.Location);

    private static string EntryPoint(GeneratorDriverRunResult result) => GeneratorTestHelper.GetGeneratedSource(result, "Clients.EntryPoint.g.cs");

    [Test]
    public void A_library_whose_endpoints_the_Request_Delegate_Generator_sees_records_no_limitation()
    {
        var (result, _) = RunLibrary(Library(("EnableRequestDelegateGenerator", "true")));

        Assert.Multiple(() =>
        {
            Assert.That(EntryPoint(result), Does.Not.Contain("NativeAotLimitation"));
            Assert.That(EntryPoint(result), Does.Contain(", NativeAotCompatible = true)]"));
            Assert.That(result.Diagnostics.Select(d => d.Id), Has.None.EqualTo("MOA027"));
        });
    }

    [Test]
    public void A_single_phase_library_that_asks_for_the_Request_Delegate_Generator_records_its_limitation_and_warns_with_MOA027()
    {
        var (result, _) = RunLibrary(Library(("MinimalOpenApiPreCompilation", "false"), ("EnableRequestDelegateGenerator", "true")));

        var moa027 = result.Diagnostics.Where(d => d.Id == "MOA027").ToList();
        Assert.Multiple(() =>
        {
            Assert.That(EntryPoint(result), Does.Contain("NativeAotLimitation = \"it was compiled with MinimalOpenApiPreCompilation set to false"));
            Assert.That(moa027, Has.Count.EqualTo(1));
            Assert.That(moa027[0].Severity, Is.EqualTo(DiagnosticSeverity.Warning));
        });
    }

    // A library is a JIT build: without an explicit opt-in it gets neither the Request Delegate Generator nor a
    // native diagnostic, and records why a native host cannot use its endpoints.
    [TestCase(null)]
    [TestCase("false")]
    public void A_library_without_the_Request_Delegate_Generator_records_its_limitation_without_diagnostics(string? setting)
    {
        var properties = setting is null ? Library() : Library(("EnableRequestDelegateGenerator", setting));
        var (result, _) = RunLibrary(properties);

        Assert.Multiple(() =>
        {
            Assert.That(EntryPoint(result), Does.Contain("NativeAotLimitation = \"it was compiled without the Request Delegate Generator (EnableRequestDelegateGenerator was not set to true in the library's project)"));
            Assert.That(result.Diagnostics.Select(d => d.Id), Has.None.AnyOf("MOA027", "MOA028", "MOA029", "MOA030"));
        });
    }

    [Test]
    public void An_application_records_no_limitation()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            "",
            [("openapi.yaml", OpenApiFixtures.GetClientYaml)],
            rootNamespace: "App",
            specNameOverride: "Clients",
            additionalReferences: [Runtime],
            globalProperties: new Dictionary<string, string> { ["OutputType"] = "Exe" });

        Assert.Multiple(() =>
        {
            Assert.That(EntryPoint(result), Does.Not.Contain("NativeAotLimitation"));
            Assert.That(EntryPoint(result), Does.Not.Contain("NativeAotCompatible"));
        });
    }

    [TestCase("PublishAot", false, true)]
    [TestCase("PublishTrimmed", false, true)]
    [TestCase("PublishAot", true, false)]
    [TestCase(null, false, false)]
    public void An_application_published_natively_reports_MOA028_for_referenced_library_endpoints_with_a_limitation(
        string? publishProperty, bool designTime, bool expected)
    {
        var (libraryRun, libraryOutput) = RunLibrary(Library());
        Assert.That(libraryRun.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
        var library = GeneratorTestHelper.WithFrameworkReferences(libraryOutput, Runtime).ToMetadataReference();

        var properties = new Dictionary<string, string> { ["OutputType"] = "Exe" };
        if (publishProperty is not null)
            properties[publishProperty] = "true";
        if (designTime)
            properties["DesignTimeBuild"] = "true";
        var (hostRun, _) = GeneratorTestHelper.RunGenerator(
            "", [], rootNamespace: "Host", additionalReferences: [Runtime, library], globalProperties: properties);

        var moa028 = hostRun.Diagnostics.Where(d => d.Id == "MOA028").ToList();
        Assert.Multiple(() =>
        {
            Assert.That(moa028, Has.Count.EqualTo(expected ? 1 : 0));
            if (expected)
            {
                Assert.That(moa028[0].Severity, Is.EqualTo(DiagnosticSeverity.Error));
                Assert.That(moa028[0].GetMessage(), Does.Contain("Lib.Clients.ClientsMinimalOpenApi"));
                Assert.That(moa028[0].GetMessage(), Does.Contain("compiled without the Request Delegate Generator"));
                Assert.That(moa028[0].GetMessage(), Does.Contain("Rebuild that library with EnableRequestDelegateGenerator set to true in the library's project"));
            }
        });
    }

    [Test]
    public void An_application_published_natively_does_not_report_MOA028_for_a_library_without_a_limitation()
    {
        var (_, libraryOutput) = RunLibrary(Library(("EnableRequestDelegateGenerator", "true")));
        var library = GeneratorTestHelper.WithFrameworkReferences(libraryOutput, Runtime).ToMetadataReference();

        var (hostRun, _) = GeneratorTestHelper.RunGenerator(
            "", [], rootNamespace: "Host", additionalReferences: [Runtime, library],
            globalProperties: new Dictionary<string, string> { ["OutputType"] = "Exe", ["PublishAot"] = "true" });

        Assert.That(hostRun.Diagnostics.Select(d => d.Id), Has.None.EqualTo("MOA028"));
    }

    [TestCase("PublishAot", true)]
    [TestCase("PublishTrimmed", true)]
    [TestCase(null, false)]
    public void An_application_published_natively_reports_MOA028_for_a_library_from_an_earlier_release(string? publishProperty, bool expected)
    {
        // A library compiled by an earlier MinimalOpenAPI release records its document without NativeAotLimitation
        // or NativeAotCompatible: whether its endpoints were intercepted is unknown, so it is not silently trusted.
        const string earlierRelease = """
            [assembly: MinimalOpenAPI.MinimalOpenApiDocument(typeof(Old.Clients.ClientsMinimalOpenApi))]
            namespace Old.Clients { public static class ClientsMinimalOpenApi { public static void Register() { } } }
            """;
        var old = Microsoft.CodeAnalysis.CSharp.CSharpCompilation.Create(
            "OldLibrary",
            [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(earlierRelease)],
            [Runtime, .. GeneratorTestHelper.WithFrameworkReferences(
                Microsoft.CodeAnalysis.CSharp.CSharpCompilation.Create("empty")).References],
            new Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.That(old.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);

        var properties = new Dictionary<string, string> { ["OutputType"] = "Exe" };
        if (publishProperty is not null)
            properties[publishProperty] = "true";
        var (hostRun, _) = GeneratorTestHelper.RunGenerator(
            "", [], rootNamespace: "Host", additionalReferences: [Runtime, old.ToMetadataReference()], globalProperties: properties);

        var moa028 = hostRun.Diagnostics.Where(d => d.Id == "MOA028").ToList();
        Assert.Multiple(() =>
        {
            Assert.That(moa028, Has.Count.EqualTo(expected ? 1 : 0));
            if (expected)
            {
                Assert.That(moa028[0].Severity, Is.EqualTo(DiagnosticSeverity.Error));
                Assert.That(moa028[0].GetMessage(), Does.Contain("'Old.Clients.ClientsMinimalOpenApi' in referenced assembly 'OldLibrary'"));
                Assert.That(moa028[0].GetMessage(), Does.Contain("compatibility is unknown"));
                Assert.That(moa028[0].GetMessage(), Does.Contain("Rebuild that library with this MinimalOpenAPI release, with EnableRequestDelegateGenerator set to true in the library's project."));
            }
        });
    }
}