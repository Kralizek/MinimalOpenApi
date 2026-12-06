using System.ComponentModel;
using System.Reflection;

namespace MinimalOpenAPI.ConsumerTests.ApiBaseline;

/// <summary>
/// The handler-facing API generated for the samples must match one checked-in baseline on every target
/// framework. The same baseline applies to every generator pipeline (the current generator and the future
/// pre-compilation pipeline of #128): for the same supported contract, what handlers and their tests can use
/// must not depend on the target framework, the SDK or the compiler's capabilities.
/// <para>
/// When the generated API changes on purpose, regenerate the baseline with
/// <c>MINIMALOPENAPI_UPDATE_API_BASELINE=1 dotnet test tests/MinimalOpenAPI.ConsumerTests</c>
/// and review the diff: a change here is a change to the public API of generated code.
/// </para>
/// </summary>
[TestFixture]
public sealed class HandlerFacingApiBaselineTests
{
    private const string BaselineFileName = "handler-facing-api.txt";

    [Test]
    public void HandlerFacingApi_MatchesTheBaseline()
    {
        var actual = HandlerFacingApi.Describe(SampleAssemblies.All);

        if (Environment.GetEnvironmentVariable("MINIMALOPENAPI_UPDATE_API_BASELINE") == "1")
        {
            var sourcePath = Path.Combine(SourceDirectory(), BaselineFileName);
            File.WriteAllText(sourcePath, actual);
            Assert.Ignore($"Updated {sourcePath}.");
        }

        var expected = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ApiBaseline", BaselineFileName)).ReplaceLineEndings("\n");
        if (actual == expected)
            return;

        var actualPath = Path.Combine(TestContext.CurrentContext.WorkDirectory, BaselineFileName + ".actual");
        File.WriteAllText(actualPath, actual);
        Assert.Fail(
            $"The handler-facing API differs from {BaselineFileName} on {RuntimeName()}: {FirstDifference(expected, actual)}\n" +
            $"Actual listing: {actualPath}. Set MINIMALOPENAPI_UPDATE_API_BASELINE=1 to update the baseline after reviewing the change.");
    }

    [Test]
    public void HandlerFacingApi_CoversEveryHandlerAndConfigurationBase()
    {
        var types = HandlerFacingApi.GetHandlerFacingTypes(SampleAssemblies.All);

        Assert.Multiple(() =>
        {
            Assert.That(types, Has.Member(typeof(global::MinimalOpenAPI.Samples.UnionsAndEnums.Openapi.Endpoints.ListPetsEndpointBase)));
            Assert.That(types, Has.Member(typeof(global::MinimalOpenAPI.Samples.UnionsAndEnums.Openapi.Endpoints.UploadPhotoEndpointConfigurationBase)));
            Assert.That(types, Has.Member(typeof(global::MinimalOpenAPI.Samples.UnionsAndEnums.Openapi.Contracts.AdoptionOutcome)));
            Assert.That(types, Has.Member(typeof(global::MinimalOpenAPI.Samples.UnionsAndEnums.Openapi.Contracts.PetStatus)));
            Assert.That(types, Has.Member(typeof(global::MinimalOpenAPI.Samples.ResponseResults.Openapi.Endpoints.GetOrderBadgeEndpointBase.OkFile)));
            Assert.That(types, Has.Member(typeof(global::Inventory.Stock.Contracts.StockLevel)), "DTOs of a Contracts library are reached from the Endpoints library.");
        });
    }

    /// <summary>
    /// The baseline leaves out <see cref="HandlerFacingApi.FrameworkDependentUnionInterface"/>; this pins what
    /// each framework must produce instead, so the difference stays deliberate and visible.
    /// </summary>
    [Test]
    public void GeneratedUnions_ImplementTheFrameworkSpecificIUnion()
    {
        var unions = HandlerFacingApi.GetHandlerFacingTypes(SampleAssemblies.All).Where(HandlerFacingApi.IsUnion).ToArray();

        Assert.That(unions, Is.Not.Empty);
        Assert.Multiple(() =>
        {
            foreach (var union in unions)
            {
                var markers = union.GetInterfaces()
                    .Where(i => i.FullName == HandlerFacingApi.FrameworkDependentUnionInterface)
                    .ToArray();
                Assert.That(markers, Has.Length.EqualTo(1), union.FullName);
                if (markers.Length != 1)
                    continue;
#if NET11_0_OR_GREATER
                // net11.0: the framework's public interface.
                Assert.That(markers[0], Is.SameAs(typeof(System.Runtime.CompilerServices.IUnion)), union.FullName);
#else
                // net10.0: the internal polyfill of the assembly that declares the union, never a public type.
                Assert.That(markers[0].IsPublic, Is.False, union.FullName);
                Assert.That(markers[0].Assembly, Is.SameAs(union.Assembly), union.FullName);
#endif
            }
        });
    }

    [Test]
    public void HandlerFacingApi_DoesNotRequireBindingInfrastructure()
    {
        var runtime = typeof(MinimalOpenApiHandlerBaseAttribute).Assembly;
        var external = HandlerFacingApi.GetReferencedExternalTypes(SampleAssemblies.All);

        Assert.That(
            external.Where(type => type.Assembly == runtime),
            Is.Empty,
            "Handler-facing types must not expose MinimalOpenAPI runtime types such as enum codecs or binding adapters.");
    }

    [Test]
    public void InfrastructureTypes_AreNotHandlerFacing()
    {
        var infrastructure = HandlerFacingApi.GetNonHandlerFacingTypes(SampleAssemblies.All);
        // Exported types only: the bindings are public, and on net11.0 the net10.0 samples also hold internal types
        // that ASP.NET Core's validations generator derived from .NET 10 validation types, which the .NET 11 runtime
        // cannot load.
        var bindings = SampleAssemblies.All.SelectMany(static assembly => assembly.GetExportedTypes())
            .Where(static type => type.FullName?.Contains(".MinimalOpenApiEndpointBindings", StringComparison.Ordinal) == true)
            .ToArray();

        Assert.That(bindings, Is.Not.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(infrastructure, Has.Member(typeof(global::MinimalOpenAPI.Samples.UnionsAndEnums.Openapi.Contracts.MinimalOpenApiEnumCodecs)));
            Assert.That(infrastructure, Has.Member(typeof(global::MinimalOpenAPI.Samples.UnionsAndEnums.Openapi.Contracts.MinimalOpenApiEnumCodecs.PetStatusCodec)));
            Assert.That(infrastructure, Has.Member(typeof(global::MinimalOpenAPI.Samples.UnionsAndEnums.Openapi.Contracts.AdoptionOutcomeJsonClassifier)));
            Assert.That(infrastructure, Has.Member(typeof(global::MinimalOpenAPI.Samples.UnionsAndEnums.Openapi.OpenapiMinimalOpenApi)));
            foreach (var binding in bindings)
            {
                Assert.That(binding.IsVisible, Is.True, binding.FullName);
                Assert.That(binding.GetCustomAttribute<EditorBrowsableAttribute>()?.State, Is.EqualTo(EditorBrowsableState.Never), binding.FullName);
                Assert.That(infrastructure, Has.Member(binding), binding.FullName);
            }
        });
    }

    private static string FirstDifference(string expected, string actual)
    {
        var expectedLines = expected.Split('\n');
        var actualLines = actual.Split('\n');
        for (var i = 0; i < Math.Max(expectedLines.Length, actualLines.Length); i++)
        {
            var e = i < expectedLines.Length ? expectedLines[i] : "<end of file>";
            var a = i < actualLines.Length ? actualLines[i] : "<end of file>";
            if (e != a)
                return $"line {i + 1}\n  expected: {e}\n  actual:   {a}";
        }

        return "no line differs";
    }

    private static string RuntimeName() => System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription;

    private static string SourceDirectory()
        => typeof(HandlerFacingApiBaselineTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "ApiBaselineSourceDirectory").Value!;
}