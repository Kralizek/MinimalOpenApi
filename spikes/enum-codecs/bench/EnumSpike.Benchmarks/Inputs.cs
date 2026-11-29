using BenchmarkDotNet.Attributes;
using MinimalOpenAPI.Experimental;

namespace EnumSpike.Benchmarks;

/// <summary>
/// Input sets per category. Baseline and generated enums share member names and values; their
/// *accepted* spellings differ, so categories are labelled by spelling, not by outcome:
///   Authored   - exact schema values (generated: success; Enum.TryParse: success only if value == CLR name)
///   ClrName    - exact CLR member names (both succeed: the equivalent-workload comparison)
///   IgnoreCase - upper-cased schema values (generated: success via the case-insensitive branch)
///   Invalid    - near-miss strings (all reject)
///   Ordinal    - numeric ordinals (Enum.TryParse: accepts; generated: rejects)
///   Mixed      - random mix of the above, to defeat branch prediction
/// </summary>
public abstract class CodecInputs<TB, TG, TGC>
    where TB : struct, Enum
    where TG : struct, Enum
    where TGC : IEnumCodec<TG>
{
    public const int InputCount = 64;

    [Params("Authored", "ClrName", "IgnoreCase", "Invalid", "Ordinal", "Mixed")]
    public string Category { get; set; } = "Authored";

    protected string[] Inputs = [];

    [GlobalSetup]
    public void Setup() => Inputs = InputSets.For<TG, TGC>(Category);

    protected static bool Via<TE, TC>(string s, out TE value)
        where TE : struct, Enum
        where TC : IEnumCodec<TE>
        => TC.TryParse(s.AsSpan(), out value);
}

public abstract class FormatInputs<TB, TG, TS>
    where TB : struct, Enum
    where TG : struct, Enum
    where TS : struct, Enum
{
    public const int InputCount = 64;
    protected TB[] BaselineValues = [];
    protected TG[] GenericValues = [];
    protected TS[] SpecializedValues = [];

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(42);
        var count = Enum.GetValues<TG>().Length;
        var ordinals = Enumerable.Range(0, InputCount).Select(_ => random.Next(count)).ToArray();
        BaselineValues = ordinals.Select(i => (TB)Enum.ToObject(typeof(TB), i)).ToArray();
        GenericValues = ordinals.Select(i => (TG)Enum.ToObject(typeof(TG), i)).ToArray();
        SpecializedValues = ordinals.Select(i => (TS)Enum.ToObject(typeof(TS), i)).ToArray();
    }

    protected static string? FormatVia<TE, TC>(TE value)
        where TE : struct, Enum
        where TC : IEnumCodec<TE>
        => TC.Format(value);
}

public static class InputSets
{
    public static string[] Spellings<TG, TGC>(string category)
        where TG : struct, Enum
        where TGC : IEnumCodec<TG>
    {
        var members = Enum.GetValues<TG>();
        return category switch
        {
            "Authored" => members.Select(m => TGC.Format(m)!).ToArray(),
            "ClrName" => Enum.GetNames<TG>(),
            "IgnoreCase" => members.Select(m => TGC.Format(m)!.ToUpperInvariant()).ToArray(),
            "Invalid" => members.Select(m => TGC.Format(m)! + "-x").ToArray(),
            "Ordinal" => Enumerable.Range(0, members.Length).Select(i => i.ToString()).ToArray(),
            _ => throw new ArgumentOutOfRangeException(nameof(category)),
        };
    }

    public static string[] For<TG, TGC>(string category)
        where TG : struct, Enum
        where TGC : IEnumCodec<TG>
    {
        var random = new Random(42);
        string[] categories = ["Authored", "ClrName", "IgnoreCase", "Invalid", "Ordinal"];
        return Enumerable.Range(0, CodecInputs<TG, TG, TGC>.InputCount).Select(_ =>
        {
            var set = Spellings<TG, TGC>(category == "Mixed" ? categories[random.Next(categories.Length)] : category);
            return set[random.Next(set.Length)];
        }).ToArray();
    }
}
