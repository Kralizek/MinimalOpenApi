---
name: minimalopenapi
description: Build contract-first ASP.NET Core Minimal APIs with MinimalOpenAPI and migrate existing code-first ASP.NET Core APIs while preserving HTTP compatibility; covers generated handlers, schema design, response ownership, and diagnostics.
---

# MinimalOpenAPI consumer skill

Use this skill when a project references `MinimalOpenAPI`, asks to implement a contract-first ASP.NET Core Minimal API, or needs to migrate an existing code-first ASP.NET Core API. This is **consumer guidance**, not instructions for changing the MinimalOpenAPI generator repository.

## Workflow

1. Inspect the application's existing package version, target framework, OpenAPI documents, and route/DI registration before making changes. If migrating from code-first, follow the [migration playbook](references/migration.md) and establish baseline HTTP behavior before replacing endpoints. Require `net10.0` or `net11.0` and OpenAPI 3.0/3.1 YAML or JSON; two-phase generation (framework validation, generated JSON contexts) needs the .NET SDK 10.0.400+ or the .NET 11 SDK; see [configuration](references/configuration.md).
2. Use the **single** `MinimalOpenAPI` NuGet package. For new projects select the current stable version (1.2.0 or later for this guidance); never pick a prerelease unless asked, and do not mechanically install an example's historical version. Preserve the chosen version when editing an existing application unless an upgrade is requested.
3. Edit the authored OpenAPI contract first. Give each operation a unique `operationId`, then register the document using an `<OpenApi Include="..." />` MSBuild item.
4. For new endpoints, prefer inline request/response schemas (including nested objects and inline array items) when each endpoint should evolve independently. Use `components/schemas` for **any intentionally shared contract**, whether business-level or transport-level. During migration preserve existing named schemas and deliberate cross-operation reuse; do not mechanically inline them. Semantic ownership and intended coupling matter more than schema category; see [generated types](references/generated-types.md).
5. Check [unsupported and partial OpenAPI constructs](references/feature-support.md) before using polymorphism, unusual media types, or advanced binding features. Never silently alter the contract to hide an unsupported construct.
6. Build to inspect generated types and `HandleAsync` signatures. Do not guess names or signatures and never edit generated C#.
7. Implement one concrete `<OperationId>EndpointBase` per operation. Register `builder.Services.AddMinimalOpenApi()` and `app.MapMinimalOpenApiEndpoints()` once; do not duplicate routes or register generated handlers manually. On .NET 10 add `builder.Services.AddValidation()` once per endpoint-generating project. Handlers receive services, including `IHttpContextAccessor` for the authenticated user, through constructor injection; map standard Problem Details schemas to ASP.NET Core's types. See [configuration](references/configuration.md).
8. Separate contract responses (every HTTP status a caller may observe) from **handler-owned** responses. Before filtering, identify which layer actually produces each status; see [response handling](references/response-handling.md).
9. Use generated `<OperationId>EndpointConfigurationBase` for operation-specific routing policies and the `RouteGroupBuilder` returned by `MapMinimalOpenApiEndpoints()` only for policies intended for **all** generated operations. Check configuration lifetime, mapping-time execution, and necessary application services in [endpoint configuration](references/endpoint-configuration.md). Rebuild and address all generator diagnostics before considering work complete.
10. Validate the built application and exercise affected endpoints. See the [repository samples](https://github.com/Kralizek/MinimalOpenApi/blob/master/sample/README.md) for additional concrete shapes (optional; bundled references contain the essential guidance).

## Load only what is needed

- [Configuration and installation](references/configuration.md) — SDK requirements, MSBuild metadata, multiple documents, validation registration, CLR and Problem Details mappings, authenticated user access, generated-code inspection, publishing and wiring.
- [Endpoint configuration](references/endpoint-configuration.md) — per-operation hooks, global route-group policies, mapping-time behavior, lifetimes and middleware responsibilities.
- [Generated types](references/generated-types.md) — inline and nested schemas, binding, responses, forms, directional schemas, namespaces.
- [Feature support and limitations](references/feature-support.md) — unsupported OpenAPI constructs and partial runtime support.
- [Response handling](references/response-handling.md) — filtering, middleware ownership, and nested `Results<>`.
- [Diagnostics](references/diagnostics.md) — troubleshooting generator diagnostics.
- [Migration from code-first](references/migration.md) — inventory and preserve externally visible HTTP behavior while adopting MOA incrementally.
- [Migration between MOA versions](references/version-migration.md) — upgrading from 1.0 to 1.1 and from 1.1 to 1.2, and avoiding outdated assumptions.

## Hard constraints

- The OpenAPI document remains the API contract; generated C# is not the source of truth.
- Handler filtering **never removes** authored contract responses or generated endpoint metadata.
- Do not replace `oneOf`/`anyOf` with `allOf` or discard unsupported semantics without an explicit design decision.
- Do not suppress diagnostics, replace generated models with guesses, or add parallel manual routes to bypass a build problem.
- Do not filter a status merely to shorten a result union: only filter statuses truly produced outside the handler.
- Do not claim compilation or runtime behavior was verified until the relevant build and tests have completed.
