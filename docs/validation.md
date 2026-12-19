# Validation

MinimalOpenAPI translates the contract's `minLength`, `maxLength`, `pattern`, `minimum`, `maximum`, `minItems`, `maxItems`, scalar `const` (OpenAPI 3.1) and the `email` and `uri` formats into data annotations. With [two-phase generation](compiler-support.md), ASP.NET Core can enforce them, with or without the Request Delegate Generator.

On **.NET 10**, call `builder.Services.AddValidation()` once in each project that maps endpoints needing validation. A class library can expose an extension method containing its own call, and the host must invoke that method. A host's own call does not validate endpoints mapped by its libraries. Multiple call sites in one .NET 10 project cause the framework's validation generator to fail.

On **.NET 11**, each project that generates endpoints registers validation through `AddMinimalOpenApi()` automatically. This also covers handwritten endpoints mapped in that project. Explicit `AddValidation()` calls can coexist. Previously accepted invalid requests can now return HTTP 400. To opt out of generated registration in one project:

```xml
<MinimalOpenApiValidationRegistration>false</MinimalOpenApiValidationRegistration>
```

This does not remove validation attributes, suppress explicit `AddValidation()` calls, or affect other assemblies' registrations. Contracts-only projects do not register automatically.

**Validating with your own stack:** an application that validates requests another way (FluentValidation, endpoint filters, checks in the handler) and does not want ASP.NET Core validation for its generated endpoints sets the same property in each project that maps them:

```xml
<MinimalOpenApiValidationRegistration>false</MinimalOpenApiValidationRegistration>
```

On .NET 11 the project then has no generated registration, and on any framework it does not report MOA031 (.NET 10: no `AddValidation()` call site) or MOA033 (a call that single-phase generation cannot honour). MOA032 is still reported, because two `AddValidation()` call sites break ASP.NET Core's validation generator for every endpoint of the project, including handwritten ones. The generated data annotations stay on the contracts, where other libraries can read them.

Set the property before moving such an application to .NET 11. No diagnostic reports the automatic registration there: without the property, ASP.NET Core rejects requests that break the generated constraints before the application's own validation runs, so 400 responses carry framework messages and C# property keys instead of the application's errors.

When validation is enabled, ASP.NET Core answers violations with a validation problem (400) before the handler runs. This covers JSON request bodies, query, header and scalar cookie parameters, and multipart fields, including nested fields, arrays and file lists. Missing required multipart fields and malformed values are rejected by binding even without framework validation. A multipart request that is both incomplete and invalid may report the framework validation problem before the required-field check.

Omitted optional multipart and query/header arrays do not violate `minItems`. Handlers retain the same bound values (including an empty file list when no files were posted).

JSON DTO properties, multipart fields, and query, header and cookie parameters that reference scalar or collection components inherit the component's supported constraints, including through aliases. Components mapped to existing CLR types use the domain type's own validation metadata.

**Filter ordering:** the required-field check is always an endpoint filter, added when the endpoint is mapped, so filters added to the route group (for example `app.MapMinimalOpenApiEndpoints().AddEndpointFilter(...)`) run before it, as for a handwritten endpoint with its own filter: such a filter returning 401/403 takes precedence over missing fields. Filters added in an operation's `Configure` are added after the check and run after it. ASP.NET Core inserts its validation filter ahead of all endpoint filters, so with `AddValidation()` an invalid request is answered with a validation 400 before your filters run, exactly as for handwritten endpoints. Use ASP.NET Core authentication/authorization middleware for access control; middleware, antiforgery enforcement and parameter binding run before all of these.

Limitations:

- Single-phase generation (older compilers, or `MinimalOpenApiPreCompilation=false`): generated endpoints are not validated.
- Path parameter value constraints such as `minLength` and `minimum` are not translated. Existing route type constraints and route selection are unchanged.
- Framework validation error keys use C# property paths (for example `Name`, or `Details_Name` for the multipart field `details.name`). MinimalOpenAPI does not rewrite them; authored error paths are tracked in [#172](https://github.com/Kralizek/MinimalOpenApi/issues/172). The separate multipart required-field check uses authored wire names.
- Only the keywords above are translated: `exclusiveMinimum`, `exclusiveMaximum`, `multipleOf`, `uniqueItems`, scalar array-item constraints and dictionary key/value constraints are not translated. For header arrays, ASP.NET Core's comma splitting can discard empty elements before validation; MinimalOpenAPI preserves that binding convention. MinimalOpenAPI is not a JSON Schema validator.
- `pattern` matches anywhere in the value, as in OpenAPI (anchor it with `^` and `$` to match the whole value). Integer `minimum` and `maximum` are exact, including `int64` values beyond 2^53. Fractional integer bounds are rounded inward; if no value of the CLR type satisfies both bounds, validation rejects every supplied value. Generated validation uses `Int64RangeAttribute` for `int64` bounds and empty integer ranges, `StringLengthAttribute` for string lengths, and `CollectionLengthAttribute` for item counts. HTTP validation messages for these constraints may differ from earlier versions.
- Length and pattern constraints of `uuid`, `date`, `date-time` and enum strings are not enforced: these bind `Guid`, date and enum types, not the submitted text.
- A string, boolean, integer or number `const` in an OpenAPI 3.1 document becomes `[AllowedValues]` with a value of the member's CLR type. It is not translated in OpenAPI 3.0 documents (which do not define `const`), with `enum`, for `uuid`, `date`, `date-time` or `binary` strings, for untyped schemas, array items or path parameters, or next to `$ref`. Members whose CLR type is nullable also accept null, so an omitted optional value stays valid; a required nullable member therefore also accepts an explicit null. `const` generates no default or fixed value, and responses are not validated.

## .NET 10 builds on the .NET 11 runtime

The validation metadata that ASP.NET Core generates for a `net10.0` build that calls `AddValidation()` is bound to the .NET 10 validation types. .NET 11 changed those types, so on the .NET 11 runtime the metadata fails to load with a `TypeLoadException` (`Method 'TryGetValidatableTypeInfo' … does not have an implementation`). The error is raised when routing initializes. From then on, every routed request returns 500, including requests for the host's own endpoints. No build warning reports it. This is ASP.NET Core behaviour and occurs without MinimalOpenAPI ([#176](https://github.com/Kralizek/MinimalOpenApi/issues/176)).

| Configuration | Affected |
|---|---|
| An application compiled for the framework it runs on (`net10.0` on .NET 10, `net11.0` on .NET 11), including generated endpoints from the package | No |
| A `net10.0`-only class library or package that maps validated endpoints and calls `AddValidation()`, consumed by a `net11.0` host | Yes |
| A `net10.0` application run on .NET 11 through roll-forward (`DOTNET_ROLL_FORWARD=LatestMajor`, `--roll-forward`, `rollForward` in `runtimeconfig.json`) | Yes |

Libraries that map validated endpoints and support .NET 11 hosts must also target `net11.0`:

```xml
<TargetFrameworks>net10.0;net11.0</TargetFrameworks>
```

On .NET 11, `AddMinimalOpenApi()` registers the library's validation. The library's explicit call can therefore be limited to .NET 10; keeping it on both frameworks also works.

```csharp
public static IServiceCollection AddCatalogValidation(this IServiceCollection services)
{
#if NET10_0
    services.AddValidation();
#endif
    return services;
}
```

Do not avoid the error by skipping the library's `AddValidation()` call: the library's endpoints would then accept invalid requests. Retarget .NET 10 applications that use validation to `net11.0` instead of rolling them forward.

## Binding models

To implement validation, generated endpoints bind through binding models in `{Namespace}.Endpoints.MinimalOpenApiEndpointBindings`. They are public, so the validation generator sees them on every SDK, but hidden from IntelliSense and not meant to be used directly; handlers receive the generated `Parameters` and `Request` records as before.
