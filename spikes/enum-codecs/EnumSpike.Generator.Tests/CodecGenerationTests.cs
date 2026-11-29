using System.Reflection;

namespace EnumSpike.Generator.Tests;

/// <summary>
/// Generator-level evidence for the codec design (#141 §4): precedence, shadowing, ambiguity,
/// identifier collisions, escaping, and a randomized cross-check of generation-time ambiguity
/// analysis against runtime <see cref="StringComparison.OrdinalIgnoreCase"/>.
/// </summary>
[TestFixture]
public class CodecGenerationTests
{
    private static readonly string[] Modes = ["Generic", "Specialized"];

    private static readonly object[] Collisions =
    [
        new object[] { new[] { "a", "A" } },
        new object[] { new[] { "on-hold", "on_hold", "onHold" } },
        new object[] { new[] { "", "Empty" } },
        new object[] { new[] { "1st", "Value1st" } },
        new object[] { new[] { "x.y", "x y", "XY" } },
    ];

    [TestCaseSource(nameof(Collisions))]
    public void Baseline_identifier_collisions_do_not_compile(string[] values)
    {
        var generated = GeneratedEnum.Create(values, mode: null);
        Assert.That(generated.Errors.Select(e => e.Id), Does.Contain("CS0102"),
            "on master these contracts already fail to compile, so suffixing colliding members renames nothing that compiles today");
    }

    [Test]
    public void Collisions_get_suffixes_and_authored_values_take_precedence([ValueSource(nameof(Modes))] string mode)
    {
        var e = GeneratedEnum.Create(["a", "A"], mode);
        Assert.That(e.Errors, Is.Empty, e.Source);
        Assert.That(e.MemberNames, Is.EqualTo(new[] { "A", "A2" }));
        Assert.Multiple(() =>
        {
            Assert.That(e.Parse("a"), Is.EqualTo("A"));
            Assert.That(e.Parse("A"), Is.EqualTo("A2"), "the authored value \"A\" wins over member A's CLR name");
            Assert.That(e.Parse("A2"), Is.EqualTo("A2"));
            Assert.That(e.Parse("a2"), Is.EqualTo("A2"));
            Assert.That(e.Format("A"), Is.EqualTo("a"));
            Assert.That(e.Format("A2"), Is.EqualTo("A"));
        });

        var hold = GeneratedEnum.Create(["on-hold", "on_hold", "onHold"], mode);
        Assert.That(hold.MemberNames, Is.EqualTo(new[] { "OnHold", "OnHold2", "OnHold3" }));
        Assert.Multiple(() =>
        {
            Assert.That(hold.Parse("on_hold"), Is.EqualTo("OnHold2"));
            Assert.That(hold.Parse("onHold"), Is.EqualTo("OnHold3"));
            Assert.That(hold.Parse("OnHold"), Is.EqualTo("OnHold"), "exact CLR name");
            Assert.That(hold.Parse("ON-HOLD"), Is.EqualTo("OnHold"), "unambiguous case-insensitive");
            Assert.That(hold.Parse("onhold"), Is.Null, "matches CLR OnHold and authored onHold ignoring case: ambiguous");
        });
    }

    [Test]
    public void Precedence_and_ambiguity([ValueSource(nameof(Modes))] string mode)
    {
        var shadow = GeneratedEnum.Create(["Active", "ACTIVE"], mode);
        Assert.Multiple(() =>
        {
            Assert.That(shadow.Parse("Active"), Is.EqualTo("Active"));
            Assert.That(shadow.Parse("ACTIVE"), Is.EqualTo("ACTIVE"));
            Assert.That(shadow.Parse("active"), Is.Null, "differs only by case from two members");
        });

        var overlap = GeneratedEnum.Create(["in-transit", "intransit"], mode);
        Assert.Multiple(() =>
        {
            Assert.That(overlap.Parse("InTransit"), Is.EqualTo("InTransit"));
            Assert.That(overlap.Parse("Intransit"), Is.EqualTo("Intransit"));
            Assert.That(overlap.Parse("INTRANSIT"), Is.Null, "ignoring case it is both an authored value and another member's CLR name");
            Assert.That(overlap.Parse("IN-TRANSIT"), Is.EqualTo("InTransit"));
        });

        var numeric = GeneratedEnum.Create(["1", "2", "10"], mode);
        Assert.Multiple(() =>
        {
            Assert.That(numeric.Parse("1"), Is.EqualTo("Value1"), "authored numeric string, not ordinal 1");
            Assert.That(numeric.Parse("0"), Is.Null, "ordinals are rejected");
            Assert.That(numeric.Parse("3"), Is.Null);
            Assert.That(numeric.Parse("01"), Is.Null);
            Assert.That(numeric.Parse("value10"), Is.EqualTo("Value10"));
        });

        var single = GeneratedEnum.Create(["delivered"], mode);
        Assert.Multiple(() =>
        {
            foreach (var rejected in new[] { " delivered", "delivered ", "Delivered,Delivered", "0", "-0", "+0", "0x0", "", null })
                Assert.That(single.Parse(rejected), Is.Null, $"'{rejected}'");
            Assert.That(single.FormatUndefined(42), Is.Null, "undefined values have no wire representation");
        });
    }

    [Test]
    public void Escaped_and_unicode_values_round_trip([ValueSource(nameof(Modes))] string mode)
    {
        string[] values = ["quote\"d", "back\\slash", "tab\tx", "new\nline", "emoji-😀", "nul\0x", "ΣΊΣΥΦΟΣ", "", "café"];
        var e = GeneratedEnum.Create(values, mode);
        Assert.That(e.Errors, Is.Empty, string.Join("\n", e.Errors));
        Assert.Multiple(() =>
        {
            foreach (var value in values)
            {
                var member = e.Parse(value);
                Assert.That(member, Is.Not.Null, $"authored '{value}'");
                Assert.That(e.Format(member!), Is.EqualTo(value));
            }

            Assert.That(e.Parse("σίσυφος"), Is.EqualTo("ΣΊΣΥΦΟΣ"), "OrdinalIgnoreCase folds final sigma");
            Assert.That(e.Parse("CAFÉ"), Is.EqualTo("Café"));
        });
    }

    [Test]
    public void Randomized_precedence_matches_runtime_ordinal_ignore_case([ValueSource(nameof(Modes))] string mode, [Values(1, 2, 3)] int seed)
    {
        var random = new Random(seed);
        string[] alphabet = ["a", "A", "b", "B", "-", "_", " ", "1", "é", "É", "ß", "ı", "I", "k", "K", "K"];
        for (var round = 0; round < 12; round++)
        {
            var values = Enumerable.Range(0, random.Next(2, 7))
                .Select(_ => string.Concat(Enumerable.Range(0, random.Next(0, 4)).Select(_ => alphabet[random.Next(alphabet.Length)])))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            var e = GeneratedEnum.Create(values, mode);
            Assert.That(e.Errors, Is.Empty, $"[{string.Join("|", values)}]\n{string.Join("\n", e.Errors)}");

            var members = e.MemberNames;
            var authored = values.Select((v, i) => (Text: v, Member: members[i])).ToList();
            var spellings = authored.Concat(members.Select(m => (Text: m, Member: m))).ToList();
            string? Exact(string text)
                => authored.FirstOrDefault(a => a.Text == text).Member ?? members.FirstOrDefault(m => m == text);

            foreach (var (text, member) in authored)
                Assert.That(e.Parse(text), Is.EqualTo(member), $"authored '{text}' in [{string.Join("|", values)}]");

            foreach (var (text, _) in spellings)
            {
                var variant = new string(text.Select(c => random.Next(2) == 0 ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c)).ToArray());
                var expected = Exact(variant);
                if (expected is null)
                {
                    var candidates = spellings.Where(s => string.Equals(s.Text, variant, StringComparison.OrdinalIgnoreCase)).Select(s => s.Member).Distinct().ToList();
                    expected = candidates.Count == 1 ? candidates[0] : null;
                }

                Assert.That(e.Parse(variant), Is.EqualTo(expected), $"variant '{variant}' of '{text}' in [{string.Join("|", values)}]");
            }
        }
    }

    [Test]
    public void Member_name_normalization_is_not_idempotent_so_cross_member_shadowing_exists()
    {
        // N(N(x)) != N(x) for some inputs, so an authored value can equal ANOTHER member's CLR name in
        // an enum that compiles on master. Contract precedence then changes which member that
        // spelling selects.
        var type = typeof(MinimalOpenAPI.Generator.MinimalOpenApiGenerator).Assembly.GetType("MinimalOpenAPI.Generator.CodeGen.TypeMapper")!;
        var normalize = type.GetMethod("ToEnumMemberName", BindingFlags.Public | BindingFlags.Static)!.CreateDelegate<Func<string, string>>();
        var random = new Random(7);
        const string alphabet = "aAzZ09-_ .éÉßıİǅK+/";
        var failures = new List<string>();
        for (var i = 0; i < 50_000; i++)
        {
            var x = new string(Enumerable.Range(0, random.Next(0, 8)).Select(_ => alphabet[random.Next(alphabet.Length)]).ToArray());
            var once = normalize(x);
            if (once != normalize(once)) failures.Add($"'{x}' -> '{once}' -> '{normalize(once)}'");
        }

        TestContext.Out.WriteLine($"non-idempotent normalizations: {failures.Count} / 50000 (e.g. {string.Join("; ", failures.Take(5))})");
        Assert.That(failures, Is.Not.Empty);

        // Concrete case: values ["+z", "z"] generate members `z` and `Z` and compile on master.
        var baseline = GeneratedEnum.Create(["+z", "z"], mode: null);
        Assert.That(baseline.Errors, Is.Empty);
        Assert.That(baseline.MemberNames, Is.EqualTo(new[] { "z", "Z" }));
        Assert.That(Enum.Parse(baseline.EnumType!, "z").ToString(), Is.EqualTo("z"), "master binds \"z\" (exact member name) to member z");
        foreach (var mode in Modes)
        {
            var e = GeneratedEnum.Create(["+z", "z"], mode);
            Assert.That(e.Parse("z"), Is.EqualTo("Z"), "contract precedence: authored \"z\" belongs to member Z");
            Assert.That(e.Parse("+z"), Is.EqualTo("z"));
            Assert.That(e.Parse("Z"), Is.EqualTo("Z"));
        }
    }

    [TestCase(20)]
    [TestCase(100)]
    [TestCase(500)]
    public void Large_enums_compile_and_round_trip(int size)
    {
        var values = Enumerable.Range(0, size).Select(i => $"status-{i:D3}-{(i % 7 == 0 ? "on-hold" : "ok")}").ToArray();
        foreach (var mode in Modes)
        {
            var e = GeneratedEnum.Create(values, mode);
            Assert.That(e.Errors, Is.Empty);
            Assert.That(e.Parse(values[^1]), Is.EqualTo(e.MemberNames[^1]));
            Assert.That(e.Parse(values[^1].ToUpperInvariant()), Is.EqualTo(e.MemberNames[^1]));
            TestContext.Out.WriteLine($"{size} members, {mode}: generated Dtos source {e.Source.Length:N0} chars");
        }

        var baseline = GeneratedEnum.Create(values, null);
        TestContext.Out.WriteLine($"{size} members, Baseline: generated Dtos source {baseline.Source.Length:N0} chars");
    }
}
