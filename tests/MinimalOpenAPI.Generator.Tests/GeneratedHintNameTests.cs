namespace MinimalOpenAPI.Generator.Tests;

[TestFixture]
public class GeneratedHintNameTests
{
    private const string GetClientHandlerImpl = """
        public class GetClientHandler : GetClientEndpointBase
        {
            public override System.Threading.Tasks.Task<object> HandleAsync(
                System.Guid tenantId,
                System.Guid clientId,
                bool? includeDeleted,
                System.Threading.CancellationToken ct) => throw new System.NotImplementedException();
        }
        """;

    [Test]
    public void GeneratedSourcesUseStableStructuredHintNames()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: GetClientHandlerImpl,
            additionalFiles: [("openapi.yaml", OpenApiFixtures.GetClientYaml)],
            specNameOverride: "Clients");

        var generatedPaths = result.GeneratedTrees
            .Select(t => t.FilePath.Replace('\\', '/'))
            .ToArray();

        Assert.That(generatedPaths.Any(p => p.EndsWith("MinimalOpenApi/Clients/Schemas/Clients.Dtos.g.cs", StringComparison.OrdinalIgnoreCase)), Is.True);
        Assert.That(generatedPaths.Any(p => p.EndsWith("MinimalOpenApi/Clients/Operations/Clients.GetClientEndpointBase.g.cs", StringComparison.OrdinalIgnoreCase)), Is.True);
        Assert.That(generatedPaths.Any(p => p.EndsWith("MinimalOpenApi/Clients/Operations/Clients.GetClientEndpointConfigurationBase.g.cs", StringComparison.OrdinalIgnoreCase)), Is.True);
        Assert.That(generatedPaths.Any(p => p.EndsWith("MinimalOpenApi/Clients/Infrastructure/Clients.DependencyInjection.g.cs", StringComparison.OrdinalIgnoreCase)), Is.True);
        Assert.That(generatedPaths.Any(p => p.EndsWith("MinimalOpenApi/Clients/Infrastructure/Clients.EndpointMapping.g.cs", StringComparison.OrdinalIgnoreCase)), Is.True);
    }

    [Test]
    public void GeneratedSourcesOfADocumentKeepTheirOrder()
    {
        var (result, _) = GeneratorTestHelper.RunGenerator(
            userSource: GetClientHandlerImpl,
            additionalFiles: [("openapi.yaml", OpenApiFixtures.GetClientYaml)],
            specNameOverride: "Clients");

        const string prefix = "MinimalOpenApi/Clients/";
        var documentSources = result.GeneratedTrees
            .Select(t => t.FilePath.Replace('\\', '/'))
            .Select(p => p[(p.IndexOf(prefix, StringComparison.Ordinal) is var i and >= 0 ? i + prefix.Length : p.Length)..])
            .Where(p => p.Length > 0)
            .ToArray();

#if PRECOMPILATION
        // Two-phase orchestration: the contract-driven sources are added before compilation, the
        // registration sources afterwards; each group keeps the single-phase order.
        Assert.That(documentSources, Is.EqualTo(new[]
        {
            "Infrastructure/Clients.Contracts.g.cs",
            "Schemas/Clients.Dtos.g.cs",
            "Operations/Clients.GetClientEndpointBase.g.cs",
            "Operations/Clients.GetClientEndpointConfigurationBase.g.cs",
            "Infrastructure/Clients.EndpointMapping.g.cs",
            "Infrastructure/Clients.DependencyInjection.g.cs",
            "Infrastructure/Clients.EntryPoint.g.cs",
        }));
#else
        Assert.That(documentSources, Is.EqualTo(new[]
        {
            "Infrastructure/Clients.Contracts.g.cs",
            "Schemas/Clients.Dtos.g.cs",
            "Operations/Clients.GetClientEndpointBase.g.cs",
            "Operations/Clients.GetClientEndpointConfigurationBase.g.cs",
            "Infrastructure/Clients.DependencyInjection.g.cs",
            "Infrastructure/Clients.EntryPoint.g.cs",
            "Infrastructure/Clients.EndpointMapping.g.cs",
        }));
#endif
    }
}