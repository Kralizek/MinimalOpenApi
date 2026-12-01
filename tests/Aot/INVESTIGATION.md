# Two-phase generator: remaining architectural uncertainties (#128)

This report covers six targeted experiments, built on the Native AOT probe (#152) and the decomposition spike
(#153). They remove the uncertainties that remained before a production two-phase generator: contract-driven
output emitted with `RegisterPreCompilationSourceOutput`, and compilation-dependent output emitted in the regular
phase. No production code was changed.

Evidence levels used throughout:

- **Verified (compiler API)**: established by tests that drive Roslyn 5.9 (`CSharpGeneratorDriver`, `AdhocWorkspace`).
- **Verified (SDK)**: established by real builds with the listed SDKs, or by Native AOT publishes in `mcr.microsoft.com/dotnet/sdk:11.0-aot`.
- **Observed (IDE)**: established by inspecting an installed IDE.
- **Inferred**: a conclusion drawn from verified facts, not observed directly.

Everything was run on `net10.0` and `net11.0` unless stated otherwise.

## Summary

| # | Question | Assessment |
|---|---|---|
| 1 | `Generate="Endpoints"` without compilation, from file, in-memory and compilation references | **Go** |
| 2 | One generator implementation per compiler, packed in Roslyn-versioned folders | **Go on the command line. Conditional in IDEs**, whose compiler can be older than the SDK's |
| 3 | `<MinimalOpenApiType>` facts before compilation | **Go**: byte-identical output for every valid mapping |
| 4 | Automatic JSON metadata, with no consumer-maintained list | **Go**: JIT and Native AOT, single project and split |
| 5 | Multipart through framework-owned binding | **Go**: no custom binder needed |
| 6 | ASP.NET Core validation (#151) | **Go**: resolved by visibility; .NET 10 gap for grouped parameters |

Native AOT end state: in the **target** phase of the probe, every check passes natively in every layout whose
generated code is visible to other generators:

| Layouts | net11.0 | net10.0 |
|---|---|---|
| Precompiled, PreCompilation, AutoJson, AutoJsonSplit | 46/46 | 44/46 + 2 expected failures (item 6) |

The target phase maps every document, with the multipart operation bound field by field. Today's layouts (Host,
SingleProject) pass 0 checks natively. See `artifacts/aot-probe/summary.md` after `scripts/aot-probe.sh --docker`.

Measured on linux-x64 with SDK 11.0.100 in `mcr.microsoft.com/dotnet/sdk:11.0-aot`, from 0aba1ee. The cells are
passed/total, plus expected failures (xfail):

| Layout | TFM | JIT (combined / isolated / target) | Native combined | Native isolated | Native target |
|---|---|---|---|---|---|
| Host | net10.0 | 48/54 / 48/54 / 40/46 (6 xfail each) | 0/54 | 6/54 | 0/46 |
| Host | net11.0 | 48/54 / 48/54 / 40/46 (6 xfail each) | 0/54 | 6/54 | 0/46 |
| SingleProject | net10.0, net11.0 | 48/54 / 48/54 / 40/46 (6 xfail each) | 0/54 | 0/54 | 0/46 |
| Precompiled, PreCompilation, AutoJson, AutoJsonSplit | net10.0 | 52/54 / 52/54 / 44/46 (2 xfail each) | 0/54 | 44/54 | **44/46** (2 xfail) |
| Precompiled, PreCompilation, AutoJson, AutoJsonSplit | net11.0 | 54/54 / 54/54 / 46/46 | 0/54 | 46/54 | **46/46** |

The native *combined* phase still fails in every layout because of today's generated `[FromForm]` record (item 5).
The 8 checks against that endpoint are also the only native failures of the *isolated* phase in the visible layouts.

Trim/AOT warnings of the Native AOT publish in the visible layouts:

| Origin | Count | Warnings |
|---|---|---|
| Generated code | 17–21 | Problem wrappers' `WriteAsJsonAsync<T>(…, options: null)`: IL2026 and IL3050, 2 per wrapper. DataAnnotations `MinLength`/`MaxLength` (`RequiresUnreferencedCode` constructors): IL2026. Today's `[FromForm]` record mapping: 3, replaced in the target state. |
| Generated JSON contexts (item 4) | 0 | |
| MinimalOpenAPI runtime | 2 | `MapSchemaFileEndpointAtPath` uses `MapGet(string, Delegate)`. |
| Probe code | 2 | The user-authored `AppValidated`'s `[MinLength]`. |
| Other generators | 34–36 | ASP.NET Core's validation generator output (item 6). |

---

## 1. Referenced contracts from in-memory references

**Experiment.**
- `MinimalOpenAPI.Aot.DecompositionSpike/ReferencedContractsTests.cs` builds a contracts library with the production generator (`Generate="Contracts"`, two `<MinimalOpenApiType>` mappings). A pre-compilation output then reads its `MinimalOpenApiContracts` marker from a file reference, an in-memory PE image (`MetadataReference.CreateFromImage`) and a `CompilationReference`. The mapped types live in the library or in a third assembly.
- `WorkspaceReferenceTests.cs` builds the same two projects in an `AdhocWorkspace`, the Roslyn workspace layer that Visual Studio hosts. A generator records what the pre-compilation phase receives for the project reference.
- Reader prototype: `PreCompilationMetadata.cs`. It uses supported APIs only and no file I/O:
  - `PortableExecutableReference.GetMetadata()` → `ModuleMetadata.GetMetadataReader()`, for file and in-memory PE references;
  - `CompilationReference.Compilation.Assembly.GetAttributes()`, for compilation references. Only the *consumer's* compilation is unavailable before compilation; referenced compilations are ordinary values.

**Verified (compiler API).**
- The marker (spec, contracts namespace, document hash, mapped schemas and types) is read from all three reference kinds. The mapped-type facts equal what the current generator derives from symbols (`TypeName`, `IsValueType`, `IsStringEnum`), including a mapped type declared in a third assembly.
- Incrementality:
  - A user code edit reruns neither the read nor the output.
  - A rebuilt library with unchanged contracts (a new reference object) reruns the read, but the output stays cached.
  - Changed contracts rerun both.
- The current generator's `Endpoints` sources are byte-identical whether the library arrives as a file, an image or a compilation reference (experiment 3).

**Verified (compiler API, workspace layer).** The Roslyn workspace passes a C# project reference to the
pre-compilation phase as a `CSharpCompilationReference` with no file path. The referenced compilation includes the
library's generator output, and the phase reads the marker from it.

**Observed (IDE).** Visual Studio is not installed on the test machine and was not observed. Rider 2026.1.2 was
inspected: its Roslyn worker bundles `Microsoft.CodeAnalysis` 5.0.0-dev, which has no
`RegisterPreCompilationSourceOutput` (see item 2). How Rider passes project references to generators was not
observed.

**Remaining limitations.**
- Reading a `CompilationReference` binds the referenced assembly's attributes. In an IDE this is cheap, because the referenced compilation is produced anyway, but it was not measured.
- A reader that caches `MetadataReader`s must keep their `Metadata` owner reachable, and must treat nil base types (`System.Object`) as the end of a walk. Both were bugs in the first prototype.

**Recommended approach.** Read referenced contracts in the pre-compilation phase through
`MetadataReferencesProvider`, with one path per reference kind as in `PreCompilationMetadata`. Never depend on
`FilePath`. Report MOA020/MOA021 from the regular phase, as today.

**Go.** `Generate="Endpoints"` stays fully functional without consumer configuration on the command line and in the
Roslyn workspace layer.

**Compatibility.** None for consumers.

## 2. Compiler-version-specific packaging

**Experiment.** `tests/Aot/Packaging` and `scripts/aot-packaging-probe.sh`:
- **The engine:** one `GenerationEngine` (pure functions from inputs to source).
- **Two orchestration pipelines over it:**
  - `Roslyn411`: everything in the regular phase, as MinimalOpenAPI today.
  - `Roslyn59`: contract-driven output in the pre-compilation phase.
- **Packaging:** both builds share the assembly name, packed as `analyzers/dotnet/roslyn4.11/cs` and `analyzers/dotnet/roslyn5.9/cs`.
- **Comparison variant, `Adaptive`:** a single asset built against Roslyn 4.11 that registers the pre-compilation phase by reflection when the running compiler has it.
- **Consumers:**
  - a multi-targeted exe, with two TFMs per SDK;
  - consumed as a package, as the adaptive package and as project references;
  - built with SDKs 10.0.100, 10.0.303, 10.0.404 and 11.0.100.
- **Project references:** MSBuild picks the build from `$(CompilerApiVersion)`, the property the SDK's `_ResolveCompilerVersion` target computes (no custom generation task).

**Verified (SDK).**

| SDK | Compiler | Package | Adaptive | Project references |
|---|---|---|---|---|
| 10.0.100 | 5.0 | roslyn4.11, regular pipeline | regular | Roslyn411, regular |
| 10.0.303 | 5.6 | roslyn4.11, regular pipeline | regular | Roslyn411, regular |
| 10.0.404 | 5.9 | roslyn5.9, pre-compilation pipeline | pre-compilation | Roslyn59, pre-compilation |
| 11.0.100 | 5.12 | roslyn5.9, pre-compilation pipeline | pre-compilation | Roslyn59, pre-compilation |

- In every build, each `csc` call (one per target framework) received **exactly one** probe generator.
- No `CS8032`, `CS9057`, `CS8784`, `CS8785`, `AD0001`, duplicate-type or missing-type diagnostics appeared.
- The consumer runs and reports the pipeline that generated its code.
- The pre-compilation pipeline demonstrably ran: its regular phase counts the pre-compilation output among the compilation's classes.

**An older host, simulated (SDK).** Asset selection uses the *SDK's* compiler, but an IDE loads the asset into *its
own* compiler. The probe reproduces that with SDK 10.0.100 (compiler 5.0) and `CompilerApiVersion=roslyn5.12`:
- The dual-folder package gets the roslyn5.9 asset, fails to load (`CS9057: … references version 5.9.0.0 of the compiler, which is newer than the currently running version 5.0.0.0`), and the build fails.
- The adaptive package loads and falls back to the regular pipeline.

**Observed (IDE) and inferred.** Rider 2026.1.2 hosts Roslyn 5.0.0-dev (observed). With SDK 10.0.4xx or 11.0.100, its
design-time build selects the roslyn5.9 asset, so a dual-folder MinimalOpenAPI would not load in that Rider
(inferred from the simulation; not observed inside Rider). Visual Studio was not observed.

**Remaining limitations.**
- The adaptive variant binds an experimental API by reflection: a renamed or changed API silently falls back to the regular pipeline. That is safe but disables AOT support.
- The dual-folder variant needs a new folder if a later compiler removes the API.
- Neither variant was observed in a real IDE.

**Recommended approach.**
- Two orchestration pipelines over one engine, as required.
- For packaging, prefer one asset built against the current Roslyn floor that selects its orchestration pipeline at `Initialize`. It satisfies "exactly one implementation, no configuration" on every host, including IDEs older than the SDK.
- Keep the dual-folder layout as the alternative if reflection on an experimental API is unacceptable. In that case, verify current Visual Studio and Rider releases first.

**Go on the command line. Conditional in IDEs.**

**Compatibility.**
- The package layout changes.
- Project-reference mode (`buildTransitive/MinimalOpenAPI.targets`) must select the build, as the probe's `ProjectReference.targets` does.
- The minimum SDK is unchanged: older compilers get today's generator.

## 3. CLR type mappings

**Inventory of compilation-derived facts used by `<MinimalOpenApiType>`.**

| Fact | Source today | Used by |
|---|---|---|
| Existence (`GetTypesByMetadataName`) | compilation | MOA024 |
| Accessibility | compilation | MOA024 |
| Own-assembly precedence, ambiguity | compilation | MOA024 |
| Generic rejection | compilation | MOA024 |
| `TypeName` (`SymbolDisplayFormat.FullyQualifiedFormat`) | symbol | **generated code** (`TypeMapper`, union cases), contracts marker |
| `IsStringEnum` | symbol attributes | union acceptance only (`SchemaUnionAnalysis`); MOA025 |
| `IsValueType` | symbol | contracts marker only; never generated code |

**Experiment.** `ClrTypeMappingTests.cs` runs the production generator twice per valid mapping:
1. **Current:** against the real types.
2. **Pre-compilation emulation:** consumer-declared types are replaced by stubs built only from what that phase knows: the `ClrType` string, the schema kind from the document, and the metadata references. Unknowable facts, such as class versus struct, are guessed deliberately.

The prototype resolver is `PreCompilationMetadata.ResolveClrType`.

**Verified (compiler API).** Generated sources and diagnostic ids are **byte-identical** for the following, and their
public surface is therefore identical:
- consumer class, struct and string enum; a consumer enum without a converter (outside unions);
- consumer nested types (`Outer+Inner`); a keyword namespace (`App.@event`);
- referenced class, struct, string enum and nested type; `System.Guid`;
- mapped types used as required, optional (nullable), array, dictionary and union cases.

In addition:
- Referenced facts from metadata equal the symbol facts exactly.
- For consumer-declared types, only `TypeName` is knowable, and it is exact. The other facts don't influence generated code, as the stubs prove.
- A referenced library's generated enum maps exactly. Its `IsStringEnum` is false (codec converter), which preserves today's rejection as a union case.
- Mappings inherited through the Contracts/Endpoints split produce the same endpoints for every reference kind.
- Generic types are rejected today and are recognizable by their arity suffix before compilation.

**Remaining limitations.**
- For *invalid* mappings of consumer-declared types (unresolvable, inaccessible, ambiguous, a non-string enum as a union case), the pre-compilation phase generates optimistically and the regular phase reports MOA024/MOA025. The build fails as today, but compiler errors can accompany the diagnostic.
- A mapping to a type generated by MinimalOpenAPI in the same project is rejected today (MOA024: the generator cannot see its own output). That is unchanged.

**Recommended approach.**
- In the pre-compilation phase, resolve each mapping against metadata references; otherwise take the declaration (`ClrType` → `global::` name, special-type keywords, `@` escapes).
- In the regular phase, resolve against the compilation and report diagnostics as today.

**Go.**

**Compatibility.** None for valid mappings.

## 4. Automatic JSON metadata

**Experiment.** The relay generator (`MinimalOpenAPI.Aot.PreCompilationRelay`) has an `AotProbeAutoJson` mode. Per
OpenAPI document it emits a `JsonSerializerContext` of every request body (`[FromBody]`), result payload (unwrapping
`Task`, `Results<…>` and typed `HttpResults`) and generated problem-wrapper payload (`IValueHttpResult<T>`). It
also emits a `MinimalOpenApiJson` registration. The type list is derived from the generated endpoint code; a
production generator would compute it from the document model.

Two layouts have **no hand-written list of MinimalOpenAPI types**:
- **AutoJson:** a single project with 8 documents.
- **AutoJsonSplit:** two MinimalOpenAPI contract libraries (Contracts and Catalog) plus a host that generates the endpoints.

Consumer customizations applied in every layout (`Shared/ConsumerJson.cs`):
- the application's own context (`AppJsonContext`);
- a `DateTimeOffset` converter in the options;
- a resolver modifier on a generated contract;
- a second `AddMinimalOpenApi()` call.

**Verified (SDK, JIT and Native AOT).** On both TFMs, with no consumer-maintained type list:
- multiple documents in one project;
- two referenced MinimalOpenAPI libraries;
- the Contracts/Endpoints split;
- inline request, response and nested inline types;
- typed problems with inline schemas;
- native unions and enum codecs;
- a consumer-owned mapped type (`Money`);
- the consumer's converter and modifier, applied to MinimalOpenAPI types;
- the consumer's context, which stays first;
- registration exactly once despite two `AddMinimalOpenApi()` calls;
- the reflection resolver last on JIT, so JIT and AOT use the same source-generated metadata.

**Design rules established by failures.**
1. Context **simple names must be unique per compilation**. The System.Text.Json generator names its files `{Context}.{TypeInfoPropertyName}.g.cs` without the namespace, so two documents' `MinimalOpenApiJsonContext` collide. The generator then fails (`CS8785`) for the *whole compilation*, including the application's own contexts. Use `{SpecName}MinimalOpenApiJsonContext`.
2. Every entry needs a **`TypeInfoPropertyName`**: inline types of different operations share simple names (`OkResponse`, `Request`), which causes `SYSLIB1031`.
3. Property names must not be keywords (`string` → `String`).
4. Registration is idempotent (`Contains`) and inserts before `DefaultJsonTypeInfoResolver`. It runs as a `Configure` callback from the generated service registration, so the application's own configuration added later wraps MinimalOpenAPI's metadata.

**Remaining limitations.**
- Contexts hosted by a library that generates its own endpoints (`Generate="Both"` in a library) use the same mechanism, but were not exercised natively.
- Consumer JSON configuration registered *before* `AddMinimalOpenApi()` was not tested: a modifier wrapper created earlier would not cover MinimalOpenAPI's contexts. Document the order or register through `IPostConfigureOptions`.
- `JsonSourceGenerationOptions` are intentionally left unset, so runtime options stay authoritative.

**Recommended approach.**
- Emit one context per document in the pre-compilation phase of the project that generates the document's endpoints, from the document model.
- Register it from the generated service registration with the rules above.

**Go.**

**Compatibility.**
- On JIT, MinimalOpenAPI's types are now served by source-generated metadata ahead of reflection (runtime congruence with AOT). All probe checks behave identically.
- Applications with their own contexts keep precedence if they insert them first, as before.

## 5. Multipart binding

**Experiment.** `Shared/MultipartParameterMapping.cs` is the shape a two-phase generator would emit:
- every form field bound as its own framework parameter;
- the generated public `Request` rebuilt before invoking the unchanged handler;
- the generated required-fields filter and the endpoint configuration (antiforgery policy) kept.

It is mapped at `/uploads-params`. The same 8 scenarios run against it and against today's `/uploads`: a file, a file list, a required generated enum (including its C# spelling), a required integer, a string list, an optional field, a nested object, missing required fields, and invalid enum and integer values. Experiment 6's expected failures excepted, the probe's target phase replaces `/uploads` with it.

**Verified (SDK).**
- The Request Delegate Generator **cannot** bind the generated `[FromForm]` record (`RDG003`). Its runtime fallback fails under Native AOT, and because endpoints are built together, it takes down the whole app.
- The field-by-field endpoint is intercepted by RDG and passes all 8 scenarios natively on both TFMs.
- On JIT, both endpoints return identical results, including the validation-problem fields.

**Framework constraints found (each verified with a standalone repro or a build).**
- ASP.NET Core **10**'s RequestDelegateFactory returns 500 for `[FromForm] string[]`; .NET 11 binds it. `[FromForm] StringValues?` cannot be bound by RDG (`RDG003`), and a non-nullable `StringValues` form parameter is required. Form arrays therefore bind through an `IFormCollection` parameter (`form["labels"]`).
- RDG cannot infer a block-bodied lambda's return type (`RDG015`). Use a method group or an explicit return type.
- Required fields must bind as nullable parameters so the generated required-fields filter, which runs after binding, keeps producing today's validation problem.
- Where RDG cannot see MinimalOpenAPI's generated types (today's layouts), it emits *uncompilable* code for a hand-written endpoint whose handler names them (`CS0246` under `PublishAot`). Manual mapping (design option C) therefore does not work today either.

**Remaining limitations.**
- Arrays of non-string scalars or enums in a form were not exercised. They need generated parsing from `IFormCollection` with a 400 on failure.
- Antiforgery enforcement itself was not exercised (the probe's configuration disables it), only that the configuration applies.
- Endpoint filters see the individual field arguments instead of one record.

**Recommended approach.** Generate framework-owned, field-by-field binding with the rules above. **A custom multipart
binder is not needed.**

**Go.**

**Compatibility.** Handler signatures and the `Request` model are unchanged. Endpoint filters of multipart operations
see different arguments, like the enum binding change in #145; document it.

## 6. ASP.NET Core validation (#151)

**Experiment.** A validation document, with constraints on the body DTO and on grouped query and header parameters
(the group includes an enum, so the generated binding model is used), and `AddValidation()` in every layout. The
results are compared with an **equivalent user-authored endpoint** (`/app/validated`).

**Verified (SDK, JIT and Native AOT).**
- **Without visibility (#151 today):** no generated constraint is enforced. These checks are reported as expected failures in the Host and SingleProject layouts, which reproduces #151 on both TFMs.
- **With visibility:**
  - DTO `minLength`, range and `maxItems` are enforced. The response matches the user-authored endpoint's status, content type and error count, on both TFMs.
  - Grouped query and header constraints are enforced on .NET 11.
  - An unknown enum value is a 400 from binding, in every layout.
- **.NET 10 gap:** .NET 10's validation generator skips **internal** `[AsParameters]` types, and .NET 11 validates them (a user-authored repro shows both). MinimalOpenAPI's grouped binding model is internal, so grouped-parameter constraints are not enforced on .NET 10 even with visibility.

**Remaining limitations.**
- Path parameters get no validation attributes from MinimalOpenAPI today (`minLength` on `code` is not enforced in any layout).
- ASP.NET Core's validation generator emits trim/AOT warnings in its own output (IL2026, IL2111, IL3002, IL3050) in every layout, including for user-authored endpoints alone. "Zero warnings" must exclude other generators' output or wait for a framework fix.

**Recommended approach.**
- The two-phase generator resolves #151 without a competing workaround.
- For .NET 10 parity, make grouped binding models `public` with `[EditorBrowsable(Never)]`, or accept the .NET 10 gap.

**Go.**

**Compatibility.** Validation starts to apply to generated endpoints for applications that call `AddValidation()`.
This is a behaviour change to call out.

---

## Other findings

Warnings left in generated code even with visibility:
- problem wrappers call `WriteAsJsonAsync<T>(…, options: null)` (IL2026/IL3050);
- DataAnnotations `MinLength`/`MaxLength` have `RequiresUnreferencedCode` constructors (IL2026).

Both are independent of the decomposition.

## Constraints honoured

- P1–P4 (contract authority, handler compatibility, CLR congruence, runtime congruence).
- No production code or dependencies changed.
- No custom MSBuild generation tasks.
- No consumer-maintained metadata.
- Every experiment ran on .NET 10 and .NET 11.
