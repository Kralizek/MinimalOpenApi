using System.Text.Json.Serialization;

namespace ReflectionFree;

/// <summary>With single-phase generation, no JSON context is generated, so nothing is registered.</summary>
[TestFixture]
public class SinglePhaseTests
{
    [Test]
    public void NoGeneratedJsonContexts()
    {
        var contexts = typeof(SinglePhaseTests).Assembly.GetTypes()
            .Where(t => typeof(JsonSerializerContext).IsAssignableFrom(t) && t.Namespace?.EndsWith(".Endpoints", StringComparison.Ordinal) == true && t.Name.Contains("MinimalOpenApiJsonContext_", StringComparison.Ordinal))
            .Select(t => t.Name)
            .ToList();

#if MOA_SINGLE_PHASE
        Assert.That(contexts, Is.Empty);
#else
        Assert.That(contexts, Has.Count.EqualTo(3));
#endif
    }
}