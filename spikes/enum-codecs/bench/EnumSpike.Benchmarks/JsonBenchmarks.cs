using System.Buffers;
using System.Text;
using System.Text.Json;
using BenchmarkDotNet.Attributes;
using MinimalOpenAPI.Experimental;
using B = Bench.Baseline.Enums.Contracts;
using G = Bench.Generic.Enums.Contracts;
using S = Bench.Specialized.Enums.Contracts;

namespace EnumSpike.Benchmarks;

public static class Json
{
    /// <summary>Reused, pre-warmed options (web defaults, reflection resolver) — steady state.</summary>
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}

/// <summary>
/// Single enum values (#141 §9.2). Each variant reads its own canonical spelling (baseline: CLR names,
/// generated: authored values), i.e. what it writes; "ClrAlias" measures the compatibility path.
/// </summary>
[BenchmarkCategory("Json.Enum")]
[GenericTypeArguments(typeof(B.Size3), typeof(G.Size3), typeof(S.Size3))]
[GenericTypeArguments(typeof(B.Size20), typeof(G.Size20), typeof(S.Size20))]
[GenericTypeArguments(typeof(B.Size100), typeof(G.Size100), typeof(S.Size100))]
[GenericTypeArguments(typeof(B.Size500), typeof(G.Size500), typeof(S.Size500))]
public class JsonEnum<TB, TG, TS>
    where TB : struct, Enum
    where TG : struct, Enum
    where TS : struct, Enum
{
    private const int N = 64;
    private byte[][] _clr = [], _authored = [], _baseline = [], _mixed = [];
    private TB[] _b = [];
    private TG[] _g = [];
    private TS[] _s = [];
    private readonly ArrayBufferWriter<byte> _buffer = new(1024);
    private Utf8JsonWriter _writer = null!;

    [GlobalSetup]
    public void Setup()
    {
        // Same spellings as InputSets: CLR names, and authored values as the generated converter writes them.
        var names = Enum.GetValues<TG>();
        var pick = new Random(42);
        var indexes = Enumerable.Range(0, N).Select(_ => pick.Next(names.Length)).ToArray();
        _clr = indexes.Select(i => Encoding.UTF8.GetBytes(JsonSerializer.Serialize(names[i].ToString()))).ToArray();
        _authored = indexes.Select(i => JsonSerializer.SerializeToUtf8Bytes(names[i], Json.Options)).ToArray();
        // Baseline canonical = what the baseline writes (CLR names, or authored values for union-read enums such as Size3).
        _baseline = indexes.Select(i => JsonSerializer.SerializeToUtf8Bytes((TB)Enum.ToObject(typeof(TB), i), Json.Options)).ToArray();
        _mixed = indexes.Select((i, k) => (k % 4) switch
        {
            0 => _clr[k],
            1 => _authored[k],
            2 => Encoding.UTF8.GetBytes(JsonSerializer.Serialize(names[i].ToString() + "-x")),
            _ => Encoding.UTF8.GetBytes(i.ToString()),
        }).ToArray();
        var random = new Random(1);
        var count = Enum.GetValues<TG>().Length;
        var ordinals = Enumerable.Range(0, N).Select(_ => random.Next(count)).ToArray();
        _b = ordinals.Select(i => (TB)Enum.ToObject(typeof(TB), i)).ToArray();
        _g = ordinals.Select(i => (TG)Enum.ToObject(typeof(TG), i)).ToArray();
        _s = ordinals.Select(i => (TS)Enum.ToObject(typeof(TS), i)).ToArray();
        _writer = new Utf8JsonWriter(_buffer);
        Read_Baseline(); Read_Generic(); Read_Specialized(); Write_Baseline(); Write_Generic(); Write_Specialized();
    }

    [Benchmark(Baseline = true, OperationsPerInvoke = N)]
    public int Read_Baseline() { var n = 0; foreach (var t in _baseline) n += Convert.ToInt32(JsonSerializer.Deserialize<TB>(t, Json.Options)); return n; }

    [Benchmark(OperationsPerInvoke = N)]
    public int Read_Generic() { var n = 0; foreach (var t in _authored) n += Convert.ToInt32(JsonSerializer.Deserialize<TG>(t, Json.Options)); return n; }

    [Benchmark(OperationsPerInvoke = N)]
    public int Read_Specialized() { var n = 0; foreach (var t in _authored) n += Convert.ToInt32(JsonSerializer.Deserialize<TS>(t, Json.Options)); return n; }

    [Benchmark(OperationsPerInvoke = N)]
    public int Read_Specialized_ClrAlias() { var n = 0; foreach (var t in _clr) n += Convert.ToInt32(JsonSerializer.Deserialize<TS>(t, Json.Options)); return n; }

    /// <summary>Mixed valid/invalid/ordinal spellings; failures throw JsonException (exception cost included).</summary>
    [Benchmark(OperationsPerInvoke = N)]
    public int Read_Baseline_MixedWithFailures() { var n = 0; foreach (var t in _mixed) { try { n += Convert.ToInt32(JsonSerializer.Deserialize<TB>(t, Json.Options)); } catch (JsonException) { n--; } } return n; }

    [Benchmark(OperationsPerInvoke = N)]
    public int Read_Specialized_MixedWithFailures() { var n = 0; foreach (var t in _mixed) { try { n += Convert.ToInt32(JsonSerializer.Deserialize<TS>(t, Json.Options)); } catch (JsonException) { n--; } } return n; }

    [Benchmark(OperationsPerInvoke = N)]
    public long Write_Baseline() { _writer.WriteStartArray(); foreach (var v in _b) JsonSerializer.Serialize(_writer, v, Json.Options); _writer.WriteEndArray(); return Flush(); }

    [Benchmark(OperationsPerInvoke = N)]
    public long Write_Generic() { _writer.WriteStartArray(); foreach (var v in _g) JsonSerializer.Serialize(_writer, v, Json.Options); _writer.WriteEndArray(); return Flush(); }

    [Benchmark(OperationsPerInvoke = N)]
    public long Write_Specialized() { _writer.WriteStartArray(); foreach (var v in _s) JsonSerializer.Serialize(_writer, v, Json.Options); _writer.WriteEndArray(); return Flush(); }

    private long Flush()
    {
        _writer.Flush();
        var written = _buffer.WrittenCount;
        _buffer.ResetWrittenCount();
        _writer.Reset(_buffer);
        return written;
    }
}

/// <summary>DTOs, arrays, dictionaries and unions (#141 §9.2). Canonical JSON per variant.</summary>
[BenchmarkCategory("Json.Shapes")]
public class JsonShapes
{
    private byte[] _orderB = [], _orderG = [], _orderS = [];
    private byte[] _unionStringB = [], _unionStringS = [], _unionDog = [];
    private byte[] _arrayB = [], _arrayS = [];
    private B.Order _b = null!;
    private G.Order _g = null!;
    private S.Order _s = null!;
    private Dictionary<B.Size20, int> _keysB = [];
    private Dictionary<S.Size20, int> _keysS = [];
    private readonly ArrayBufferWriter<byte> _buffer = new(64 * 1024);
    private Utf8JsonWriter _writer = null!;

    private static T Order<T, TE3, TE20, TE100, TE500>(Func<TE3, TE20, TE100, TE500, TE20, TE100[], Dictionary<string, TE20>, T> create, int seed)
        where TE3 : struct, Enum where TE20 : struct, Enum where TE100 : struct, Enum where TE500 : struct, Enum
    {
        var r = new Random(seed);
        TE E<TE>(int max) where TE : struct, Enum => (TE)Enum.ToObject(typeof(TE), r.Next(max));
        var list = Enumerable.Range(0, 16).Select(_ => E<TE100>(100)).ToArray();
        var map = Enumerable.Range(0, 8).ToDictionary(i => "k" + i, _ => E<TE20>(20));
        return create(E<TE3>(3), E<TE20>(20), E<TE100>(100), E<TE500>(500), E<TE20>(20), list, map);
    }

    [GlobalSetup]
    public void Setup()
    {
        _b = Order<B.Order, B.Size3, B.Size20, B.Size100, B.Size500>((a, b, c, d, e, l, m) => new B.Order { A = a, B = b, C = c, D = d, E = e, List = l, Map = m, Union = new B.StatusOrPet(a) }, 3);
        _g = Order<G.Order, G.Size3, G.Size20, G.Size100, G.Size500>((a, b, c, d, e, l, m) => new G.Order { A = a, B = b, C = c, D = d, E = e, List = l, Map = m, Union = new G.StatusOrPet(a) }, 3);
        _s = Order<S.Order, S.Size3, S.Size20, S.Size100, S.Size500>((a, b, c, d, e, l, m) => new S.Order { A = a, B = b, C = c, D = d, E = e, List = l, Map = m, Union = new S.StatusOrPet(a) }, 3);
        _orderB = JsonSerializer.SerializeToUtf8Bytes(_b, Json.Options);
        _orderG = JsonSerializer.SerializeToUtf8Bytes(_g, Json.Options);
        _orderS = JsonSerializer.SerializeToUtf8Bytes(_s, Json.Options);
        _unionStringB = JsonSerializer.SerializeToUtf8Bytes(new B.StatusOrPet(default(B.Size3)), Json.Options);
        _unionStringS = JsonSerializer.SerializeToUtf8Bytes(new S.StatusOrPet(default(S.Size3)), Json.Options);
        _unionDog = Encoding.UTF8.GetBytes("{\"name\":\"rex\",\"breed\":\"lab\"}");
        _arrayB = JsonSerializer.SerializeToUtf8Bytes(_b.List, Json.Options);
        _arrayS = JsonSerializer.SerializeToUtf8Bytes(_s.List, Json.Options);
        _keysB = Enum.GetValues<B.Size20>().ToDictionary(v => v, v => (int)v);
        _keysS = Enum.GetValues<S.Size20>().ToDictionary(v => v, v => (int)v);
        _writer = new Utf8JsonWriter(_buffer);
    }

    [Benchmark(Baseline = true)] public object? Order_Read_Baseline() => JsonSerializer.Deserialize<B.Order>(_orderB, Json.Options);
    [Benchmark] public object? Order_Read_Generic() => JsonSerializer.Deserialize<G.Order>(_orderG, Json.Options);
    [Benchmark] public object? Order_Read_Specialized() => JsonSerializer.Deserialize<S.Order>(_orderS, Json.Options);
    [Benchmark] public long Order_Write_Baseline() { JsonSerializer.Serialize(_writer, _b, Json.Options); return Flush(); }
    [Benchmark] public long Order_Write_Generic() { JsonSerializer.Serialize(_writer, _g, Json.Options); return Flush(); }
    [Benchmark] public long Order_Write_Specialized() { JsonSerializer.Serialize(_writer, _s, Json.Options); return Flush(); }

    [Benchmark] public object? Array16_Read_Baseline() => JsonSerializer.Deserialize<B.Size100[]>(_arrayB, Json.Options);
    [Benchmark] public object? Array16_Read_Specialized() => JsonSerializer.Deserialize<S.Size100[]>(_arrayS, Json.Options);
    [Benchmark] public long DictionaryKeys20_Write_Baseline() { JsonSerializer.Serialize(_writer, _keysB, Json.Options); return Flush(); }
    [Benchmark] public long DictionaryKeys20_Write_Specialized() { JsonSerializer.Serialize(_writer, _keysS, Json.Options); return Flush(); }

    /// <summary>Native structural classifier vs composed classifier (native structural over shadow options).</summary>
    [Benchmark] public object Union_ReadEnumCase_Baseline() => JsonSerializer.Deserialize<B.StatusOrPet>(_unionStringB, Json.Options);
    [Benchmark] public object Union_ReadEnumCase_Specialized() => JsonSerializer.Deserialize<S.StatusOrPet>(_unionStringS, Json.Options);
    [Benchmark] public object Union_ReadObjectCase_Baseline() => JsonSerializer.Deserialize<B.StatusOrPet>(_unionDog, Json.Options);
    [Benchmark] public object Union_ReadObjectCase_Specialized() => JsonSerializer.Deserialize<S.StatusOrPet>(_unionDog, Json.Options);
    /// <summary>Native default token classification vs generated token classifier.</summary>
    [Benchmark] public object TokenUnion_ReadEnumCase_Baseline() => JsonSerializer.Deserialize<B.StatusOrDog>(_unionStringB, Json.Options);
    [Benchmark] public object TokenUnion_ReadEnumCase_Specialized() => JsonSerializer.Deserialize<S.StatusOrDog>(_unionStringS, Json.Options);

    private long Flush()
    {
        _writer.Flush();
        var written = _buffer.WrittenCount;
        _buffer.ResetWrittenCount();
        _writer.Reset(_buffer);
        return written;
    }
}

/// <summary>Initialization: fresh options, first round trip of Order (metadata, converters, classifiers).</summary>
[BenchmarkCategory("Json.Cold")]
public class JsonCold
{
    private static readonly G.Order G0 = new() { A = default, B = default, C = default, D = default, E = default, Union = new G.StatusOrPet(default(G.Size3)) };
    private static readonly B.Order B0 = new() { A = default, B = default, C = default, D = default, E = default, Union = new B.StatusOrPet(default(B.Size3)) };
    private static readonly S.Order S0 = new() { A = default, B = default, C = default, D = default, E = default, Union = new S.StatusOrPet(default(S.Size3)) };

    [Benchmark(Baseline = true)] public object? FirstRoundTrip_Baseline() { var o = new JsonSerializerOptions(JsonSerializerDefaults.Web); return JsonSerializer.Deserialize<B.Order>(JsonSerializer.SerializeToUtf8Bytes(B0, o), o); }
    [Benchmark] public object? FirstRoundTrip_Generic() { var o = new JsonSerializerOptions(JsonSerializerDefaults.Web); return JsonSerializer.Deserialize<G.Order>(JsonSerializer.SerializeToUtf8Bytes(G0, o), o); }
    [Benchmark] public object? FirstRoundTrip_Specialized() { var o = new JsonSerializerOptions(JsonSerializerDefaults.Web); return JsonSerializer.Deserialize<S.Order>(JsonSerializer.SerializeToUtf8Bytes(S0, o), o); }
}
