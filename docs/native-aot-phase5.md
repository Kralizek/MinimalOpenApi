# Native AOT phase 5: baseline and construction checkpoint

Status: **in progress; not unrestricted Native AOT support**. This report continues
[#128](https://github.com/Kralizek/MinimalOpenApi/issues/128) after phase 4, from master
`da62c5f72c8d86105031ee8e9c181e1dc4fc8ac3`. No experimental PR was merged.

## Post-merge baseline

The post-merge [CI](https://github.com/Kralizek/MinimalOpenApi/actions/runs/47383448083),
[package smoke](https://github.com/Kralizek/MinimalOpenApi/actions/runs/47383448060) and
[consumer skill](https://github.com/Kralizek/MinimalOpenApi/actions/runs/47383447988) runs passed.
The baseline package was packed from that commit and consumed outside the repository.

Fresh orchestration results:

| SDK / compiler host | Target | Default generation | RDG interceptions | Ordinary JIT | Reflection-free JIT |
| --- | --- | --- | --- | --- | --- |
| 10.0.100 / Roslyn 5.0 | net10.0 | Legacy | 0, MOA027 | Pass | Unsupported: requests fail without contexts |
| 10.0.404 / Roslyn 5.9 | net10.0 | Two-phase | 4 | Pass | Pass |
| 11.0.100 / Roslyn 5.12 | net10.0, net11.0 | Two-phase | 4 per target | Pass | Pass |

These are packed `sample/SmokeTest` results, not an assertion that all endpoints are interceptable.
Explicit `MinimalOpenApiPreCompilation=false` retained JIT behavior on all tested hosts, with zero
interceptions and MOA027. The probe now asserts these counts and HTTP statuses, selects installed
SDK versions explicitly, and handles Git Bash feed paths without embedding `/c/...` in NuGet XML.

The master package published and ran as actual `win-x64` native binaries for both target frameworks,
using SDK 11.0.100 and MSVC. Ping, Guid route binding, schema publishing and malformed JSON passed.
Publishing still warned about the schema-publishing `MapGet(Delegate)` path.

### NETSDK1207 is a project-graph issue, not a native compiler failure

This command reproduces the reported failure:

```powershell
dotnet publish sample\BasicTodo\BasicTodo.csproj -c Release -p:PublishAot=true
```

The command-line global property propagates to the in-repository `netstandard2.0` generator/parser
projects. Those projects cannot be published with Native AOT. A normal consumer references the
packed package instead of this source-project graph and does not have that failure. No custom
MSBuild generation or consumer project restructuring is needed.

## Independent production changes

1. Schema publishing maps a `Delegate` handler returning its file result, intercepted by the Request Delegate
   Generator when the runtime assembly compiles (`EnableRequestDelegateGenerator=true` on its net10.0/net11.0
   targets), so neither the runtime assembly nor applications use RequestDelegateFactory. Endpoint filters added
   through the public `RouteHandlerBuilder` can await `next` and inspect or replace the result; naming conventions
   and filters are tested on the actual endpoint, and the packed native fixture exercises a replacing filter.
   An intermediate version of this PR mapped a prebuilt `RequestDelegate`; see
   [schema endpoint metadata](#schema-endpoint-metadata) for that historical comparison.
2. Typed and untyped problem wrappers resolve `JsonTypeInfo<T>` from the configured HTTP JSON
   options and use the metadata-taking JSON-writing overload. Resolver modifiers still work before
   or after `AddMinimalOpenApi()`. There are no global warning suppressions.
3. Every endpoint document's JSON context includes `HttpValidationProblemDetails`. An isolated
   JSON-only packed consumer previously returned 400 with just a base problem title, losing its
   validation errors. The new native gate requires a nonempty `errors.Name` array. The earlier
   multi-document reflection-free tests masked this because another document supplied that metadata.

No handler signatures, generated records, or handler-facing API baseline were changed.

### Schema endpoint metadata

> **Historical.** This comparison records the intermediate `RequestDelegate` mapping, which was replaced in #165
> by the RDG-intercepted `Delegate` mapping described above (its filters could not inspect or replace the result).
> The current mapping is again a `Delegate` with the handler's `MethodInfo`, described by ApiExplorer as in the
> first column, without RequestDelegateFactory.

The previous production mapping was `MapGet(path, () => Results.File(...))`, a `Delegate` handler compiled by
`RequestDelegateFactory` (reflection-based, IL2026/IL3050 in the runtime library). Its endpoint metadata was compared
with the `RequestDelegate` mapping on net10.0 and net11.0 (endpoint metadata dump, `IApiDescriptionGroupCollectionProvider`
and the `Microsoft.AspNetCore.OpenApi` document of the same application):

| Metadata | `Delegate` (previous) | `RequestDelegate` (initial #165) | `RequestDelegate` + handler `MethodInfo` (current) |
| --- | --- | --- | --- |
| `HttpMethodMetadata` GET | yes | yes | yes |
| Handler `MethodInfo` | yes (`IResult` lambda) | **no** | yes (`Task` lambda) |
| Inferred response metadata | none (`IResult` adds none) | none | none |
| Conventions through the descriptor (`WithName`, `WithTags`, `WithSummary`, filters) | applied | applied | applied |
| ApiExplorer / generated OpenAPI document | `GET` with a body-less `200` | **endpoint omitted** | `GET` with a body-less `200` |
| Served bytes and `Content-Type` | file, `text/yaml` / `application/json` | same | same |

ApiExplorer only describes endpoints carrying a `MethodInfo`. The initial `RequestDelegate` mapping therefore silently
removed published schema files from ApiExplorer-based documents (Microsoft.AspNetCore.OpenApi, Swashbuckle), and with
them any summary or tags a consumer applied through the descriptor. The mapping now adds the handler's `MethodInfo`,
as the Request Delegate Generator does for the endpoints it generates; the endpoint is described exactly as before.
No metadata inference is reimplemented. Accepted incidental differences (P4): the `MethodInfo` names a `Task`-returning
lambda instead of an `IResult`-returning one (both describe a body-less `200`), and the framework adds the lambda's
compiler-emitted `NullableContextAttribute` as endpoint metadata. Neither affects routing, the response or the
descriptions above. `MapOpenApiSchemas_EndpointRemainsDescribedByApiExplorer` covers the restored description.

### Focused native regression gate

`tests/MinimalOpenAPI.NativeAotSmoke` consumes the production package, reuses the ordinary package
smoke handlers, and adds a JSON-only document for typed/untyped problems and string validation.
It is not a copy of the disposable investigation projects. It is intentionally outside the solution,
like the existing package-consumption samples.

With native toolchain prerequisites installed (`clang` and `zlib1g-dev` on Ubuntu, or MSVC x64 on
Windows), `curl` and `jq` available, and exactly one freshly packed package in `artifacts`:

```bash
dotnet pack src/MinimalOpenAPI/MinimalOpenAPI.csproj -c Release -o artifacts
bash scripts/smoke-test-native.sh net10.0 /tmp/moa-native-net10
bash scripts/smoke-test-native.sh net11.0 /tmp/moa-native-net11
```

Use new output directories. Optional third and fourth arguments select the port and package feed.
The script records SDK, TFM and RID, enables `PublishAot`, treats build/linker/native warnings as
errors, compares the resolved NuGet package byte-for-byte with the freshly packed artifact,
checks six actual RDG interceptions, and rejects a managed entry assembly in the publish
output. It starts the native binary twice, with validation disabled and enabled, and checks:

- Ping and constrained Guid routes, including an invalid Guid.
- JSON request/response directionality and nested inline dictionary inputs.
- Malformed JSON rejection.
- Typed and untyped problem status, content type and payload.
- Exact authored schema bytes.
- Valid JSON acceptance and validation error details (or acceptance when validation is disabled).

The package smoke workflow runs both targets and uploads SDK/target/publish/application logs.
Ordinary consumers should only need `<PublishAot>true</PublishAot>` in the executable project;
the smoke script's additional switches enforce regression-test assertions, not a new consumer API.

### Execution evidence for the changed package

| Configuration, SDK 11.0.100 | Result |
| --- | --- |
| net10.0, linux-x64, Native AOT | Pass: all native HTTP assertions, validation off/on, six interceptions, no publish warnings |
| net11.0, win-x64, Native AOT | Pass: the same HTTP assertions and interceptions, no publish warnings |
| net11.0, Windows JIT, reflection-based JSON disabled | Pass: the same HTTP assertions and interceptions |
| net10.0, win-x64, trimmed | Publish passed without warnings; execution failed before listening (see framework reproduction below) |
| net11.0, linux-x64, Native AOT | Pass in GitHub CI: all native HTTP assertions, validation off/on, six interceptions, no publish warnings; local acquisition failure described below |
| Packed class-library JIT host | Pass: library-owned, split Contracts/Endpoints, host-owned handlers, multiple documents, multipart and schema HTTP checks |

The local native Linux check ran in the .NET 11 AOT SDK container on Ubuntu 26.04. A fresh isolated
restore encountered NU3008 on `runtime.linux-x64.Microsoft.DotNet.ILCompiler` 11.0.0; verification
was not bypassed. The subsequent [packed-package CI run](https://github.com/Kralizek/MinimalOpenApi/actions/runs/47395344717)
on baseline head `eeb1e99` successfully acquired the package, published and executed **both** net10
and net11 Linux native applications. Its downloaded evidence records SDK 11.0.100, `linux-x64`
and the freshly packed version `1.2.0-preview.38`; both targets passed every assertion in both
validation modes. The local package acquisition failure is therefore not a confirmed net11 Linux
compilation/runtime limitation. The baseline head's build/test, package/native smoke and consumer
skill CI checks all passed.
Native library-hosted layouts are covered by the library RDG increment below.

### Repository validation for this increment

- `dotnet format --verify-no-changes`: passed.
- `dotnet build --warnaserror`: passed, exit 0; the existing mapped-complex multipart test fixture
  still emits two expected RDG003 warnings (one per target). This is not a zero-warning AOT build.
- `dotnet test`: 4,613 tests passed across the complete solution, including both generator
  orchestrations, consumer API/visibility checks and the RDG enabled/disabled JIT suites.
- `dotnet test -p:MinimalOpenApiPreCompilation=false --filter 'FullyQualifiedName!~MinimalOpenAPI.Generator.Tests&FullyQualifiedName!~MinimalOpenAPI.Generator.PreCompilationTests'`:
  the applicable JIT suites passed (1,219 passed, 102 capability-dependent skips); both consumer API
  baselines still passed. The default generation build was restored and rechecked afterwards.
- `dotnet pack src\MinimalOpenAPI\MinimalOpenAPI.csproj -c Release -o <feed> -p:MinVerVersionOverride=0.0.0-phase5.fixes1`:
  passed; `bash scripts/validate-package.sh <feed>` passed.
- `bash scripts/smoke-test-class-library.sh <new-publish-directory> <port>` with
  `MinimalOpenAPIVersion=0.0.0-phase5.fixes1` and `RestoreAdditionalProjectSources=<feed>`: passed.
- `bash scripts/generator-orchestration-probe.sh <new-output-directory> 10.0.100 10.0.404 11.0.100`:
  passed, including expected unsupported legacy reflection-free responses.
- BasicTodo was executed and its create/read/delete HTTP sequence passed (200/201/200/204/404).

The first native matrix run exposed a smoke-harness restore issue when overriding a single
`TargetFramework`; the consumer now declares both targets and the runner selects the restore target
explicitly. This was a harness defect, not an MOA native compilation failure. Remote CI must still
validate the latest PR head before merge.

## Library-hosted endpoints (work package B)

The SDK enables the Request Delegate Generator (RDG) only in the project that sets `PublishAot` or
`PublishTrimmed`. RDG intercepts `Map*` calls in the compilation that contains them, so mappings
generated in a referenced class library were never intercepted, and the host's setting cannot
change that. Interception has to be decided where the mappings are compiled.

**Maintainer decision (explicit RDG):** MinimalOpenAPI does not enable RDG. An earlier revision of this
work package enabled it automatically in endpoint-generating libraries from `MinimalOpenAPI.targets`; that
target and its marker property were removed. MinimalOpenAPI respects the consumer's settings and the SDK's
defaults: a library that maps endpoints for a native host sets `EnableRequestDelegateGenerator=true` in its
own project, and the SDK then also adds `Microsoft.AspNetCore.Http.Generated` to
`InterceptorsPreviewNamespaces`. `IsAotCompatible` is not treated as proof of interception. The host still only
sets `<PublishAot>true</PublishAot>`. There is no manual mapping, module initializer, assembly scanning or
JSON type list.

A library that cannot provide intercepted endpoints records the reason in its
`[assembly: MinimalOpenApiDocument(..., NativeAotLimitation = "...")]`:

- single-phase generation (compiler without pre-compilation source output, or
  `MinimalOpenApiPreCompilation=false`);
- `EnableRequestDelegateGenerator` not set to `true` by the library.

A host that sets `PublishAot` or `PublishTrimmed` fails with error **MOA028** for each referenced
document with a limitation, naming the library and reason (not in design-time builds). JIT hosts
are unaffected. A library without a limitation records `NativeAotCompatible = true`; a referenced document
with neither record was compiled by an earlier release, so its compatibility is unknown and MOA028 reports it
too, asking for a rebuild (review follow-up: previously such libraries were silently trusted).

**Maintainer decision (fail early):** native compatibility problems are build errors. An application that
publishes with `PublishAot` or `PublishTrimmed` but sets `EnableRequestDelegateGenerator=false` fails with
**MOA030** (previously no MOA diagnostic: the publish reported `IL2026`/`IL3050` for the generated `MapEndpoints`
methods and built the endpoints with reflection). A single-phase build fails with **MOA027** when it publishes
with `PublishAot` or `PublishTrimmed` (trimming alone is a trigger), and warns with MOA027 when a JIT project sets
`EnableRequestDelegateGenerator=true`. A library without RDG is a JIT build and reports nothing itself. Ordinary
JIT builds and design-time builds report none of these. `NativePublishingDiagnosticsTests` (both generator
suites) and `LibraryNativeAotTests` cover each case, including trimming-only requests.

`scripts/verify-rdg-interceptions.py` checks, per compilation, that every generated `Map*` call site in
`*.EndpointMapping.g.cs` (`MapGet` through `MapOptions` and `MapMethods`) is the target of exactly one RDG
`InterceptsLocation`, matched by decoded file name and UTF-16 position. Each interceptor's checksum must equal
Roslyn's content checksum of the generated file as written (XXH3-128 of its UTF-16 text, line endings preserved,
so CRLF output is checked correctly), and locations matching no call site or carrying another checksum (stale or
foreign) fail. Only code is searched: `Map*(` text in comments and string literals, such as an operation
description, is not a call site. `scripts/test-verify-rdg-interceptions.py` checks these rules on synthetic
fixtures (CRLF, strings and comments, a consistent but incorrect checksum, missing, duplicate and unknown
interceptors); CI runs it. The verifier needs the Python `xxhash` package. Every supplied root must
contain an endpoint-generating compilation, so the class-library smoke test passes one root per project. Negative check: on
`FormBindingTests.Rdg` (mapped complex multipart, RDG003) it reported 4/5 and failed; since work
package D it reports 8/10 and fails (the two forms that fall back to the complex form mapper, MOA029).

### Native class-library evidence

`bash scripts/smoke-test-class-library.sh <dir> <port> native <net10.0|net11.0>` publishes
`sample/ClassLibrarySmokeTest` (two full API libraries, a Contracts/Endpoints split with host
handlers, and a host document) against the single freshly packed package, from an isolated package
cache, with `PublishAot`, `--warnaserror` and IL/ILC warnings as errors. It byte-compares the
resolved package, verifies interceptions in all four compilations, rejects a managed entry
assembly and runs the HTTP checks against the native binary. The three endpoint-generating libraries set
`EnableRequestDelegateGenerator=true` in their own projects; no global `PublishAot` reaches them.
`native-prebuilt` builds the libraries on their own first and publishes the host against those outputs
(`BuildProjectReferences=false`). `native-without-library-rdg` is the negative control: the libraries are built
without RDG and the native publish must fail with MOA028 for each of the three documents.

| Configuration, SDK 11.0.100, linux-x64 | Result |
| --- | --- |
| net10.0, Native AOT | Pass: no publish warnings; Catalog 2/2, Billing 1/1, Inventory.Api 1/1, Host 1/1 intercepted; all HTTP checks incl. multipart |
| net11.0, Native AOT | Pass: the same |
| net10.0, JIT | Pass (unchanged) |
| net10.0, Native AOT, prebuilt libraries | Pass: Catalog 2/2, Billing 1/1, Inventory.Api 1/1, Host 1/1 intercepted; all HTTP checks |
| net10.0, Native AOT, libraries without RDG (negative control) | Pass: publish fails with MOA028 for Catalog, Billing and Inventory.Api |

The split Contracts/Endpoints layout is natively supported here as well, because the Endpoints
library is an endpoint-generating library. The smoke workflow runs the native mode for both
targets and uploads the evidence. Generator tests (`LibraryNativeAotTests`) cover the recorded
limitations and MOA028 in PublishAot, PublishTrimmed, design-time and JIT hosts.

## Library-hosted validation (work package C)

Sources: dotnet/aspnetcore#65829 (closed; superseded by the documentation issue
dotnet/AspNetCore.Docs#36899, completed by AspNetCore.Docs#37419), dotnet/aspnetcore#63626 (open,
Backlog: the validation generator only analyzes the current compilation, by design) and the
official [Validation in ASP.NET Core](https://learn.microsoft.com/aspnet/core/fundamentals/validation)
article, section "Register validation across assemblies".

Experiments on JIT (net10.0, net11.0, handwritten endpoints, no MinimalOpenAPI):

| Registration | Host endpoints | Library endpoints |
| --- | --- | --- |
| None | not validated | not validated |
| Host `AddValidation()` | validated | **not validated** |
| Library extension calling `AddValidation()` only | not validated | validated |
| Both, either order, duplicates included | validated | validated |

The validation generator intercepts each project's own `AddValidation()` call and registers that
project's file-local resolver, so registrations compose. On .NET 10.0 a project with **two**
`AddValidation()` call sites fails the generator (CS8785, duplicate `ValidatableInfoResolver.g.cs`
hint name). The build only warns, and the project's endpoints silently stop being validated.
.NET 11.0 handles this.

Decision: no new MinimalOpenAPI API. The generator must not inject `AddValidation()` into consumer
compilations: that would turn validation on without the consumer opting in, and it would create the
net10 duplicate call site whenever the consumer also calls it. Library validation stays opt-in through
the documented pattern: the library exposes an extension method calling `AddValidation()`, and the
host calls it next to its own. Generated endpoints work with it unchanged, with and without RDG and
natively. No custom validation framework and no reflection.

Update (#168, maintainer decision): on .NET 11 with two-phase generation, each endpoint-generating
compilation now gets one generated `AddValidation()` call that `AddMinimalOpenApi()` runs, emitted
before compilation so the validation generator intercepts it with that assembly's resolver. .NET 11
accepts several call sites, so consumer calls stay harmless. .NET 10 keeps the opt-in pattern above
(warnings MOA031/MOA032). `MinimalOpenApiValidationRegistration=false` omits the generated call in the
project that sets it only; referenced libraries keep theirs unless they set it themselves.

Evidence: `sample/ClassLibrary` uses the pattern (`AddCatalogValidation()`, host `AddValidation()`).
`MinimalOpenAPI.ClassLibrary.IntegrationTests` and the class-library smoke check the host's query
parameter (`probe`, `maxLength: 8`) and the library's multipart field (`caption`, `maxLength: 20`).
In the native mode of the smoke, both are rejected with a 400 naming the field and accepted at the
limit, on net10.0 and net11.0 (SDK 11.0.100, linux-x64, package `0.0.0-phase5.c1`), with no publish
warnings and every mapping intercepted.

## Mapped multipart construction (work package D)

Implements the work package A proposal: conventional construction (strategy steps 1, 3 and 4) and the
approved factory escape hatch (step 2, `IMinimalOpenApiFactory<TSelf, TInput>`, below).

**Early (contract) phase.** A form field referencing a mapped component whose schema can be bound
field by field (an object of scalars, enums, strings, files, arrays of those or nested such mapped
components; or a primitive collection) becomes a node of the `[AsParameters]` binding model: its leaves
are `[FromForm(Name = "<authored dotted path>")]` properties, and the node gets a cached
`internal T ConstructX()` calling an `internal static partial` construction method. The mapping is
`UseRuntimeBinding{Op}() ? MapWithRuntimeBinding{Op}(group) : group.MapPost(...)`. Only the second
branch is visible to the Request Delegate Generator.

**Regular phase.** `ClrConstructionShape` inspects each mapped type from the generated assembly's point
of view (accessible constructors without copy constructors, inherited members and how they can be
written, `required`, `SetsRequiredMembers`, `Add` methods, array element), for local mappings and for
those of referenced Contracts layers. `MappedFormConstruction` then emits `*.MappedForms.g.cs`:

- objects: the parameterless constructor, or the single constructor whose parameters all match fields
  by name; required and `init`-only members in the initializer; settable optional members assigned only
  when their field (or nested node) is present, so initializers keep their values (one construction,
  no branching over field subsets);
- collections: an array, or a parameterless constructor plus `Add(T)`;
- nullable fields into non-nullable members: `(value ?? default!)`, as the framework's mapper leaves them.

It falls back, for the whole form, when a constructor parameter or required member has no field, an
optional field targets an `init`-only member (assigning it would discard its initial value), a member
type is incompatible, or the form contains an array of objects, a dictionary or `allOf`. The fallback
is the previous complex `[FromForm]` binding model (prefixed `Runtime`), mapped in the regular phase:
JIT behaviour is unchanged and there is no `RDG003`. `PublishAot`/`PublishTrimmed` projects report
**MOA029** with the reason (an error since the maintainer's fail-early decision); a library appends the operations to its `NativeAotLimitation`
(MOA028 in the host). The required-field filter checks whichever model the endpoint uses.

Without pre-compilation output, a generated type used by the consumer type (for example a generated
enum) is not in the compilation during inspection; such error types are matched by simple name, and a
wrong match fails to compile rather than binding silently.

**Factory.** A mapped type implementing `MinimalOpenAPI.IMinimalOpenApiFactory<TSelf, TInput>`
(`static abstract TSelf Create(TInput input)`, .NET 10+) is created by it. The input `{Schema}FactoryInput`
is generated (registration kind, Contracts namespace) only when the type implements the interface, in the
project that declares the mapping; an Endpoints layer uses its Contracts layer's input. Discovery works
when the input is still an error type (single phase: matched by simple name) and when it is resolved
(two-phase: matched by qualified name); a mismatched input or a collision with a generated schema type
(`MOA014`) falls back to the complex form mapper with the reason. A private generic helper calls `Create`,
so explicit static implementations work. `Create` runs at most once per request and form path, only when
the node and all required inputs are present (`CanConstruct…`, also checked by
`ToHandlerArgument()`, so a route-group filter reading the argument first cannot trigger it). Of several
implementations, the one with the generated input (object) or the item array (collection; exact array
first) is used; none or several fall back. There is no `TryCreate` and no consumer-owned input.

**Review fixes (#169).** Required properties of every mapped node (not only factory inputs) are enforced
by the early-phase filter when the node is present, recursively; `CheckMapped…` is gone. Construction
falls back instead of emitting uncompilable code for by-reference constructor parameters, generic or
by-reference `Add`, collections with `required` members, optional fields of C# `required` members and
mapped file arrays; keyword member names are escaped; constructor defaults are emitted as valid
literals; node member names are reserved together; MOA014 counts only schemas that generate a type
(`DtoGenerator.GeneratesType`); absent optional file lists are `null` in factory inputs. Each was
reproduced on `f985648` (CS1620, CS0411, CS1021/`NaN`, CS9035, keyword parse errors, CS0102,
`IReadOnlyList<IFormFile>` sliced into `IFormFil`; the HTTP tests returned 200 without required fields
and called the factory from a route-group filter) and passes after the fix.

**JIT validation of fallback forms.** Moving the complex-form mapping into the regular phase hid it from
the validation generator: on `feat/128-aot-library-validation` (before) a form with an array of mapped
objects and a mapped type that falls back (optional `init`-only member) were both rejected with `400`
for an overlong field under `AddValidation()`; on `f985648` (after) both returned `200`
(`ValidationTests`, two-phase; single phase validates neither, before or after). With the Request
Delegate Generator enabled (`ValidationTests.Rdg`), before: validated, with two `RDG003` build warnings;
after: not validated, no warnings.

Fix: when the Request Delegate Generator does not run, the complex mapping is emitted in the early phase
again (inline, as before work package D), so the validation generator sees it: `400` restored on net10.0
and net11.0, both binders' suites green, no suppression and no new API. When it runs, the mapping stays in
the regular phase (no `RDG003`) and `AddValidation()` does not validate fallback forms; this is pinned by a
test. Rejected alternative: marking the `Runtime` binding models `[ValidatableType]` restores validation
everywhere (verified net10.0/net11.0 without RDG), but the attribute is experimental in .NET 10
(`ASP0029`) and the .NET 11 analyzer reports `ASP0037` ("no effect in generated code", untrue for
pre-compilation output), so it needs two local suppressions in generated code. **Maintainer decision
(review of #169):** keep the framework fallback, do not add the experimental `[ValidatableType]`
suppressions, and widen MOA029 to two-phase JIT builds in which the Request Delegate Generator runs
(`EnableRequestDelegateGenerator=true`, also in a class library that sets it) with a message distinct from the
native one: the operation runs, but `AddValidation()` does not validate it. JIT builds without the
Request Delegate Generator validate the fallback and report nothing (`MultipartRuntimeBindingTests`
covers RDG on, off, library and design-time cases). The `.Rdg` test fixtures, which test that gap on
purpose, expect MOA029 in their project files.

**Validation.** Top-level constructed values are public get-only properties of the binding model, so
with two-phase generation `AddValidation()` validates the consumer type's own attributes (keys such as
`Contact.Name`); verified on JIT (ValidationTests, with and without RDG) and natively. Contract
constraints of a mapped component are not generated, as before (the CLR type owns them).

### Evidence

| Check | Result |
|---|---|
| `Generator.Tests` (Roslyn 4.11, single phase) / `Generator.PreCompilationTests` (two-phase), net10 + net11 | passed, including `MultipartRuntimeBindingTests`: construction, fallback reasons, MOA029 under PublishAot/PublishTrimmed (not design-time) and, with a validation-loss message, under two-phase JIT builds with the Request Delegate Generator (not without it), library limitation, Endpoints layer constructing types mapped in its Contracts layer, generated-enum members without pre-compilation |
| `FormBindingTests` / `.Rdg`, net10 + net11, two-phase and `-p:MinimalOpenApiPreCompilation=false` | passed: constructed objects, nested nodes, collections, initializer preservation, construct-once, malformed/empty/repeated values, required nodes, fallback forms; `/forms/constructed` intercepted |
| `ValidationTests` / `.Rdg`, net10 + net11, both orchestrations | passed: `[StringLength]`/`[Range]` of `ProfileCard` reported as `Profile.Name`/`Profile.Age`; factory-created `PassCard` validated by `[StringLength]` and `IValidatableObject` (`Pass.Code`) |
| `MappedFactoryTests` (both generator suites), net10 + net11 | passed: input generated and factory called, no input without the interface, input mismatch fallback, MOA014 collision fallback, Endpoints layer using the Contracts input, incremental run picking up a newly added interface |
| `FormBindingTests` / `.Rdg` factory cases, both orchestrations | passed: explicit static `Create`, defaults applied by the factory, collection factory (`Tally` from `int[]`), missing required input rejected without calling `Create`, constructed once per request with an application route-group filter calling `GetHandlerArgument`; `/forms/factory` intercepted (7/9 at the time) |
| `scripts/verify-rdg-interceptions.py` | now also counts `*.MappedForms.g.cs` mappings, which are never intercepted: `FormBindingTests.Rdg` reported 7/9 and failed (two runtime-bound fixture forms; 8/10 after the #169 review added `/forms/members`); native smoke 7/7 |
| `scripts/smoke-test-native.sh` (package `0.0.0-phase5.d2`), net10 + net11 | passed with `--warnaserror` and ILLink/ILC warnings as errors: `POST /forms/contacts` constructs `ContactCard` (initializer kept), fills a `List<int>` subclass, creates `PassCard` through its explicit factory, rejects malformed and missing required values (including `pass.code`) with 400, and with `AddValidation()` rejects `Contact.Name` longer than 5 and a factory-created `Pass.Code` longer than 3 |
| `dotnet build --warnaserror` | passed; the two `RDG003` warnings of the mapped multipart fixture are gone |

The fallback's JIT behaviour is the framework's: no initializer values, and a model the mapper could
not fully bind is dropped, so its required check reports the mapped field (`errors:to`) rather than
the malformed member. That is unchanged from earlier versions; it is why constructible types are preferred.

### Decisions for the maintainer

1. **Factory scope.** The factory is implemented as approved in the handover. Open points: the factory
   applies to multipart forms only (JSON bodies of mapped types keep System.Text.Json); `Create`
   exceptions surface as 500; the interface is available on .NET 10+ only (static abstract members).
2. **MOA029 severity.** Decided (fail early): an error under `PublishAot`/`PublishTrimmed`, like MOA027 and
   MOA028; the JIT warning about lost validation when the Request Delegate Generator runs stays a warning.
3. **Missing values.** Implemented as "optional settable members are assigned only when posted";
   optional `init`-only members are not supported conventionally (fallback). This avoids both
   exponential generation and double construction.
4. **Indexed object arrays.** Kept JIT-only through the fallback (MOA029), with no custom indexed binder.

## Warning inventory and remaining correctness work

The refreshed command was:

```powershell
dotnet build tests\MinimalOpenAPI.ValidationTests.Rdg\MinimalOpenAPI.ValidationTests.Rdg.csproj -c Release -p:EnableTrimAnalyzer=true -p:EnableAotAnalyzer=true -p:EmitCompilerGeneratedFiles=true -t:Rebuild
```

Counts below are unique complete IL warning lines in this deliberately broad project-reference
build, including different source locations/frameworks, not distinct root causes:

| Origin | Master baseline | Baseline increment | Validation follow-up | Interpretation |
| --- | ---: | ---: | ---: | --- |
| MOA runtime schema mapping | 2 | 0 | 0 | IL2026/IL3050 eliminated |
| MOA generated sources | 50 | 50 | 8 | Length warnings eliminated; remaining warnings are unintercepted library mappings. This fixture does not exercise problem wrappers |
| Handwritten/framework binding | 20 | 20 | 20 | Includes the original handwritten attribute constructors and library `MapPost` |
| Compiler-engine compatibility shim | 3 | 3 | 3 | IL2060/IL2065/IL3050 when global analyzers also analyze the runtime TFM; compiler implementation is not rooted in the tested native consumer |

This build succeeded with warnings; it is not a clean AOT certification result. The focused packed
native publishes are separately warning-free. Do not conflate an analyzer's compile-time dependency
with a rooted runtime dependency.

### Length and exact int64 constraints

`MinLengthAttribute` and `MaxLengthAttribute` constructors are annotated for reflection-based
`Count` lookup. The built-in `LengthAttribute` has the same limitation; it is not a drop-in warning
fix. The validation follow-up instead emits `StringLength` for strings and the small, editor-hidden
`CollectionLengthAttribute` for generated arrays and multipart file lists. Count access is through
`ICollection` or `IReadOnlyCollection<IFormFile>`, never reflection. Mapped values remain opaque, and
presence-aware optional projections and framework ordering are unchanged. Default messages and
attribute types change; CLR-name error keys remain. No warning suppression was added.

The initial baseline confirmed that changing only the attribute could not repair int64 precision:
bounds were already stored as `double?` in the parser model. Confirmed failures of the former double range:

| Authored range | Incorrectly accepted value |
| --- | --- |
| 9007199254740993..9007199254740993 | 9007199254740992 |
| 9223372036854775805..9223372036854775806 | 9223372036854775807 |
| -9223372036854775807..-9223372036854775806 | -9223372036854775808 |

The independent precision follow-up now retains lossless numeric literals in both parsers and schema
cloning, rounds fractional bounds inward without decimal/double rounding, and emits a small runtime
`Int64RangeAttribute`. `allOf` still accepts equivalent numeric spellings but detects formerly hidden
precision conflicts. Empty intersections with the `long` range reject supplied values without making
optional values required. The existing public `double?` properties remain unchanged.

The phase 5 continuation consolidated `int32` onto the same calculation. Previously the `int` path converted
`double` bounds with `(long)value`, truncating toward zero: `minimum: 1.5` emitted `Range(1, …)` and accepted
`1`, and `maximum: -1.5` accepted `-1`. Now one lossless calculation rounds inward and intersects with the
CLR type's range; non-empty `int` ranges keep the built-in `Range(int, int)` (trimming-safe, still read by
OpenAPI metadata providers), while empty `int` intersections (for example `0.1..0.9`, or bounds entirely
outside `int`) use `Int64RangeAttribute`'s empty range instead of `Range(double, double)` or a throwing
`Range(int, int)` with minimum above maximum. Generator tests cover positive/negative fractional bounds,
scientific notation, values one beyond each `int` limit, precision beyond `double`, extreme exponents, both
parsers and absent formats; the native gate posts `small` (`int32`, `1.5..10`), `negative` (no format,
`maximum: -1.5`) and `impossible` (`int32`, `0.1..0.9`).

Packed production package `0.0.0-phase5.int64` published warning-free to actual net10/net11 win-x64
native binaries using SDK 11.0.100/MSVC. Both binaries passed HTTP checks for valid exact bounds and
400 error dictionaries naming all four invalid fields (2^53, upper/lower long limits, and fractional
bounds), with six verified RDG interceptions. With validation disabled the same requests return 204.
The permanent Linux native gate contains the same assertions; the broader native matrix remains open.
The expanded package `0.0.0-phase5.validation` also published warning-free and executed on both Windows
targets, accepting valid string/array lengths and rejecting all four invalid length fields with their
validation error details. Absent optional arrays pass, and validation-disabled requests return 204.
The existing runtime/RDG multipart tests verify requiredness, repeated values and file-list constraints;
this is not yet a claim of complete native multipart certification.
Substring regular-expression semantics and the exclusions for Guid/date/enum CLR types remain intact.

### Framework reproduction: trimmed startup

A handwritten host with **no MinimalOpenAPI dependency** reproduces the packed consumer's startup
failure on the tested SDK/runtime packages:

```xml
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <EnableRequestDelegateGenerator>true</EnableRequestDelegateGenerator>
  </PropertyGroup>
</Project>
```

```csharp
var builder = WebApplication.CreateSlimBuilder(args);
var app = builder.Build();
app.MapGet("/ping", () => TypedResults.Text("pong"));
app.Run();
```

```powershell
dotnet publish -c Release -p:PublishTrimmed=true -r win-x64 --warnaserror
.\bin\Release\net10.0\win-x64\publish\Host.exe --urls http://127.0.0.1:5187
```

SDK 11.0.100 selected the .NET/ASP.NET Core runtime packs and ILLink tasks 10.0.15 for this target.
The publish output contains its trimmed `System.Private.CoreLib.dll`; this was not a trimmed library
loaded into an intentionally untrimmed host.
Publishing succeeds without warnings, but startup throws `TypeLoadException`: method
`GetEnumerator` in `System.Security.Cryptography.X509Certificates.X509Certificate2Collection`
does not have an implementation, from `KestrelConfigurationLoader.Reload`.
This is independently reproducible outside MOA; its precise framework/package cause and mitigation
are not yet established. An upstream runtime/linker report should include this reproduction and
the exact SDK/runtime/linker package versions. Do not treat superficially similar interface-trimming
issues as confirmation of the same root cause, or suppress warnings to claim it is resolved.

**Work package E, independently reproduced on Linux (linux-x64).** The same handwritten host fails identically
when published with `PublishTrimmed=true` (no MOA reference) in all tested combinations:

| SDK | TFM | ILLink tasks | Result |
|---|---|---|---|
| 11.0.100 | net10.0 | 10.0.15 | `TypeLoadException` (`X509Certificate2Collection.GetEnumerator`) from `KestrelConfigurationLoader.Reload` |
| 11.0.100 | net11.0 | 11.0.0 | same |
| 10.0.404 | net10.0 | 10.0.15 | same |

So it is not Windows-specific. Variations (net11.0, SDK 11.0.100):
- **Still fails:** `EnableRequestDelegateGenerator=false` (so not caused by RDG); `AddValidation()`; a form endpoint.
- **Starts:** `TrimMode=partial`; `WebApplication.CreateBuilder`; `AddAntiforgery()`, whose Data Protection
  dependencies happen to keep the interfaces. The certification application calls `AddAntiforgery()` and starts
  without a workaround.
- **Mitigation, verified:** `[DynamicDependency(DynamicallyAccessedMemberTypes.Interfaces, typeof(System.Collections.CollectionBase))]`
  on a method the application calls, with `--warnaserror` and no suppression.

`X509CertificateCollection` derives from `CollectionBase`. The behaviour, and the fact that this mitigation
works, are **consistent with** dotnet/runtime#135913 ("ILLink strips interfaces of an uninstantiated generic
base class while the derived class keeps them, causing TypeLoadException"; closed as completed by #135961 on
2026-10-29, milestone 10.0.x). That issue's reproduction uses a generic base and does not mention X509. A shared
root cause is **not established**, and no servicing release containing the fix was available to test (ILLink
10.0.15 and 11.0.0 still fail). No upstream issue was filed; the reproduction above is ready if the maintainer
wants one. Native AOT is unaffected. `tests/MinimalOpenAPI.NativeAotSmoke/TrimmedStartupWorkaround.cs` applies
the mitigation in the trimmed gate only (opt-in property), so the gate does not depend on the antiforgery coincidence.

## Work package E: warnings and AOT compatibility declaration

**Refreshed inventory** (same command as above, Linux, SDK 11.0.100, head of the certification branch: 19
unique IL warning lines, against 75 in the original master baseline):

| Origin | Lines | Notes |
|---|---:|---|
| MOA runtime | 0 | |
| MOA generated sources | 0 | was 8 (unintercepted library mappings): fixed by WP-B/WP-C |
| Compiler-engine shim (`src/MinimalOpenAPI/Engine/PreCompilationSupport.cs`) | 3 | IL2060/IL2065/IL3050, only when the analyzers inspect the runtime TFM; never rooted in an application (native publishes are warning-free). **0 after the runtime/generator split**: the runtime TFMs no longer compile it |
| Handwritten test code | 16 | `ValidationTests/Handwritten.cs` and the library's handwritten handlers (IL2026: reflection-annotated attributes and binding), test reflection (IL2075) |

No suppressions were added.

**`IsAotCompatible`: declared after the runtime/generator split (maintainer-approved).** Until then the
net10.0/net11.0 runtime assemblies compiled every source file, including the generator engine (and the public
`MinimalOpenApiGenerator` type), which is never used at run time; building them with `IsAotCompatible=true`
reported only the three shim warnings. The maintainer approved removing the compiler code from the runtime
assemblies, with no shims or type forwarding, in one package. The split (branch `feat/128-aot-runtime-split`):

- `src/MinimalOpenAPI` compiles `MinimalOpenApiGenerator.cs`, `Engine/`, `CodeGen/` and `Diagnostics/` only for
  netstandard2.0 (the analyzer), and `Runtime/` only for net10.0/net11.0 (conditional compile inputs). Roslyn,
  PolySharp, YamlDotNet and the parser projects are referenced only by the netstandard2.0 target.
- The runtime targets set `IsAotCompatible=true` and build with `--warnaserror` and no IL warnings, with no
  suppressions and no annotations of compiler code.
- The analyzer keeps its assembly name and contents, so the package layout, the targets (including
  project-reference development) and generated-file paths are unchanged. `lib/*/MinimalOpenAPI.dll` drops from
  about 480 KB to 43 KB and contains no generator, Roslyn or parser types; the nuspec still declares no
  package dependencies.
- The boundary is a durable packed-package assertion: `scripts/validate-package.sh` (CI and release) runs
  `scripts/check-package-assemblies.cs`, a metadata-only check (System.Reflection.Metadata, nothing loaded) that
  both `lib/` assemblies reference no Roslyn, parser or YamlDotNet assembly, contain no `MinimalOpenAPI.Generator*`
  type or `[Generator]`, keep the public runtime API (`ServiceCollectionExtensions` with `AddMinimalOpenApi`,
  `MapMinimalOpenApiEndpoints` and `MapOpenApiSchemas`, `IMinimalOpenApiFactory<,>`, `IHandlerArgument<>`,
  `MinimalOpenApiDocumentAttribute`, the schema endpoint records) and are marked trimmable; that the analyzer is
  the netstandard2.0 `MinimalOpenAPI` assembly declaring exactly `MinimalOpenAPI.Generator.MinimalOpenApiGenerator`;
  and that the nuspec has no package dependency and only the `Microsoft.AspNetCore.App` framework reference per
  runtime target. A package with the analyzer copied into `lib/net10.0` fails it.
- **Release decision (maintainer):** this ships in 1.2, not as a forced 2.0. The changelog says explicitly that
  references to the generator implementation type through `lib/` no longer compile, a technical packaging removal
  distinct from the supported runtime and handler API, which is unchanged.
- The generator test suites load the generator next to the runtime services that generated code calls, which
  two assemblies named `MinimalOpenAPI` cannot do in one process. They reference
  `tests/MinimalOpenAPI.Generator.TestAssembly`: the same compiler sources and Roslyn floor (4.11), built for
  netstandard2.0 as `MinimalOpenAPI.Generator`. (Before the split they used the net10.0/net11.0 build of the
  generator.)

The declaration describes the runtime assembly only, not the generated code of unsupported configurations
(MOA027/028/029).

## Work package F: certification matrix

All results below were reproduced in this environment (linux-x64, clang). They were first recorded with package
`0.0.0-phase5.d2` (f985648) and repeated with `1.2.0-preview.54` packed from the reconciled stack after the
maintainer decisions on #167–#169 (rows marked *updated*); CI repeats them on every PR.

| Configuration | Command | Result |
|---|---|---|
| Native AOT net10.0 / net11.0, SDK 11.0.100 | `scripts/smoke-test-native.sh <tfm> <dir> <port> <feed> native` | passed (*updated*): 14/14 generated mappings intercepted on SDK 11 (13 without unions, +1 handwritten); HTTP with and without an explicit `AddValidation()` call (net11.0 validates in both runs) |
| Trimmed CoreCLR net10.0 / net11.0, SDK 11.0.100 | `... trimmed` | passed: framework trimmed (CoreLib smaller than the runtime pack's), same HTTP checks |
| Native AOT net10.0, SDK 10.0.404 (Roslyn 5.9) | `MINIMALOPENAPI_SMOKE_SDK=10.0.404 ... native` | passed: 13/13 (no unions: C# 15 needs the .NET 11 SDK) |
| SDK 10.0.100 (Roslyn 5.0), PublishAot | manual | *updated*: the build fails with error MOA027 (single-phase generation cannot be intercepted); before the decision it was a warning plus framework IL2026/IL3050 on the unintercepted mappings. The SDK's ILCompiler 10.0.0 also fails NuGet audit (NU1903) |
| Library compiled by SDK 10.0.100, host on SDK 11.0.100 | `scripts/smoke-test-legacy-library.sh` | passed (*updated*): JIT host serves it; `PublishAot` of the host fails with error MOA028 naming the library and the legacy reason |
| Class-library layouts native (two full API libraries, Contracts/Endpoints split, host document) | `scripts/smoke-test-class-library.sh <dir> <port> native <tfm>` | passed (d2, net10.0; CI both TFMs) |
| Orchestration probe, SDK 10.0.100 / 10.0.404 / 11.0.100, default / opt-out / reflection-free | `scripts/generator-orchestration-probe.sh` | passed: interception and reflection-free JSON on 5.9+ only, MOA027 elsewhere |
| JIT, RDG on/off, two-phase and single phase, reflection-free | `dotnet test` (FormBindingTests(.Rdg), ValidationTests(.Rdg), ReflectionFreeJsonTests, ...) | passed |

**Re-run on the final stack head** (runtime/generator split merged with the maintainer decisions round, `ed93874`,
package `1.2.0-preview.56`, linux-x64, SDKs 10.0.100 / 10.0.404 / 11.0.100 installed, all runs serial):

| Configuration | Result |
|---|---|
| Native AOT net10.0 / net11.0, SDK 11.0.100 | passed: 14/14 generated mappings intercepted (+1 handwritten), 0 IL warnings, HTTP with and without an explicit `AddValidation()` call |
| Trimmed CoreCLR net10.0 / net11.0, SDK 11.0.100 | passed: 0 IL warnings, same HTTP checks |
| Native AOT net10.0, SDK 10.0.404 | passed: 13/13 (no unions) |
| Library compiled by SDK 10.0.100, host on SDK 11.0.100 | passed: JIT host serves it; `PublishAot` of the host fails with error MOA028 and the legacy reason |
| Class-library layouts: JIT, native net10.0 / net11.0, native with prebuilt libraries (net10.0) | passed: every endpoint-generating compilation verified separately (Catalog 2/2, Billing 1/1, Inventory.Api 1/1, Host 1/1) |
| Class-library layouts without `EnableRequestDelegateGenerator` in the libraries, native net10.0 / net11.0 | passed: the publish fails with error MOA028 for each of the three libraries |
| Orchestration probe, SDK 10.0.100 / 10.0.404 / 11.0.100 | passed: interceptors and reflection-free JSON on Roslyn 5.9+ only, MOA027 (a warning under JIT) elsewhere |
| `sample/SmokeTest` build (`--warnaserror`) and publish against the package | passed; the OpenAPI document is published |

**Functional coverage of the native/trimmed fixture** (`tests/MinimalOpenAPI.NativeAotSmoke`):
- **Parameters:** route, query (repeated array values) and required header binding.
- **Enums:** authored enum wire values in query, JSON and form.
- **JSON:** request and response bodies, inline and nested types, typed and untyped problems (`application/problem+json`).
- **Schema shapes:** `allOf` composition (with its base's validation constraint), `readOnly`/`writeOnly` projections in
  nested objects and in dictionary values (read-only members ignored in requests, write-only members omitted from
  responses), dictionary request members and a dictionary response.
- **Typed results:** seven result types, so a tail-nested `Results<…>`: a handler-returned `OkFile` (content type and
  download name checked), `Created`/`Accepted`/`Conflict` values, `NoContent`, and two typed problems.
- **Unions:** native union with discriminator (SDK 11).
- **Mapped CLR types:** with an application `JsonConverter`, with conventional construction, and with an explicit `IMinimalOpenApiFactory`.
- **Multipart:** nested form object, file collection, primitive array, repeated strings joined, malformed values rejected, required fields.
- **Antiforgery:** a token from a handwritten endpoint, and rejection without it.
- **Filters:** a route-group filter and an operation `Configure` filter.
- **Application JSON configuration:** a context inserted before `AddMinimalOpenApi()` and a resolver modifier after it.
- **Validation:** with and without an explicit `AddValidation()` call (exact int64/int32 ranges, string and collection
  lengths, `allOf` constraints, domain validation of mapped types); on net11.0 the generated registration validates
  both runs, on net10.0 only the run with the call.
- **Schema publishing.**

**Known, documented limitation (phase 4 behaviour, unchanged):** framework validation keys of nested multipart
fields use binding-model CLR names (`Meta_Title`).

**CI:** `smoke-test.yml` keeps the fast packed gate (native net10/net11, class-library native) and adds a
parallel `certification` job. It runs the trimmed runs, native on SDK 10.0.404, the legacy library and the
orchestration probe, and uploads the SDK/RID/publish/run logs as evidence, including the probe's pack log and
every consumer build and run log (a failed probe build also prints the end of its log in the job output).

**Not covered:** Windows (CI is Linux only; the earlier Windows evidence above remains previously reported).
Split generation under Native AOT beyond the Contracts/Endpoints layout is optional and not certified separately.

## Work package A: maintainer decision checkpoint

**Historical (superseded by work package D, which implemented the approved factory).** The following was a proposal.

### Confirmed two-phase feasibility

A disposable generator compiled against Roslyn 4.11, using the production adaptive registration
shim, emitted a form-input model, endpoint map and partial construction declaration early. Its
regular phase inspected the consumer type and emitted the object initializer implementation.

Actual native net10/net11 execution constructed a source-declared class with required mutable
and init-only properties. A second native net11 probe used the same class from a referenced
assembly and selected the construction strategy during regular compilation. Authored dotted form
names bound, and short input was rejected by framework validation before the endpoint delegate.

A separate probe made a setter inaccessible. A partial strategy selector then chose a regular-phase
legacy complex-form mapping instead. Ordinary JIT returned the existing initialized member and the
successfully bound CLR-named property. That fallback produced IL2026/IL3050 as expected; it is not
an AOT fallback. Supported construction had an empty legacy implementation and published natively
with warnings treated as errors.

These probes establish the orchestration seam, not a complete construction implementation. They
do not establish factory failure caching, all nullability/default combinations, indexed binding or
all library layouts.

### Recommended strategy selection

1. Contract-derived, early field-level binding, independent of domain type symbols.
2. Regular compilation first checks an optional explicit factory implementation.
3. Otherwise construct conventionally only when an accessible parameterless constructor and
   unambiguously matched writable/init-only members satisfy every authored assignment, nullable
   conversion and C# required-member obligation. Include inherited required members and accessibility
   from the generated assembly; do not assume public getters imply writable properties.
4. Preserve complex-form JIT behavior when this cannot be proven safe; report why. With Native AOT
   requested, report an actionable compile-time error rather than emitting a live reflective fallback.

The early mapping can call partial construction/strategy declarations. A regular-phase partial
legacy-map method keeps reflective calls out of supported native builds. Older compiler hosts need
the equivalent single-phase implementation, retaining JIT behavior and MOA027; they must not be
advertised as Native AOT capable.

### Input representation and factory proposal

Putting a generated endpoint input type in a domain type's static factory signature creates
unnecessary endpoint coupling. Moving it to generated Contracts is better for same-project types,
but can create a dependency cycle: Contracts references the mapped domain assembly, while the domain
assembly would have to reference Contracts to implement the factory.

Recommended escape hatch: a consumer-owned, strongly typed input DTO, discovered through a generic
interface on the mapped type. MOA generates its transport input early and a **contract-checked adapter**
to the consumer input during regular compilation. No factory type or extra MSBuild metadata is needed.
Provisional shape, with names and class-only scope still subject to approval:

```csharp
public interface IMinimalOpenApiFormFactory<TSelf, TInput>
    where TSelf : class, IMinimalOpenApiFormFactory<TSelf, TInput>
{
    static abstract bool TryCreate(
        TInput input,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out TSelf? value,
        out string? error);
}
```

The input DTO must itself be constructible by checked convention; it is not an untyped property bag.
The authored contract determines supplied fields and their types. Ordinary compatible POCOs implement
nothing. An immutable type controls construction through `TryCreate`; third-party types that cannot
implement the interface need a compatible conventional surface or remain JIT-only.

Alternative requiring approval: use a generated Contracts input directly in the interface signature,
accepting the referenced-domain dependency-cycle limitation. A project-configured external factory
type and reflection-based member construction are rejected alternatives.

### Compatibility and missing values

The existing mapped-complex path binds CLR names and may leave constructor/property defaults intact.
The proposed contract path binds authored names and supplies contract-derived absence/default values.
It must not silently assign a different member or guess around incompatible nullability. Members
outside the authored contract are not assigned; required CLR members absent from the contract must
be satisfied by a valid constructor or the type is unsupported.

For init-only properties, preserving arbitrary initializer values only when a field is omitted is
not generally expressible as a simple object initializer without branching over field subsets or
constructing extra instances. Do not add exponential generation or double-constructor side effects.
Approve an explicit contract-authoritative missing-value rule, with factories for custom defaults,
or retain the compatibility fallback for those shapes. This is an intentional compatibility decision.

Each occurrence must bind/cache by its **full form path**, not just its schema component. Optional
objects absent from successfully bound known leaves remain absent; unknown nested keys must not
manufacture a required mapped object. Preserve optional-collection presence checks, repeated scalar
rejection, string joining and collision-safe generated names.

### Arrays and mapped collections are separate problems

A handwritten, MOA-free endpoint binding an envelope with `Address[]` reproduces RDG003 and
IL2026/IL3050 on both frameworks. Indexed `Addresses[0].Street` / `[1].Street` works under its complex
JIT mapper, but no RDG interception is generated for it.

A separate handwritten endpoint binds `int[]` field values through the framework, then fills a
`List<int>` subclass. This binds repeated primitive values successfully on net10/net11 and is
intercepted by RDG. Thus primitive mapped collections can use an underlying framework-bound array
plus separately checked collection construction; they do not require indexed object binding.

Recommended first supported shapes: ordinary mapped objects with supported scalar/nested leaves,
and compatible primitive collection mappings (including checked `List<T>` subclasses). Exact
collection-construction rules, constructor defaults and invariant-bearing subclasses still need tests.
Nested supported objects reuse the same construction seam; optional nested objects retain presence
semantics. Multiple documents must keep their transport models and path-specific caches independent.

For indexed arrays/collections of mapped objects, retain JIT compatibility and issue an explicit
Native AOT diagnostic until a suitable framework compile-time binding solution is demonstrated.
Generating object initializers alone cannot solve indexed binding. A new MOA indexed-form binder
would be a separate architectural decision, not a hidden extension of the construction factory.

### Validation and failure semantics to implement

- Antiforgery precedes binding; ASP.NET Core binds and optionally validates the authored semantic input.
- Keep the phase 4 order: framework validation, route-group filters, MOA's required-field filter,
  operation `Configure` filters, then handler. Do not add conditional validation wrappers or reorder filters.
- A factory's `false` result becomes a 400 validation problem keyed by the full authored object path.
  Exceptions are implementation failures, not a reason to blanket-catch arbitrary exceptions as client errors.
- Construct each mapped value once per request/path, caching success or the failure to be returned by
  MOA's filter. A route-group filter calling `GetHandlerArgument<T>` can request projection before that
  filter, so caching/error projection must be designed and tested explicitly. The feasibility probe
  does **not** solve that ordering edge case.
- Contract constraints belong on the early transport input. Do not promise that arbitrary annotations
  on a late-created domain object/factory input are executed by ASP.NET Core's validation generator.

**Approval requested before finalizing:** the consumer-owned factory input/interface shape, explicit
contract-authoritative missing-value behavior, and keeping indexed object collections JIT-only with
an AOT error rather than introducing a custom binder.

## Remaining production sequence

The small warning fixes ship together with their focused native regression gate so their correctness
is measured against an actual packed native consumer from the start. This is a prerequisite increment,
not the complete work packages B or C.

Keep mapped construction in a dedicated PR after its design is approved. No maintainer response was
available at the requested checkpoint; that is not approval of the factory proposal. Independent
validation/warning fixes can proceed without finalizing that API. Still required:

- Factory escape hatch (convention, fallback and MOA029 are implemented by work package D).
- Full-matrix validation certification beyond the focused exact-int64/string/array gate.
- Native Contracts/Endpoints, `Generate="Both"` library and multiple-library host certification;
  RDG must run in the projects compiling mappings, independently of the host's property values.
- Native enums/unions, file/array behavior (constructed mapped multipart is covered by work package D), antiforgery, filters, custom JSON options,
  all supported compiler hosts and trimmed execution.
- Resolve/report package/framework blockers above, then green CI on the latest production PR heads.

Library-hosted validation is covered by work package C below: host `AddValidation()` alone does
not validate endpoints mapped in another assembly, including handwritten equivalents. Existing path,
referenced-component and unimplemented JSON Schema validation limitations remain out of scope unless
they invalidate a certified capability. No global suppression, release, merge, or experimental PR
closure is authorized by this checkpoint.
