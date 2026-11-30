# Native AOT probe (#128)

A test bed for [#128](https://github.com/Kralizek/MinimalOpenApi/issues/128) that shows what stops a
MinimalOpenAPI application from working under trimming and Native AOT. It publishes the same application
with `PublishAot=true` in several project layouts, runs HTTP checks against the native binaries, and
groups every trim/AOT warning by origin.

Native AOT is not supported yet, so the native results are a report, not a gate.

## Contents

| Path | Purpose |
|---|---|
| `MinimalOpenAPI.Aot.Contracts/openapi/*.yaml` | One OpenAPI document per feature area: `json` (bodies, `allOf`, `readOnly`/`writeOnly`, enums, dictionaries, problem details), `parameters`, `files`, `multipart`, `unions`, `configuration`. |
| `ProbeDocuments.targets` | Declares the documents in every probe project, with the `Generate` value each layout needs. |
| `Shared/Handlers.cs` | One trivial handler per operation, plus endpoint configurations. |
| `Shared/ProbeChecks.cs` | The HTTP checks, grouped by area. They use raw JSON, so the client needs no serialization metadata. |
| `Shared/Program.cs` | The app. With `--self-test` it runs the checks against itself and exits non-zero on a failure. |
| `MinimalOpenAPI.Aot.Contracts` | `Generate="Contracts"`: the DTOs in a class library. |
| `MinimalOpenAPI.Aot.Host` | **Host** layout: `Generate="Endpoints"` and a `JsonSerializerContext` (`ProbeJsonContext.cs`) listing the contracts of the library. This is the layout that works best today. |
| `MinimalOpenAPI.Aot.SingleProject` | **SingleProject** layout: everything in one project, without a JSON context because a context there cannot see generated types (`SYSLIB1030`). |
| `MinimalOpenAPI.Aot.Precompiled` | **Precompiled** layout: simulates design option B. It compiles the files that the generator emitted for SingleProject as ordinary source and removes the generator, so the Request Delegate Generator and the JSON source generator can see them. |
| `MinimalOpenAPI.Aot.PreCompilation` | **PreCompilation** layout: the same files as Precompiled, but added during compilation by `MinimalOpenAPI.Aot.PreCompilationRelay`, a source generator that uses Roslyn's `RegisterPreCompilationSourceOutput`. It shows whether other generators consume pre-compilation output with no build step outside the compiler. The API needs Roslyn 5.9 (SDK 10.0.4xx or 11.0.100) and is experimental (`RSEXPERIMENTAL007`, [dotnet/roslyn#83089](https://github.com/dotnet/roslyn/issues/83089)). |
| `MinimalOpenAPI.Aot.Tests` | Runs every check on JIT under `dotnet test`. A check that later fails only in a native binary is then an AOT gap, not a broken check. |

## Self-test phases

The self-test runs every check twice:

- **combined**: one app, as a consumer writes it (`AddMinimalOpenApi`, `MapMinimalOpenApiEndpoints`, `MapOpenApiSchemas`). This phase has to pass for AOT to be supported.
- **isolated**: one app per area. Each app maps only that area's document, through the generated `AddGeneratedEndpoints` / `MapEndpoints` methods. ASP.NET Core builds all endpoints together on the first request, so a single endpoint that cannot be built makes every request of the app fail. Isolation shows which areas work on their own.

## Running

From the repository root:

```bash
# Any OS with Docker: runs inside mcr.microsoft.com/dotnet/sdk:11.0-aot.
bash scripts/aot-probe.sh --docker

# Linux with the Native AOT prerequisites (clang, zlib1g-dev) and the .NET 10 and 11 SDKs/runtimes.
bash scripts/aot-probe.sh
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
```

`AotProbePublish=true` turns on `PublishAot` in the app projects only. A global `-p:PublishAot=true`
would also reach the netstandard2.0 generator projects and fail with `NETSDK1207`.

## Known gaps that are not AOT-specific

These also fail on JIT, so the checks leave them out:

- Cookie parameters are generated but not bound (a documented limitation).
- A parameter `default` is not applied when the value is missing: `[AsParameters]` assigns `null` over the generated property initializer.
