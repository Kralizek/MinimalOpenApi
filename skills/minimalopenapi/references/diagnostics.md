# Build diagnostics and corrective action

Run `dotnet build` after modifying the OpenAPI contract or MSBuild metadata. Do not paper over generator errors by writing competing manual DTOs or endpoints.

| Diagnostic | Meaning / next check |
| --- | --- |
| MOA001 | Missing concrete handler: implement the generated endpoint base, in the declaring project or in any project referencing it. Libraries do not report it; the application reports it when no project implements a library's handler. |
| MOA002 | Multiple concrete handlers: keep one implementation per operation, across all projects (the declaring library, handler libraries and the host). |
| MOA003 | Multiple concrete endpoint configurations: keep one, across all projects. |
| MOA004 | OpenAPI parse error: validate YAML/JSON and contract. |
| MOA008 | Invalid/unresolved parameter `$ref`: check `components/parameters`. |
| MOA009 | Duplicate generated document namespace: use distinct `Namespace` metadata. |
| MOA010 | Invalid read/write setting: choose `Ignore`, `Auto`, or `Split`. |
| MOA011 | Unsupported multipart form shape: avoid arrays of objects or dictionaries. |
| MOA012–MOA014 | Generated-name collision: correct conflicting OpenAPI identifiers. |
| MOA015 | Invalid handler-response item: verify `OpenApiFile`, operation `Include`, declared status codes and precedence. |
| MOA016 | Duplicate `operationId`: assign unique operation IDs in the contract. |
| MOA017 | Unresolved/unsupported schema `$ref`: use supported local component references and fix the contract. |
| MOA018 | Response declares only unsupported media types (for example `text/plain` or `application/xml`): the generated result has no body. Do not drop the response from the contract; use a supported media type or accept the body-less result. |
| MOA019 | Unresolved/unsupported response `$ref`: reference a response declared under `components/responses` in the same document (chains are fine; external or cyclic references are not). |
| MOA020 | `Generate="Endpoints"` without contracts: reference exactly one project that generates `Contracts` for the same document, or add `Contracts` to `Generate`. |
| MOA021 | Referenced contracts generated from a different version of the document or a different `ReadWriteSchemaHandling`: point both `<OpenApi>` items at the same file with the same settings and rebuild. |
| MOA022 | Invalid `Generate` value: use `Contracts`, `Endpoints`, or `Contracts;Endpoints`. |
| MOA023 | Invalid `MinimalOpenApiType` item: set `Include` to an existing component schema name and `ClrType`; set `OpenApiFile` when several documents are configured; map each schema once per document. |
| MOA024 | `ClrType` of a `MinimalOpenApiType` cannot be resolved: use the namespace-qualified metadata name (nested types use `+`) of a public, non-generic type in this project or a referenced assembly; disambiguate types declared in several assemblies. With the .NET SDK 10.0.400 or later, compiler errors for the missing type can accompany it; fixing the `ClrType` fixes both. |
| MOA025 | Unsupported schema union: check the schema/operation path, case classification, and whether the union is used in a supported JSON payload. |
| MOA026 | Missing System.Text.Json union API: add a System.Text.Json 11 or later package reference on .NET 10, or target .NET 11 or later. |
| MOA027 | Generated code other source generators cannot see (single-phase generation). Error with `PublishAot`/`PublishTrimmed`, warning for a JIT build with `EnableRequestDelegateGenerator=true`: build with the .NET SDK 10.0.400 or later (or the .NET 11 SDK), or remove `MinimalOpenApiPreCompilation=false`. Fixing it does not by itself make the application Native AOT compatible. |
| MOA028 | Error: a `PublishAot`/`PublishTrimmed` host references a class library whose endpoints were not intercepted by the Request Delegate Generator. Set `<EnableRequestDelegateGenerator>true</EnableRequestDelegateGenerator>` in that library's own project (the host's setting does not reach it; MinimalOpenAPI never enables it), build it with the .NET SDK 10.0.400 or later (or the .NET 11 SDK), and remove `MinimalOpenApiPreCompilation=false` from it. If the message says the compatibility is unknown, the library was built by an earlier MinimalOpenAPI release: rebuild it with the current one. |
| MOA029 | Error: a `PublishAot`/`PublishTrimmed` project has a multipart operation bound by the framework's reflection-based complex form mapper: a field's mapped CLR type cannot be constructed from its schema (the message names why), or the form has an array of objects, a dictionary or `allOf`. Give the mapped type an accessible constructor and an assignable member of the same name and compatible type for each schema property (optional members settable, neither `init`-only nor C# `required`), or implement `IMinimalOpenApiFactory<TSelf, TInput>` with the generated `{Schema}FactoryInput`, or avoid those shapes in the form. The comment in `*.MappedForms.g.cs` says how each form is bound. A JIT project in which the Request Delegate Generator runs (`EnableRequestDelegateGenerator=true`, also in a class library) reports MOA029 as a warning, with a different message: the endpoint runs, but `AddValidation()` does not validate that operation; the same fixes apply. Without the Request Delegate Generator a JIT fallback is validated and not reported. |
| MOA030 | Error: a `PublishAot`/`PublishTrimmed` project that generates endpoints sets `EnableRequestDelegateGenerator=false`. Remove the setting or set it to `true`. |
| MOA031 | .NET 10: generated endpoints have validated request inputs but the project has no `AddValidation()` call site. Add one call in that project (a class library: an extension method the host calls). Suppress only if the constraints are intentionally not enforced. Not reported on .NET 11, where registration is automatic (or deliberately omitted with `MinimalOpenApiValidationRegistration=false`). |
| MOA032 | .NET 10: several `AddValidation()` call sites in one project fail ASP.NET Core's validation generator (CS8785). Keep one. |
| MOA033 | The project calls `AddValidation()` but MinimalOpenAPI generates in a single phase, so generated endpoints are not validated. Build with the .NET SDK 10.0.400 or later (or the .NET 11 SDK) and remove `MinimalOpenApiPreCompilation=false`; calling `AddValidation()` again does not help. |

MOA031–MOA033 are warnings. Under `TreatWarningsAsErrors`, fix the cause or suppress the specific code in the reporting project (`<NoWarn>$(NoWarn);MOA031</NoWarn>`) with a reason; do not suppress them globally.

Other MOA diagnostics are documented in the [architecture guide](https://github.com/Kralizek/MinimalOpenApi/blob/master/docs/architecture.md); this quick table intentionally focuses on consumer actions rather than guessing remaining codes. Missing types often mean a failed generator run, a wrong document path or namespace, or a signature changed after regeneration.

Validate with `dotnet build --warnaserror`, application tests and endpoint smoke tests. Verify response status and body as well as the generated C# signature.

For Native AOT investigations, distinguish `MOA027` (the compiler cannot expose generated source to other generators), framework `RDG003` (a particular binding shape was not intercepted; generated multipart mappings report `MOA029` instead), and IL trimming/dynamic-code diagnostics. A host setting RDG does not prove that mappings compiled in a referenced library were intercepted, and `IsAotCompatible` does not enable RDG. Verify generated interceptors in the project compiling those mappings, and execute the published native host. Do not globally suppress these warnings; see the [phase 5 checkpoint](https://github.com/Kralizek/MinimalOpenApi/blob/master/docs/native-aot-phase5.md).
