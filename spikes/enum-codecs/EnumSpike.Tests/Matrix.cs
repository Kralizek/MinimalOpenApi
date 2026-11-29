using System.Collections;
using System.Text;
using System.Text.Json;

namespace EnumSpike.Tests;

/// <summary>Collects observed outcomes and writes them as TSV under spikes/enum-codecs/results.</summary>
public sealed class Matrix
{
    private readonly List<string[]> _rows = [];

    public void Add(string area, string location, string strategy, string input, string outcome)
        => _rows.Add([area, location, strategy, input, outcome]);

    public string Record(string area, string location, string strategy, string input, Func<object?> action)
    {
        string outcome;
        try
        {
            outcome = "OK " + Describe(action());
        }
        catch (Exception e)
        {
            outcome = "ERR " + e.GetType().Name;
        }

        Add(area, location, strategy, input, outcome);
        return outcome;
    }

    public void Write(string name)
    {
        var dir = ResultsDirectory();
        Directory.CreateDirectory(dir);
        var tfm = Environment.Version.Major >= 11 ? "net11.0" : "net10.0";
        var path = Path.Combine(dir, $"{name}-{Mode.Name}-{tfm}.tsv");
        var sb = new StringBuilder();
        sb.AppendLine($"# mode={Mode.Name} runtime={Mode.Framework} System.Text.Json={Mode.StjVersion}");
        sb.AppendLine("area\tlocation\tstrategy\tinput\toutcome");
        foreach (var row in _rows)
            sb.AppendLine(string.Join('\t', row.Select(Clean)));
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        TestContext.Out.WriteLine($"wrote {_rows.Count} rows to {path}");
    }

    public static string ResultsDirectory()
    {
        var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "contracts")))
            dir = dir.Parent;
        return Path.Combine(dir?.FullName ?? ".", "results");
    }

    /// <summary>Shows a bound/deserialized value by CLR member name, independent of serialization mode.</summary>
    public static string Describe(object? value) => value switch
    {
        null => "null",
        string s => JsonSerializer.Serialize(s),
        Enum e => e.ToString(),
        System.Runtime.CompilerServices.IUnion u => $"{u.Value?.GetType().Name}:{Describe(u.Value)}",
        IDictionary d => "{" + string.Join(",", d.Keys.Cast<object>().Select(k => Describe(k) + "=" + Describe(d[k]))) + "}",
        IEnumerable items => "[" + string.Join(",", items.Cast<object?>().Select(Describe)) + "]",
        _ when value.GetType().IsPrimitive => value.ToString()!,
        _ => value.ToString()!,
    };

    private static string Clean(string value) => value.Replace("\t", "\\t").Replace("\r", "\\r").Replace("\n", "\\n");
}
