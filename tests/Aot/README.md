# Native AOT probe (#128)

A test bed for [#128](https://github.com/Kralizek/MinimalOpenApi/issues/128) that shows what stops a
MinimalOpenAPI application from working under trimming and Native AOT, and what a two-phase generator
(contract-driven output emitted with `RegisterPreCompilationSourceOutput`) changes. It publishes the same
application with `PublishAot=true` in several project layouts, runs HTTP checks against the native binaries,
and groups every trim/AOT warning by origin.

Native AOT is not supported yet, so the native results are a report, not a gate. The findings are in
[INVESTIGATION.md](INVESTIGATION.md).

## Contents

| Path | Purpose |
|---|---|
| `MinimalOpenAPI.Aot.Contracts/openapi/*.yaml` | One OpenAPI document per feature area: `json` (bodies, `allOf`, `readOnly`/`writeOnly`, enums, dictionaries, problem details, a `<MinimalOpenApiType>` mapping to the consumer-owned `Model/Money.cs`), `parameters`, `files`, `multipart`, `unions`, `configuration`, `validation`. |
| `MinimalOpenAPI.Aot.Catalog` | A second contracts library (`catalog.yaml`: inline request, response and problem types), so split layouts reference two MinimalOpenAPI libraries. |
| `ProbeDocuments.targets` | Declares the documents in every probe project, with the `Generate` value each layout needs. |
| `Shared/Handlers.cs` | One trivial handler per operation, plus endpoint configurations. |
| `Shared/ProbeChecks.cs` | The HTTP checks, grouped by area. They use raw JSON, so the client needs no serialization metadata. |
| `Shared/Program.cs` | The app. With `--self-test` it runs the checks against itself and exits non-zero on a failure. |
| `Shared/ConsumerJson.cs` | JSON customizations an application makes: its own context, a converter, a resolver modifier. |
| `Shared/MultipartParameterMapping.cs` | The multipart operation bound field by field, as a two-phase generator would emit it (`/uploads-params`). |
| `MinimalOpenAPI.Aot.Contracts` | `Generate="Contracts"`: the DTOs in a class library. |
| `MinimalOpenAPI.Aot.Host` | **Host** layout: `Generate="Endpoints"` and a hand-maintained `JsonSerializerContext` (`ProbeJsonContext.cs`). This is the layout that works best today. |
| `MinimalOpenAPI.Aot.SingleProject` | **SingleProject** layout: everything in one project, without a JSON context, because a context there cannot see generated types (`SYSLIB1030`). |
| `MinimalOpenAPI.Aot.Precompiled` | **Precompiled** layout: simulates design option B by compiling SingleProject's generated files as ordinary source, without the generator. |
| `MinimalOpenAPI.Aot.PreCompilation` | **PreCompilation** layout: the same files, added during compilation by `MinimalOpenAPI.Aot.PreCompilationRelay`, a source generator that uses `RegisterPreCompilationSourceOutput` (Roslyn 5.9, experimental: `RSEXPERIMENTAL007`, [dotnet/roslyn#83089](https://github.com/dotnet/roslyn/issues/83089)). |
| `MinimalOpenAPI.Aot.AutoJson`, `MinimalOpenAPI.Aot.AutoJsonSplit` | **AutoJson** layouts: like PreCompilation, plus a generated serializer context per document, registered automatically, with no hand-maintained list. The split layout uses the two contracts libraries and Host's generated endpoints. |
| `MinimalOpenAPI.Aot.Tests` | Runs every check on JIT under `dotnet test`. A check that later fails only in a native binary is then an AOT gap, not a broken check. |
| `MinimalOpenAPI.Aot.DecompositionSpike` | In-memory compiler tests: the two-phase generator shape, referenced contracts from every reference kind, the Roslyn workspace's project references, and CLR type mappings against the production generator. |
| `Packaging` | Roslyn-versioned analyzer packaging probe; see `scripts/aot-packaging-probe.sh`. |

## Self-test phases

The self-test runs the checks three times:

- **combined**: one app, as a consumer writes it (`AddMinimalOpenApi`, `MapMinimalOpenApiEndpoints`, `MapOpenApiSchemas`).
- **isolated**: one app per area. Each app maps only that area's document, through the generated `AddGeneratedEndpoints` / `MapEndpoints` methods. ASP.NET Core builds all endpoints together on the first request, so a single endpoint that cannot be built makes every request of the app fail. Isolation shows which areas work on their own.
- **target**: one app with every document, the multipart operation bound field by field: the state a two-phase generator would produce. It runs every check but those of today's `[FromForm]` record.

Some checks need conditions a layout or runtime does not meet: ASP.NET Core's validation generator must see the
endpoints (#151), and .NET 10 does not validate internal `[AsParameters]` types. They are reported as **XFAIL**
(expected failure, not counted) where unmet and **XPASS** if they pass anyway.

## Running

From the repository root:

```bash
# Any OS with Docker: runs inside mcr.microsoft.com/dotnet/sdk:11.0-aot.
bash scripts/aot-probe.sh --docker

# Linux with the Native AOT prerequisites (clang, zlib1g-dev) and the .NET 10 and 11 SDKs/runtimes.
bash scripts/aot-probe.sh

# Rebuild summary.md from the logs of an earlier run.
AOT_PROBE_REPORT_ONLY=1 bash scripts/aot-probe.sh

# Analyzer packaging probe with SDKs 10.0.100, 10.0.303, 10.0.404 and 11.0.100 (those installed).
bash scripts/aot-packaging-probe.sh
```

The report is written to `artifacts/aot-probe/summary.md`, next to the logs of each layout and target
framework (`publish.log`, `jit-selftest.log`, `native-selftest.log`, `warnings.tsv`). The
[Native AOT probe](../../.github/workflows/aot-probe.yml) workflow runs the same script on demand and
attaches the report to the job summary.

The script exits non-zero only when a check fails on JIT.

To run one layout by hand:

```bash
dotnet run --project tests/Aot/MinimalOpenAPI.Aot.Host -f net11.0 -- --self-test
dotnet publish tests/Aot/MinimalOpenAPI.Aot.Host -f net11.0 -r linux-x64 -c Release -p:AotProbePublish=true

# Run the Request Delegate Generator on a JIT build of a relay layout.
dotnet build tests/Aot/MinimalOpenAPI.Aot.AutoJson -p:AotProbeRdg=true
```

`AotProbePublish=true` turns on `PublishAot` in the app projects only. A global `-p:PublishAot=true`
would also reach the netstandard2.0 generator projects and fail with `NETSDK1207`.

## Known gaps that are not AOT-specific

These also fail on JIT, so the checks leave them out:

- Cookie parameters are generated but not bound (a documented limitation).
- A parameter `default` is not applied when the value is missing: `[AsParameters]` assigns `null` over the generated property initializer.
- Path parameters get no validation attributes, so their `minLength` and similar constraints are never enforced.
