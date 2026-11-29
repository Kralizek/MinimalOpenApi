using System.Reflection;
using System.Text.Json;

namespace MinimalOpenAPI.Generator.Tests;

/// <summary>
/// The generated enum codecs (#141): matching precedence, ambiguity, identifier collisions,
/// escaping, large enums and the generated infrastructure names. Each test runs the real generator,
/// compiles the output and calls the generated codec.
/// </summary>
[TestFixture]
public class EnumCodecGenerationTests
{
    private static readonly object[] Collisions =
    [
        new object[] { new[] { "a", "A" }, new[] { "A", "A2" } },
        new object[] { new[] { "on-hold", "on_hold", "onHold" }, new[] { "OnHold", "OnHold2", "OnHold3" } },
        new object[] { new[] { "", "Empty" }, new[] { "Empty", "Empty2" } },
        new object[] { new[] { "1st", "Value1st" }, new[] { "Value1st", "Value1st2" } },
        new object[] { new[] { "x.y", "x y", "XY" }, new[] { "XY", "XY2", "XY3" } },
        new object[] { new[] { "a", "A", "A2" }, new[] { "A", "A3", "A2" } },
    ];

    [TestCaseSource(nameof(Collisions))]
    public void Colliding_identifiers_get_numeric_suffixes(string[] values, string[] expectedMembers)
    {
        var codec = GeneratedEnumCodec.Create(values);

        Assert.That(codec.Errors, Is.Empty, codec.Source);
        Assert.That(codec.MemberNames, Is.EqualTo(expectedMembers), "the first member keeps its identifier");
        Assert.Multiple(() =>
        {
            for (var i = 0; i < values.Length; i++)
            {
                Assert.That(codec.Parse(values[i]), Is.EqualTo(expectedMembers[i]), $"authored '{values[i]}'");
                Assert.That(codec.Format(expectedMembers[i]), Is.EqualTo(values[i]));
            }
        });
    }

    [Test]
    public void Enums_without_collisions_keep_their_members_and_values()
    {
        var codec = GeneratedEnumCodec.Create(["in-transit", "delivered", "on_hold", "1", "x.y"]);

        Assert.That(codec.MemberNames, Is.EqualTo(new[] { "InTransit", "Delivered", "OnHold", "Value1", "XY" }));
        Assert.That(Enum.GetValues(codec.EnumType!).Cast<object>().Select(Convert.ToInt32), Is.EqualTo(new[] { 0, 1, 2, 3, 4 }));
    }

    [Test]
    public void Duplicated_authored_values_are_one_member()
    {
        var codec = GeneratedEnumCodec.Create(["a", "b", "a"]);

        Assert.That(codec.Errors, Is.Empty);
        Assert.That(codec.MemberNames, Is.EqualTo(new[] { "A", "B" }));
    }

    [Test]
    public void Suffixed_members_follow_contract_precedence()
    {
        var codec = GeneratedEnumCodec.Create(["a", "A"]);
        Assert.Multiple(() =>
        {
            Assert.That(codec.Parse("a"), Is.EqualTo("A"));
            Assert.That(codec.Parse("A"), Is.EqualTo("A2"), "the authored value \"A\" wins over member A's C# name");
            Assert.That(codec.Parse("A2"), Is.EqualTo("A2"));
            Assert.That(codec.Parse("a2"), Is.EqualTo("A2"));
        });

        var hold = GeneratedEnumCodec.Create(["on-hold", "on_hold", "onHold"]);
        Assert.Multiple(() =>
        {
            Assert.That(hold.Parse("on_hold"), Is.EqualTo("OnHold2"));
            Assert.That(hold.Parse("onHold"), Is.EqualTo("OnHold3"));
            Assert.That(hold.Parse("OnHold"), Is.EqualTo("OnHold"), "exact C# name");
            Assert.That(hold.Parse("ON-HOLD"), Is.EqualTo("OnHold"), "unambiguous ignoring case");
            Assert.That(hold.Parse("onhold"), Is.Null, "the C# name OnHold and the authored onHold ignoring case: ambiguous");
        });
    }

    [Test]
    public void Exact_authored_values_take_precedence_and_ambiguous_aliases_are_rejected()
    {
        var shadow = GeneratedEnumCodec.Create(["Active", "ACTIVE"]);
        Assert.Multiple(() =>
        {
            Assert.That(shadow.Parse("Active"), Is.EqualTo("Active"));
            Assert.That(shadow.Parse("ACTIVE"), Is.EqualTo("ACTIVE"));
            Assert.That(shadow.Parse("active"), Is.Null, "differs only by case from two members");
        });

        var overlap = GeneratedEnumCodec.Create(["in-transit", "intransit"]);
        Assert.Multiple(() =>
        {
            Assert.That(overlap.Parse("intransit"), Is.EqualTo("Intransit"), "exact authored value");
            Assert.That(overlap.Parse("InTransit"), Is.EqualTo("InTransit"), "exact C# name");
            Assert.That(overlap.Parse("Intransit"), Is.EqualTo("Intransit"), "exact C# name");
            Assert.That(overlap.Parse("INTRANSIT"), Is.Null, "ignoring case it is an authored value and another member's C# name");
            Assert.That(overlap.Parse("IN-TRANSIT"), Is.EqualTo("InTransit"));
        });
    }

    [Test]
    public void A_csharp_name_spelled_like_another_members_authored_value_is_shadowed()
    {
        // ToEnumMemberName is not idempotent: "+z" becomes z while "z" becomes Z, so the C# name of
        // the first member is the authored value of the second one.
        var codec = GeneratedEnumCodec.Create(["+z", "z"]);

        Assert.That(codec.MemberNames, Is.EqualTo(new[] { "z", "Z" }));
        Assert.Multiple(() =>
        {
            Assert.That(codec.Parse("z"), Is.EqualTo("Z"), "the authored value wins over the C# name");
            Assert.That(codec.Parse("+z"), Is.EqualTo("z"));
            Assert.That(codec.Parse("Z"), Is.EqualTo("Z"));
            Assert.That(codec.Parse("+Z"), Is.EqualTo("z"), "unambiguous ignoring case");
        });
        Assert.That(codec.Source, Does.Contain("// The C# name \"z\" is the authored value of Z, which takes precedence."));
    }

    [Test]
    public void Numbers_are_values_only_when_authored()
    {
        var numeric = GeneratedEnumCodec.Create(["1", "2", "10"]);
        Assert.Multiple(() =>
        {
            Assert.That(numeric.Parse("1"), Is.EqualTo("Value1"), "authored numeric string, not ordinal 1");
            Assert.That(numeric.Parse("2"), Is.EqualTo("Value2"));
            Assert.That(numeric.Parse("10"), Is.EqualTo("Value10"));
            Assert.That(numeric.Parse("0"), Is.Null, "ordinals are rejected");
            Assert.That(numeric.Parse("3"), Is.Null);
            Assert.That(numeric.Parse("01"), Is.Null);
            Assert.That(numeric.Parse("value10"), Is.EqualTo("Value10"), "C# name ignoring case");
        });

        var named = GeneratedEnumCodec.Create(["delivered"]);
        Assert.Multiple(() =>
        {
            foreach (var rejected in new[] { "0", "-0", "+0", "1", "0x0", "Delivered,Delivered", "delivered, delivered", "", "   " })
                Assert.That(named.Parse(rejected), Is.Null, $"'{rejected}'");
        });
    }

    [Test]
    public void Text_with_surrounding_white_space_is_retried_last()
    {
        var codec = GeneratedEnumCodec.Create(["in-transit", "delivered"]);
        Assert.Multiple(() =>
        {
            Assert.That(codec.Parse(" delivered"), Is.EqualTo("Delivered"));
            Assert.That(codec.Parse("delivered\t\n"), Is.EqualTo("Delivered"));
            Assert.That(codec.Parse("  IN-TRANSIT "), Is.EqualTo("InTransit"));
            Assert.That(codec.Parse(" InTransit "), Is.EqualTo("InTransit"));
            Assert.That(codec.Parse("deli vered"), Is.Null, "only leading and trailing white space");
            Assert.That(codec.Parse(" "), Is.Null);
        });

        // An authored value with surrounding white space disables the retry for the whole enum.
        var padded = GeneratedEnumCodec.Create([" a", "a"]);
        Assert.Multiple(() =>
        {
            Assert.That(padded.Parse(" a"), Is.EqualTo("A"));
            Assert.That(padded.Parse("a"), Is.EqualTo("A2"));
            Assert.That(padded.Parse("a "), Is.Null);
            Assert.That(padded.Parse("  a"), Is.Null);
        });

        // White space alone is never an authored empty value.
        var empty = GeneratedEnumCodec.Create(["", "x"]);
        Assert.That(empty.Parse(""), Is.EqualTo("Empty"));
        Assert.That(empty.Parse("  "), Is.Null);
    }

    [Test]
    public void Undefined_values_have_no_wire_representation()
    {
        var codec = GeneratedEnumCodec.Create(["delivered"]);

        Assert.That(codec.FormatValue(42), Is.Null);
        Assert.That(codec.FormatValue(-1), Is.Null);
    }

    [Test]
    public void Escaped_and_unicode_values_round_trip()
    {
        string[] values = ["quote\"d", "back\\slash", "tab\tx", "new\nline", "emoji-😀", "nul\0x", "line" + (char)0x2028 + "sep", "ΣΊΣΥΦΟΣ", "", "café", "<tag>&"];
        var codec = GeneratedEnumCodec.Create(values);

        Assert.That(codec.Errors, Is.Empty, string.Join("\n", codec.Errors));
        Assert.Multiple(() =>
        {
            foreach (var value in values)
            {
                var member = codec.Parse(value);
                Assert.That(member, Is.Not.Null, $"authored '{value}'");
                Assert.That(codec.Format(member!), Is.EqualTo(value));
                Assert.That(codec.SerializeWithCodec(member!), Is.EqualTo(JsonSerializer.Serialize(value)), "UTF-8 output, escaped like a string");
                Assert.That(codec.DeserializeWithCodec(JsonSerializer.Serialize(value)), Is.EqualTo(member));
            }

            Assert.That(codec.Parse("σίσυφος"), Is.EqualTo(codec.Parse("ΣΊΣΥΦΟΣ")), "OrdinalIgnoreCase folds Greek");
            Assert.That(codec.Parse("CAFÉ"), Is.EqualTo("Café"));
        });
    }

    [Test]
    public void Randomized_contracts_match_the_runtime_ordinal_ignore_case_oracle([Values(1, 2, 3, 4)] int seed)
    {
        var random = new Random(seed);
        // Letters whose case mappings are not ASCII (é/É, ß, dotless ı and dotted İ, the Kelvin sign,
        // long s, title-case ǅ), plus separators, digits and white space.
        string[] alphabet = ["a", "A", "b", "B", "s", "S", "k", "K", "-", "_", " ", "1", "é", "É", "ß", "ı", "I", "i", "İ", "K", "ſ", "ǅ", "ǆ"];
        for (var round = 0; round < 10; round++)
        {
            var values = Enumerable.Range(0, random.Next(2, 8))
                .Select(_ => string.Concat(Enumerable.Range(0, random.Next(0, 4)).Select(_ => alphabet[random.Next(alphabet.Length)])))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            var codec = GeneratedEnumCodec.Create(values);
            var context = $"[{string.Join("|", values.Select(v => $"'{v}'"))}]";
            Assert.That(codec.Errors, Is.Empty, $"{context}\n{string.Join("\n", codec.Errors)}");

            var members = codec.MemberNames;
            var authored = values.Select((v, i) => (Text: v, Member: members[i])).ToList();
            var spellings = authored.Concat(members.Select(m => (Text: m, Member: m))).ToList();
            var trim = !values.Any(v => v.Length > 0 && (char.IsWhiteSpace(v[0]) || char.IsWhiteSpace(v[^1])));

            string? Resolve(string text)
            {
                var exact = authored.FirstOrDefault(a => a.Text == text).Member ?? members.FirstOrDefault(m => m == text);
                if (exact is not null)
                    return exact;
                var candidates = spellings.Where(s => string.Equals(s.Text, text, StringComparison.OrdinalIgnoreCase)).Select(s => s.Member).Distinct().ToList();
                return candidates.Count == 1 ? candidates[0] : null;
            }

            string? Oracle(string text)
            {
                var resolved = Resolve(text);
                var trimmed = text.Trim();
                if (resolved is null && trim && trimmed.Length != text.Length && trimmed.Length > 0)
                    resolved = Resolve(trimmed);
                return resolved;
            }

            var inputs = spellings.Select(s => s.Text)
                .Concat(spellings.Select(s => new string(s.Text.Select(c => random.Next(2) == 0 ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c)).ToArray())))
                .Concat(spellings.Select(s => " " + s.Text + "\t"))
                .Concat(Enumerable.Range(0, 20).Select(_ => string.Concat(Enumerable.Range(0, random.Next(0, 4)).Select(_ => alphabet[random.Next(alphabet.Length)]))));
            foreach (var input in inputs)
                Assert.That(codec.Parse(input), Is.EqualTo(Oracle(input)), $"input '{input}' in {context}");
        }
    }

    [TestCase(20)]
    [TestCase(100)]
    [TestCase(500)]
    [TestCase(2000)]
    public void Large_enums_round_trip_with_bounded_method_sizes(int size)
    {
        var values = Enumerable.Range(0, size).Select(i => $"status-{i:D4}-{(i % 7 == 0 ? "on-hold" : "ok")}").ToArray();

        AssertRoundTripsWithBoundedMethods(values);
    }

    [TestCase(300)]
    [TestCase(1500)]
    public void Enums_whose_values_all_have_the_same_length_round_trip_with_bounded_method_sizes(int size)
    {
        // Pathological: one length bucket, shared prefixes, and case-insensitive candidates that
        // all have the same length.
        var values = Enumerable.Range(0, size).Select(i => $"value-{i:D5}").ToArray();

        AssertRoundTripsWithBoundedMethods(values);
    }

    [Test]
    public void Large_same_length_non_ascii_enums_round_trip_with_bounded_method_sizes()
    {
        var values = Enumerable.Range(0, 300).Select(i => $"é-{i:D4}").ToArray();

        AssertRoundTripsWithBoundedMethods(values);
    }

    private static void AssertRoundTripsWithBoundedMethods(string[] values)
    {
        var codec = GeneratedEnumCodec.Create(values);
        Assert.That(codec.Errors, Is.Empty);


        Assert.Multiple(() =>
        {
            for (var i = 0; i < values.Length; i += Math.Max(1, values.Length / 97))
            {
                var member = codec.MemberNames[i];
                Assert.That(codec.Parse(values[i]), Is.EqualTo(member), values[i]);
                Assert.That(codec.Parse(values[i].ToUpperInvariant()), Is.EqualTo(member), "ignoring case");
                Assert.That(codec.Parse(member), Is.EqualTo(member), "C# name");
                Assert.That(codec.Parse(member.ToLowerInvariant()), Is.EqualTo(member), "C# name ignoring case");
                Assert.That(codec.Format(member), Is.EqualTo(values[i]));
                Assert.That(codec.Parse(values[i] + "x"), Is.Null);
                Assert.That(codec.Parse(values[i][..^1] + "#"), Is.Null, "near miss");
            }
        });

        // The JIT does not optimize very large methods ("MinOpts"); every codec method stays small.
        var sizes = codec.CodecMethodSizes();
        var largest = sizes.MaxBy(s => s.ILSize);
        TestContext.Out.WriteLine($"{values.Length} values: {sizes.Count} codec methods, largest {largest.Name} = {largest.ILSize} bytes of IL, source {codec.Source.Length:N0} chars");
        Assert.That(largest.ILSize, Is.LessThan(8 * 1024), largest.Name);
    }

    [Test]
    public void OrdinalIgnoreCase_never_equates_a_non_ascii_character_with_an_ascii_one()
    {
        // The codecs rely on this runtime property: for a text length whose spellings are all ASCII,
        // text with non-ASCII characters is rejected before comparing ignoring case.
        var equal = new List<string>();
        for (var c = 0x80; c <= 0xFFFF; c++)
        {
            if (c is >= 0xD800 and <= 0xDFFF)
                continue;
            for (var a = 0x20; a < 0x7F; a++)
            {
                if (string.Equals(((char)c).ToString(), ((char)a).ToString(), StringComparison.OrdinalIgnoreCase))
                    equal.Add($"U+{c:X4} ~ U+{a:X4}");
            }
        }

        Assert.That(equal, Is.Empty);
    }

    [Test]
    public void Generated_codecs_are_deterministic()
    {
        string[] values = ["in-transit", "delivered", "Active", "ACTIVE", "café", "1", "", "on_hold", "onHold"];

        var first = GeneratedEnumCodec.Create(values).Source;
        var second = GeneratedEnumCodec.Create(values).Source;

        Assert.That(second, Is.EqualTo(first));
    }

    [Test]
    public void A_schema_named_like_the_codec_container_is_reported()
    {
        var contract = """
            {"openapi":"3.1.0","info":{"title":"t","version":"1"},"paths":{},
             "components":{"schemas":{
               "E":{"type":"string","enum":["a"]},
               "MinimalOpenApiEnumCodecs":{"type":"object","properties":{"x":{"type":"string"}}}}}}
            """;

        var codec = GeneratedEnumCodec.CreateFromContract(contract, "E");

        Assert.That(codec.GeneratorDiagnostics.Select(d => d.Id), Does.Contain("MOA014"));
        Assert.That(codec.GeneratorDiagnostics.Single(d => d.Id == "MOA014").GetMessage(), Does.Contain("MinimalOpenApiEnumCodecs"));
    }

    [Test]
    public void Codec_names_do_not_collide_with_schema_types_or_consumer_types()
    {
        // A schema named like a codec class, an enum named "Codec", and consumer types named like the
        // generated infrastructure in another namespace: generated code uses qualified names only.
        var contract = """
            {"openapi":"3.1.0","info":{"title":"t","version":"1"},"paths":{},
             "components":{"schemas":{
               "E":{"type":"string","enum":["a"]},
               "ECodec":{"type":"object","properties":{"e":{"$ref":"#/components/schemas/E"}}},
               "Codec":{"type":"string","enum":["b"]}}}}
            """;
        var consumer = """
            namespace TestProject.Openapi
            {
                public static class MinimalOpenApiEnumCodecs { }
            }
            """;

        var codec = GeneratedEnumCodec.CreateFromContract(contract, "E", consumer);

        Assert.That(codec.Errors, Is.Empty, string.Join("\n", codec.Errors));
        Assert.That(codec.Parse("a"), Is.EqualTo("A"));
        Assert.That(codec.CodecType!.DeclaringType!.Assembly.GetType("TestProject.Openapi.Contracts.MinimalOpenApiEnumCodecs+CodecCodec"), Is.Not.Null);
    }

    [Test]
    public void Inline_and_array_item_enums_get_codecs()
    {
        var contract = """
            {"openapi":"3.1.0","info":{"title":"t","version":"1"},"paths":{},
             "components":{"schemas":{
               "E":{"type":"string","enum":["a"]},
               "Holder":{"type":"object","properties":{
                 "region":{"type":"string","enum":["eu","us-east"]},
                 "tags":{"type":"array","items":{"type":"string","enum":["x-1","y-2"]}}}}}}}
            """;

        var codec = GeneratedEnumCodec.CreateFromContract(contract, "E");

        Assert.That(codec.Errors, Is.Empty);
        var assembly = codec.CodecType!.Assembly;
        Assert.That(assembly.GetType("TestProject.Openapi.Contracts.MinimalOpenApiEnumCodecs+HolderRegionCodec"), Is.Not.Null);
        Assert.That(assembly.GetType("TestProject.Openapi.Contracts.MinimalOpenApiEnumCodecs+HolderTagsItemCodec"), Is.Not.Null);
    }

    private static readonly object[] WarningFreeContracts =
    [
        new object[] { new[] { "Active", "ACTIVE" } },
        new object[] { new[] { "1", "2" } },
        new object[] { new[] { "" } },
        new object[] { new[] { "café" } },
        new object[] { new[] { " a", "a" } },
        new object[] { Enumerable.Range(0, 300).Select(i => $"value-{i:D5}").ToArray() },
    ];

    [TestCaseSource(nameof(WarningFreeContracts))]
    public void Generated_codecs_compile_without_warnings(string[] values)
    {
        // Consumers may build with warnings as errors.
        var codec = GeneratedEnumCodec.Create(values);

        Assert.That(codec.Errors, Is.Empty);
        Assert.That(GeneratedEnumCodec.LastWarnings!.Where(w => w.Location.SourceTree?.FilePath.EndsWith("Dtos.g.cs", StringComparison.Ordinal) == true), Is.Empty);
    }

    [Test]
    public void Codecs_are_editor_hidden_infrastructure()
    {
        var codec = GeneratedEnumCodec.Create(["a"]);

        var container = codec.CodecType!.DeclaringType!;
        Assert.That(container.IsPublic && container.IsAbstract && container.IsSealed, Is.True, "public static class");
        Assert.That(container.GetCustomAttribute<System.ComponentModel.EditorBrowsableAttribute>()?.State, Is.EqualTo(System.ComponentModel.EditorBrowsableState.Never));
        Assert.That(codec.CodecType.GetCustomAttribute<System.ComponentModel.EditorBrowsableAttribute>()?.State, Is.EqualTo(System.ComponentModel.EditorBrowsableState.Never));
        Assert.That(codec.CodecType.GetConstructors(), Is.Empty, "no public constructor");
    }
}