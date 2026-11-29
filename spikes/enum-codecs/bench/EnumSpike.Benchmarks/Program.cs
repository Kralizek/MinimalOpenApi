using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Exporters;
using BenchmarkDotNet.Exporters.Csv;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;

// Runs in-process (no per-benchmark project generation/restore), once per target framework:
//   dotnet run -c Release -f net10.0 -- --filter "*"
//   dotnet run -c Release -f net11.0 -- --filter "*"
// Results: spikes/enum-codecs/results/bench/<runtime>/
var runtime = Environment.Version.Major >= 11 ? "net11.0" : "net10.0";
var artifacts = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "results", "bench", runtime));

var job = Job.Default
    .WithToolchain(InProcessEmitToolchain.Instance)
    .WithWarmupCount(4)
    .WithIterationCount(12)
    .WithIterationTime(Perfolizer.Horology.TimeInterval.FromMilliseconds(150))
    .WithId(runtime);

var config = ManualConfig.CreateEmpty()
    .AddJob(job)
    .AddLogger(BenchmarkDotNet.Loggers.ConsoleLogger.Default)
    .AddColumnProvider(DefaultColumnProviders.Instance)
    .AddColumn(StatisticColumn.Error, StatisticColumn.StdDev, StatisticColumn.Median, StatisticColumn.OperationsPerSecond)
    .AddDiagnoser(MemoryDiagnoser.Default)
    .AddExporter(MarkdownExporter.GitHub, CsvExporter.Default)
    .WithArtifactsPath(artifacts)
    .WithOrderer(new BenchmarkDotNet.Order.DefaultOrderer(BenchmarkDotNet.Order.SummaryOrderPolicy.Declared))
    .WithOptions(ConfigOptions.DisableLogFile);

BenchmarkSwitcher.FromAssembly(typeof(EnumSpike.Benchmarks.Logic).Assembly).Run(args, config);
