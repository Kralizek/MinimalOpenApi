# Generator decomposition spike (#128)

**Question.** Can MinimalOpenAPI's incremental pipeline be divided into a contract-driven phase, emitted
before the compilation exists through Roslyn's `RegisterPreCompilationSourceOutput`, and a
compilation-dependent phase, while preserving its current guarantees? The AOT probe
(`../MinimalOpenAPI.Aot.PreCompilation`) already showed that the Request Delegate Generator and the
System.Text.Json generator consume pre-compilation output.

**Answer.** Yes for every requirement, with three conditions: compiler hosts older than Roslyn 5.9 keep
the current generator, the `Endpoints` layer must confirm how IDEs pass project references, and the API
is experimental. Details below.

## What the tests establish

`SpikeGenerator` is a miniature MinimalOpenAPI with the proposed shape. `DecompositionSpikeTests` runs it
through `CSharpGeneratorDriver` (Roslyn 5.9) and pins down one compiler behavior per test.

| Test | Established |
|---|---|
| `Pre_compilation_inputs` | Pre-compilation outputs may depend on `AdditionalTextsProvider`, `AnalyzerConfigOptionsProvider`, `ParseOptionsProvider` and `MetadataReferencesProvider`. `CompilationProvider` throws `InvalidOperationException`. |
| `Regular_phase_discovers_handlers_of_pre_compilation_bases` | One generator can register both phases. User handlers derive from the pre-compilation bases as **real symbols of the same assembly** (today they are error types matched by name), and the regular phase discovers and registers them. |
| `Endpoints_layer_reads_referenced_contracts_from_the_reference_file` | `Generate="Endpoints"` can find the referenced contracts without a compilation, by reading the contracts assembly attribute from the reference's file with System.Reflection.Metadata. |
| `Endpoints_layer_cannot_read_a_compilation_reference` | An in-memory reference has no file, so that read fails. |
| `Pre_compilation_phase_is_incremental` | Editing user code reruns neither document parsing nor the pre-compilation phase; only the regular phase reruns. Editing the document reruns the pre-compilation phase. |
| `Pre_compilation_failure_is_reported_by_the_compiler` | The pre-compilation context has no `ReportDiagnostic`. An exception becomes warning `CS8785`. |
| `Json_source_generator_implements_a_pre_compilation_context` | A `JsonSerializerContext` declared only by the pre-compilation phase is implemented by the System.Text.Json generator in the same pass, also over contracts from a referenced assembly. Its metadata serializes the generated contract at runtime. |

## Proposed split

| Output | Phase | Inputs |
|---|---|---|
| DTOs, enums, unions, codecs, classifiers (`Contracts`) | pre-compilation | document, options, `<MinimalOpenApiType>` items |
| Handler bases, endpoint configuration bases, inline operation types (`Endpoints`) | pre-compilation | the same, plus the referenced contracts for `Endpoints` only |
| Endpoint mapping (the `Map*` calls RDG intercepts) | pre-compilation | the same |
| Generated `JsonSerializerContext` per document (new) | pre-compilation | the same |
| DI registration, entry point and `MinimalOpenApiDocument` attribute (they list implemented handlers and configurations) | regular | discovered classes |
| `MinimalOpenApiContracts` marker (it encodes `IsValueType` of mapped types) | regular | compilation |
| Referenced documents' registration, `MinimalOpenApiImplementations` | regular | compilation (unchanged) |
| **Every diagnostic** | regular | the same cached document node, plus the compilation |

The per-document analysis (`GenerateForDocument`) becomes one pure function returning sources and
diagnostics. The pre-compilation phase keeps the sources and the regular phase keeps the diagnostics.
Both call it on the same cached, compilation-independent document node, so the gating (a document that
reports an error emits nothing) stays identical and the analysis is not duplicated.

## Requirements

| Requirement | Result |
|---|---|
| Existing public APIs and handler implementations | **Kept.** Same generated types, namespaces and signatures; handlers compile unchanged. |
| Generated source equivalence | **Kept** for every emitter. The sources only move between phases, and hint names and generated-file paths change. The one difference is mapped type names, covered by the next row. |
| Explicit CLR type mappings | **Kept, with one behavior change.** Generated code needs the type name, which comes from the `ClrType` metadata (nested types need `+` → `.` conversion). `IsStringEnum` (whether a mapped enum may be a union case) needs a symbol, so the pre-compilation phase generates optimistically and the regular phase reports MOA024 (unresolved type) or MOA025 (not a string enum). Both are errors, so the build fails as today, but compiler errors may accompany them. `IsValueType` only feeds the marker attribute, which stays in the regular phase. |
| `Contracts`, `Endpoints`, both | **Kept.** `Endpoints` reads the referenced `MinimalOpenApiContracts` attribute from the reference file, which works on the command line. **Open:** whether IDEs pass project references as files. If they pass in-memory references, the `Endpoints` layer generates nothing in the IDE until a fallback exists (for example, passing the contracts namespace and mapping through MSBuild item metadata). |
| Cross-assembly handler discovery | **Kept.** The regular phase is unchanged: `ReferencedDocumentsGenerator`, `ImplementationsGenerator` and the syntax-based class discovery. |
| Existing diagnostics | **Kept.** All of them move to the regular phase. Union support detection (MOA026) can stay there. The pre-compilation phase can probe the `System.Text.Json` reference from metadata if it must avoid emitting unions without the API. |
| Incrementality | **Kept.** The pre-compilation phase depends on no user code (tested). The cost is one extra `Select` per document for the diagnostics path. |
| Supported compiler hosts | **Conditional.** The API needs Roslyn 5.9 (SDK 10.0.4xx, 11.0.100). The SDK picks `analyzers/dotnet/roslyn{Major.Minor}/cs` by compiler version, so the package can ship today's generator under `roslyn4.11` and the decomposed one under `roslyn5.9`. Older hosts keep working, without AOT. The API is experimental (`RSEXPERIMENTAL007`, [dotnet/roslyn#83089](https://github.com/dotnet/roslyn/issues/83089)), so a later compiler may change or remove it and require another build. Not yet tested: IDE design-time builds. |
| Automatic JSON metadata | **Feasible.** The context compiles and works (tested). Still to design: the type list (every request and response body, union, inline and problem-details type, and mapped CLR types), registration in the JSON options from `AddGeneratedEndpoints`, and the order relative to application resolvers. |

## Not solved by the split

- **Multipart.** RDG cannot bind the generated `[FromForm]` record (`RDG003`), so multipart endpoints need generated form binding whichever way the code is emitted.
- **Remaining warnings in generated code.** Problem wrappers call `WriteAsJsonAsync<T>(options: null)`, and DTOs carry `[MinLength]` on strings.

## Recommended next steps

1. Verify how Visual Studio and Rider pass project references to generators (file or in-memory). This decides the `Endpoints` design.
2. Ask on dotnet/roslyn#83089 about the stability and timeline of `RegisterPreCompilationSourceOutput`.
3. Refactor `GenerateForDocument` into the pure sources-and-diagnostics function. This is worth doing first, because it is useful without the split and keeps the current generator's output unchanged.
4. Add the `roslyn5.9` build with the two-phase registration, and run the generator tests against both builds.

## Follow-up experiments

The uncertainties above were investigated further; the results are in [../INVESTIGATION.md](../INVESTIGATION.md).
This project holds the in-memory parts, run against the production generator (`MoaHarness.cs`):

| Tests | Establishes |
|---|---|
| `ReferencedContractsTests` | The `Endpoints` layer reads referenced contracts (marker and mapped types) before compilation from file-backed and in-memory PE references and from compilation references, with supported APIs only (`PreCompilationMetadata.cs`), and invalidates only when the contracts change. |
| `WorkspaceReferenceTests` | Roslyn's workspace layer passes a C# project reference to the pre-compilation phase as a `CompilationReference` without a file path, which the phase reads. This is the workspace layer in process, not Visual Studio. |
| `ClrTypeMappingTests` | For every valid `<MinimalOpenApiType>` mapping, the production generator emits byte-identical sources from the facts known before compilation. |

Next step 1 above is answered for the workspace layer. Visual Studio and Rider themselves were not observed.
