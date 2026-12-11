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
| MOA027 | A `PublishAot`/`EnableRequestDelegateGenerator` build whose generated code other source generators cannot see: build with the .NET SDK 10.0.400 or later (or the .NET 11 SDK), or remove `MinimalOpenApiPreCompilation=false`. This does not make the application Native AOT compatible; MinimalOpenAPI does not support Native AOT yet. |
| MOA031 | On .NET 10 with two-phase generation, add one `AddValidation()` call in the project that maps the endpoints. For a class library, put it in a method the host calls. If the app validates with its own stack instead, set `MinimalOpenApiValidationRegistration=false` in that project. |
| MOA032 | On .NET 10, keep only one `AddValidation()` call site per project. |
| MOA033 | `AddValidation()` cannot see generated endpoints in a single-phase build. Use a compiler that supports two-phase generation and remove `MinimalOpenApiPreCompilation=false`, or set `MinimalOpenApiValidationRegistration=false` if the app does not rely on ASP.NET Core validation. |
| MOA034 | Invalid or unsupported referenced query/header/cookie default: match the schema's scalar type and supported constraints, and use the authored string wire value for a generated enum. Alternatively, remove the default and handle omission in application code. |
| MOA035 | Unsupported cookie schema: use a scalar cookie parameter, a generated string enum, or a scalar schema mapped to a CLR type with a public static `TryParse(string, IFormatProvider, out T)` method. |

Other MOA diagnostics are documented in the [architecture guide](https://github.com/Kralizek/MinimalOpenApi/blob/master/docs/architecture.md); this quick table intentionally focuses on consumer actions rather than guessing remaining codes. Missing types often mean a failed generator run, a wrong document path or namespace, or a signature changed after regeneration.

Validate with `dotnet build --warnaserror`, application tests and endpoint smoke tests. Verify response status and body as well as the generated C# signature.
