# Moving an application or an agent workflow between MinimalOpenAPI versions

Upgrade one minor version at a time and rebuild after each step. Do not silently change versions as a side effect of feature development.

## 1.1 to 1.2

1. Generated enums now read and write the OpenAPI document's values (`"in-transit"`, not `"InTransit"`) in JSON and in route, query, header, cookie and form inputs. Integers are no longer read as ordinals. Handlers compile unchanged, but API clients and tests that send or expect C# member names or numbers must be updated. See [generated enums](https://github.com/Kralizek/MinimalOpenApi/blob/master/docs/enums.md#migrating).
2. `multipart/form-data` fields bind by their authored names (`display-name`, not `DisplayName`). Empty or malformed non-string values and repeated single values now return 400. Check clients that post C# spellings.
3. Endpoint filters of operations with enum or multipart inputs see binding types instead of the generated records. Read arguments with `context.GetHandlerArgument<T>(index)` (namespace `MinimalOpenAPI`) instead of casting `context.Arguments`.
4. On .NET 11 with two-phase generation, endpoint projects register request validation automatically, so previously accepted invalid requests can return 400. Opt out per project only with an explicit decision: `<MinimalOpenApiValidationRegistration>false</MinimalOpenApiValidationRegistration>`. On .NET 10, call `AddValidation()` once in each assembly that maps endpoints; MOA031–MOA033 report missing, duplicate or ineffective registrations. An app that validates with its own stack (for example FluentValidation) sets `MinimalOpenApiValidationRegistration=false` instead, which also silences MOA031/MOA033. Set it before moving such an app to .NET 11: no diagnostic reports the automatic registration there, and the generated constraints would reject requests before the app's own validation runs, so 400 bodies change (framework messages and C# property keys) without a warning.
5. Pure `$ref` aliases of enum components and nullable reference wrappers (`nullable` with a single `allOf` in 3.0, `anyOf` with `type: 'null'` in 3.1) now use the referenced type. Replace generated alias or wrapper record types in handler code with the referenced type the build reports.
6. Cookie parameters now bind from the authored cookie name. Remove application code that read them from `HttpContext` only as a workaround, and fix MOA035 for unsupported cookie schemas.
7. Supported `oneOf`/`anyOf` schemas generate native unions. They need the .NET 11 SDK and C# 15, and on `net10.0` an explicit `System.Text.Json` 11 package reference (MOA026). Fix MOA025 for unsupported shapes; do not replace the composition with `allOf`.
8. Two-phase generation needs the .NET SDK 10.0.400 or later. MOA027 reports projects with `PublishAot` or `EnableRequestDelegateGenerator` that generate in one phase. Native AOT and trimming are not supported in 1.2.
9. New error diagnostics (MOA019, MOA034, MOA035 and others) can fail builds that previously succeeded. Repair the contract or item metadata instead of suppressing them.
10. Problem Details: `<MinimalOpenApiType>` mappings to `Microsoft.AspNetCore.Mvc.ProblemDetails` or `Microsoft.AspNetCore.Http.HttpValidationProblemDetails` now apply to every `application/problem+json` result wrapper. Replace generated problem records and adapters with the mapped type where the build reports it. When the application calls `AddProblemDetails()`, those wrappers are written through `IProblemDetailsService`: responses gain `type`/`title` defaults, `traceId` and `CustomizeProblemDetails` changes. Remove manual enrichment that duplicated them. Without `AddProblemDetails()`, nothing changes on the wire.
11. Run the application's build and tests, then exercise enum, multipart, cookie, Problem Details and validation behavior over HTTP.

Reference [1.2 release notes](https://github.com/Kralizek/MinimalOpenApi/blob/master/CHANGELOG.md#120).

## 1.0 to 1.1

1. Read the installed package version and existing handler signatures before upgrading. Do not silently change versions as a side effect of feature development.
2. Compare the authored contract against the application's actual middleware and handlers. Keep every observable status in the OpenAPI responses.
3. Use `OpenApi.ExcludeStatusCodesFromHandlers` and `MinimalOpenApiHandler` with `Include`, optional/required `OpenApiFile`, `IncludeStatusCodes`, and `ExcludeStatusCodes` to model response ownership.
4. Generated handlers may change signature after response filtering. Rebuild, inspect generated source and update overrides.
5. Operations with more than six distinct effective result types use nested `Results<...>` (not `IResult` simply due to generic arity); implement conversions following the generated signature.
6. New MOA015, MOA016 and MOA017 diagnostics catch invalid handler-response configuration, duplicate operation IDs and unsupported/unresolved schema references. Repair the contract or item metadata.
7. Run the application's build/tests and exercise responses produced by middleware separately from business-handler responses.

Reference [1.1 release notes](https://github.com/Kralizek/MinimalOpenApi/blob/master/CHANGELOG.md#110) and [consumer guide](https://github.com/Kralizek/MinimalOpenApi/blob/master/docs/consumer-agents.md). No generated file should be hand-edited during migration.
