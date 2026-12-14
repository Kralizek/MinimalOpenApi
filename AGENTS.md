# AGENTS.md — Coding-agent guide for MinimalOpenAPI

This file is the operational reference for automated coding agents working in this repository.
It is not a replacement for [`README.md`](README.md) or [`CONTRIBUTING.md`](CONTRIBUTING.md) — read those first for background.

---

**Audience separation:** This file is for agents modifying the MinimalOpenAPI repository. For agents using MinimalOpenAPI in another application, use [`skills/minimalopenapi/SKILL.md`](skills/minimalopenapi/SKILL.md) or [`docs/consumer-agents.md`](docs/consumer-agents.md). Keep these resources in sync when consumer APIs change.

## 1. Repository purpose

MinimalOpenAPI is a **contract-first** OpenAPI framework for ASP.NET Core Minimal APIs.
You author an OpenAPI YAML or JSON spec; a Roslyn incremental source generator reads it at build time and emits DTO records, abstract handler base classes, DI registration, and endpoint mapping.
The developer only implements the business logic.

See [`docs/architecture.md`](docs/architecture.md) for a full design walk-through.

---

## 2. Repository layout

```
src/
  MinimalOpenAPI/               ← NuGet entry point: analyzer (netstandard2.0) and Runtime/ services (net10.0/net11.0)
  MinimalOpenAPI.Abstractions/  ← OpenAPI document model + IOpenApiParser interface
  MinimalOpenAPI.Parser.Yaml/   ← YAML parser (IOpenApiParser implementation)
  MinimalOpenAPI.Parser.Json/   ← JSON parser (IOpenApiParser implementation)
tests/
  MinimalOpenAPI.Generator.Tests/   ← Roslyn driver tests; feed fixtures to the generator
  MinimalOpenAPI.Runtime.Tests/     ← unit tests for runtime services
  MinimalOpenAPI.IntegrationTests/  ← WebApplicationFactory end-to-end tests
  MinimalOpenAPI.EnumIntegrationTests/ ← generated enums, unions and binding over HTTP on net10.0 + net11.0
  MinimalOpenAPI.FormBindingTests/  ← multipart binding, required fields and antiforgery over HTTP (runtime binder)
  MinimalOpenAPI.FormBindingTests.Rdg/ ← the same tests with the Request Delegate Generator enabled
  MinimalOpenAPI.ValidationTests/   ← AddValidation() on generated endpoints vs handwritten ones (net10.0 + net11.0)
  MinimalOpenAPI.ValidationTests.Rdg/ ← the same tests with the Request Delegate Generator enabled
  MinimalOpenAPI.ValidationTests.Library/ ← endpoints mapped in a class library (not validated by the host)
  MinimalOpenAPI.Generator.PreCompilationTests/ ← the generator suite again on Roslyn 5.9 (two-phase generation), plus two-phase tests
  MinimalOpenAPI.Generator.TestAssembly/ ← compiler sources built as MinimalOpenAPI.Generator for the generator suites
  MinimalOpenAPI.ReflectionFreeJsonTests/ ← payloads over HTTP with reflection-based JSON disabled: generated JSON contexts only
  MinimalOpenAPI.ConsumerTests/     ← direct handler unit tests from a separate assembly (no host) on net10.0 + net11.0,
                                       and the handler-facing API baseline (ApiBaseline/handler-facing-api.txt)
sample/
  SmokeTest/           ← CI/package-consumption sample; validates the packed NuGet artifact
  ClassLibrarySmokeTest/ ← CI/package-consumption sample for contracts in class libraries + a separate host
  ClassLibrary/        ← contracts and handlers in class libraries consumed by a separate web host,
                           including a document split into Contracts / Endpoints libraries with host handlers
  BasicTodo/           ← recommended learning starting point; minimal contract-first Todo API
  SchemaPublishing/    ← demonstrates PublishAs, MapOpenApiSchemas(), and Swagger UI wiring
  Parameters/          ← demonstrates all parameter kinds (path, query, header, cookie, component $ref)
  SchemaShapes/        ← demonstrates DTO shapes (enums, allOf, readOnly/writeOnly, additionalProperties)
  ResponseResults/     ← demonstrates typed result and problem wrapper types
  GeneratedFiles/      ← demonstrates EmitCompilerGeneratedFiles to inspect generated output
  MultipartNested/     ← multipart form fields and nested objects
  TypeReuse/           ← existing CLR types for component schemas (MinimalOpenApiType) and JSON converters
  UnionsAndEnums/      ← native schema unions and generated enums in handler signatures (net10.0 + net11.0)
  AuthenticatedUser/   ← the authenticated principal in handlers via IHttpContextAccessor + constructor injection
  ResponseResults/     ← typed response handling and middleware-owned statuses
docs/
  getting-started.md            ← consumer walkthrough from installation to a running endpoint
  configuration.md, class-libraries.md, type-reuse.md, enums.md, unions.md, multipart.md,
  validation.md, compiler-support.md, testing-handlers.md
                                ← consumer feature guides (the README links to them)
  schema-feature-roadmap.md     ← supported OpenAPI surface and deferred features
  consumer-agents.md            ← guide for agents using MinimalOpenAPI in other applications
  architecture.md               ← internals, data flow, design decisions, extensibility
  releasing.md                  ← versioning (MinVer / Git tags) and release process
.github/
  workflows/                    ← CI (ci.yml), formatting (format.yml) and publish (publish.yml) pipelines
  ISSUE_TEMPLATE/               ← issue templates
  release-notes/                ← optional hand-written GitHub Release intros, one <version>.md per release
```

---

## 3. Before making changes

Depending on the task, inspect the relevant files before touching any code:

| Task type | Files to read first |
|-----------|---------------------|
| Generator change | `docs/architecture.md` §2–§9, `src/MinimalOpenAPI/`, `tests/MinimalOpenAPI.Generator.Tests/` |
| Runtime change | `docs/architecture.md` §4.2, `src/MinimalOpenAPI/Runtime/`, `tests/MinimalOpenAPI.Runtime.Tests/` |
| Parser change | `docs/architecture.md` §4.3–§4.5 and §10, `src/MinimalOpenAPI.Parser.Yaml/` or `.Json/` |
| Type-mapping change | `docs/architecture.md` §7, `src/MinimalOpenAPI/TypeMapper.cs` |
| Packaging / release | `docs/releasing.md`, `Directory.Build.props`, `Directory.Packages.props` |
| New feature | The relevant guide under `docs/`, `docs/schema-feature-roadmap.md`, `docs/architecture.md` |

---

## 4. Working rules

- **Keep PRs small and focused** — one logical change per PR.
- **No unrelated refactors** — fix only what the task requires.
- **Preserve the package split** unless the task explicitly requires restructuring.
- **Extend existing patterns** (e.g. new type-mapping entry in `TypeMapper`, new parser following the `IOpenApiParser` pattern) rather than inventing new ones.
- **Update docs and tests when behaviour changes** — if generated output changes, update generator test fixtures; if runtime behaviour changes, update runtime/integration tests; if public APIs change, update the relevant guide under `docs/` and XML docs.
- **Public API changes need extra care** — the project is post-1.0; follow SemVer and justify breaking changes.

---

## 5. Required validation before finishing

Run all three checks from the repository root before declaring work done:

```bash
# 1. Format validation
dotnet format --verify-no-changes

# 2. Build — warnings are treated as errors
dotnet build --warnaserror

# 3. All tests
dotnet test
```

For packaging or release changes, also validate locally:

```bash
dotnet pack --configuration Release --output /tmp/local-packages
unzip -l /tmp/local-packages/MinimalOpenAPI.*.nupkg
```

For source-generator or runtime behaviour changes, also run the sample app and exercise the relevant endpoints:

```bash
cd sample/BasicTodo
dotnet run
```

For source-generator changes, also run the smoke test to confirm the packed artifact works as a real NuGet consumer:

```bash
# 1. Pack into the artifacts/ directory that the smoke-test reads from
dotnet pack --configuration Release --output artifacts

# 2. Restore and build the smoke-test consumer (exercises the generator end-to-end)
dotnet restore sample/SmokeTest/SmokeTest.csproj
dotnet build sample/SmokeTest/SmokeTest.csproj --no-restore --configuration Release --warnaserror

# 3. Publish the smoke-test consumer (exercises the OpenAPI file publish targets)
dotnet publish sample/SmokeTest/SmokeTest.csproj --no-restore --configuration Release --output /tmp/smoketest-publish
# Verify the spec file was published at the expected path:
# Verify the spec file was published under the unique schema-id subdirectory:
find /tmp/smoketest-publish/openapi/schemas -name "openapi.yaml" | grep -q . && echo "OpenAPI spec published OK"

# 4. Class-library layout: build, publish and run the host against the packed package
bash scripts/smoke-test-class-library.sh
```

---

## 6. Task-specific guidance

### Source generator changes
- Cover the change with a new or updated generator test in `MinimalOpenAPI.Generator.Tests`.
- Also run `MinimalOpenAPI.IntegrationTests` to catch end-to-end regressions.
- Run the smoke test (pack + build `sample/SmokeTest`) to confirm the packed NuGet artifact still works as a real downstream consumer would experience it.
- If the handler-facing API of generated code changes (handler bases, their records and result wrappers, contracts, enums, unions), `MinimalOpenAPI.ConsumerTests` fails against `ApiBaseline/handler-facing-api.txt`. Treat that as a public API change: review it, then regenerate the baseline with `MINIMALOPENAPI_UPDATE_API_BASELINE=1 dotnet test tests/MinimalOpenAPI.ConsumerTests`. The baseline must be identical on every target framework and for every generator pipeline.
- Generator diagnostics live under `src/MinimalOpenAPI/Diagnostics/`; see `docs/architecture.md` §8 for the shipped IDs and their meanings.

### Runtime changes
- Cover the change with a new or updated test in `MinimalOpenAPI.Runtime.Tests`.
- If the startup hook (`[ModuleInitializer]`) or `MapMinimalOpenApiEndpoints` behaviour changes, run integration tests too.

### Parser changes
- Each parser (`Parser.Yaml`, `Parser.Json`) is an independent `IOpenApiParser` implementation.
- Adding a new format: follow `docs/architecture.md` §10 exactly — new project, implement `IOpenApiParser`, add the DLL as an `<Analyzer>` in `MinimalOpenAPI.targets`, extend `SelectParser`.

### Packaging / release changes
- Follow `docs/releasing.md` for tag naming, changelog updates, and the publish workflow.
- Validate package metadata locally with `dotnet pack` before pushing.

### Public API changes
- Document them in the relevant consumer guide under `docs/` (usage examples, limitations), or add a new guide when no existing one fits.
- Keep `README.md` an introduction: a new feature gets at most a one-line entry in its **Features** list and, for a new guide, a row in its **Documentation** table. Do not add reference material to it.
- Add XML doc comments to new public members.
- Consider backward compatibility — since `1.0.0` has shipped, follow SemVer for breaking changes. Describe consumer-visible changes under `Unreleased` without rewriting published release sections.

### Changelog policy

The changelog describes the **consumer-visible public surface** of the package. Published release sections must be preserved, while unreleased content may be curated.
The project is post-1.0.0: curate the `## Unreleased` section for upcoming changes, and preserve published release sections as historical records.

**Before touching `CHANGELOG.md`, ask two questions in order:**

1. **Is the change visible to package consumers?** If not, skip the changelog entirely.
2. **Is the change already represented by an existing entry?** If so, update or rewrite that entry instead of adding a new one.

**Do not add changelog items for:**
- documentation-only changes
- CI/CD or workflow changes
- test-only changes
- refactorings with no consumer-visible effect
- internal implementation cleanup
- repository structure changes with no consumer impact
- dependency updates that do not affect consumers

**Add a new changelog item only when** the change introduces a genuinely new consumer-visible capability or behavior that is not already represented by an existing entry.

---

## 7. Completion checklist

Before closing the task, confirm all of the following:

- [ ] `dotnet format --verify-no-changes` passes
- [ ] `dotnet build --warnaserror` passes with zero warnings
- [ ] `dotnet test` — all tests pass
- [ ] New behaviour is covered by tests (generator tests, runtime tests, or integration tests as appropriate)
- [ ] The relevant `docs/` guides and XML doc comments are updated if public behaviour changed; `README.md` only links to them
- [ ] `CHANGELOG.md` updated only if the change is consumer-visible and not already represented by an existing entry (see changelog policy in §6)
- [ ] `dotnet pack` output looks correct for packaging/release changes
- [ ] Sample app runs and the relevant endpoints work for generator/runtime changes
- [ ] No unrelated files are modified
