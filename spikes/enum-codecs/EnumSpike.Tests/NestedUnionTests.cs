// Nested unions (MOA reports MOA025 for them): compiled in every mode to compare with the baseline.
using System.Text.Json;
using System.Text.Json.Serialization;
using EnumSpike.Tests.Probe.Contracts;

namespace EnumSpike.Tests;

[JsonUnion(TypeClassifier = typeof(JsonUnionTypeStructuralClassifier))] public union NestedStructural(StatusOrDog, Cat);
[JsonUnion] public union NestedDefault(StatusOrDog, Cat);

[TestFixture]
public class NestedUnionTests
{
    [Test]
    public void Record_nested_unions()
    {
        var o = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var m = new Matrix();
        foreach (var json in new[] { "\"on-hold\"", "\"OnHold\"", "{\"name\":\"rex\",\"breed\":\"lab\"}", "{\"name\":\"tom\",\"lives\":9}" })
        {
            m.Record("union-nested", "nested (StatusOrDog, Cat) structural", "native", json, () => JsonSerializer.Deserialize<NestedStructural>(json, o));
            m.Record("union-nested", "nested (StatusOrDog, Cat) default", "native", json, () => JsonSerializer.Deserialize<NestedDefault>(json, o));
        }

        m.Write("union-nested");
    }
}
