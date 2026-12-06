# OpenAPI feature support and boundaries

Check the [repository feature matrix](https://github.com/Kralizek/MinimalOpenApi/blob/master/docs/schema-feature-roadmap.md) before choosing a construct. The table below summarizes the documented surface; it does **not** imply that an unsupported construct is invalid OpenAPI. These are limitations of **MinimalOpenAPI generation**.

## Unsupported or deferred constructs

| Construct | Guidance for consumers |
| --- | --- |
| OpenAPI 2.0 / Swagger 2.0 | Not supported. Use an OpenAPI 3.0/3.1 contract. |
| Multipart form arrays of objects or dictionaries | Not supported; MOA011. Nested form objects and file arrays **are** supported. |
| Binary/file responses | `application/octet-stream`, `application/pdf`, `image/*`, `audio/*`, `video/*`, or a `string`/`binary` schema generate status-specific file wrappers such as `OkFile`. |
| Non-JSON text responses | Deferred; a response whose media types are all unsupported reports MOA018 and has no generated body. |
| Multiple response media types | Support is deferred; do not assume arbitrary content negotiation will be generated. |
| Other request media types | Deferred. JSON and multipart have explicit support; when both are declared JSON is preferred and selection is limited. |
| Parameter `style` / `explode` | Not generated; application-specific binding may be needed. |
| Response headers | Not generated as typed response contracts; set headers in application code using `HttpContext`. |
| `default` | Not generated on DTO properties. Supported scalar defaults on schemas referenced by optional query/header/cookie parameters are used when omitted; enum defaults use authored wire values. Null, array and object defaults and violations of generated scalar constraints report MOA034. |
| `example` / `examples` | Not generated into C#; keep them in the authored document for documentation tools. |
| `deprecated` | No generated `[Obsolete]` equivalent yet. |

## Partial support and runtime caveats

- On a package version that supports schema unions, `oneOf` and `anyOf` generate native C# 15 unions for JSON. Use the .NET 11 SDK, C# 15, and System.Text.Json 11 (reference it explicitly on `net10.0`). Cases must have distinguishable JSON tokens or distinct required object properties, or be referenced objects with an explicit string discriminator mapping. Scalar, string enum component (`type: string`) and object cases can be mixed (`string | Pet`, `PetStatus | Dog | Cat`), but an enum cannot share a union with string, number or other enum cases, and discriminators need object-only cases. A generated enum used as a case or discriminator reads the same spellings as everywhere else (authored values, C# names, unambiguous case variants) and writes its authored values. Object cases mapped with `<MinimalOpenApiType>` use the existing type, as do enum cases mapped to an enum declaring a string enum converter (also through a `$ref` alias component); other mapped scalar cases report MOA025, and a mapped union component generates no union. MOA025 identifies unsupported shapes. With the .NET SDK 10.0.400 or later or the .NET 11 SDK (two-phase generation), MinimalOpenAPI generates and registers a JSON context for its payloads, so do not hand-maintain a `JsonSerializable` list for generated types. To customize them, extend the resolver (insert contexts first, or wrap `TypeInfoResolver` with modifiers) rather than replacing it. Ordinary additive JSON configuration works before or after `AddMinimalOpenApi()`. A later `PostConfigure<Microsoft.AspNetCore.Http.Json.JsonOptions>` that replaces `TypeInfoResolver` or clears `TypeInfoResolverChain` can remove the generated contexts; consumers doing so must preserve or supply equivalent payload metadata. Missing metadata can fail serialization with reflection disabled. With older compilers, payloads use reflection-based metadata, and a `JsonSerializerContext` in the same project cannot see generated contracts (`SYSLIB1030`). Trimming and Native AOT support are not established. This feature selects one CLR case; it does not validate composition match counts or change the authored OpenAPI document.
- Generated string enums read and write the authored OpenAPI values in JSON and in route, query, header and form inputs; C# member names and unambiguous case variants are also read, integers and flag combinations are rejected, and writing an undefined value throws. Endpoint filters of operations with enum inputs or a multipart body see binding types: read arguments with `context.GetHandlerArgument<T>(index)`. An application-wide `JsonStringEnumConverter` replaces the generated converter.
- Compatible mapped multipart objects and collections bind by authored names. If the CLR shape requires complex form binding, it retains framework validation in two-phase builds, with or without RDG.
- Scalar cookie parameters bind from the authored cookie name, not from the query string.
- In a `net10.0` project using single-phase generation, set `<MinimalOpenApiEmitUnionPolyfills>false</MinimalOpenApiEmitUnionPolyfills>` in the project that generates the union if PolySharp or another source supplies both `IUnion` and `UnionAttribute` there. A setting in an `Endpoints` project does not change marker generation in its `Contracts` project. With default two-phase generation, PolySharp sees MinimalOpenAPI's markers and no change is needed.
- ASP.NET Core validates generated JSON bodies, query/header/cookie parameters and multipart fields with two-phase generation (.NET SDK 10.0.400 or later). On .NET 10, call `AddValidation()` exactly once per endpoint-owning project. On .NET 11, `AddMinimalOpenApi()` runs each endpoint-generating project's registration by default, including referenced libraries. Set `MinimalOpenApiValidationRegistration=false` to suppress only that project's generated registration. Invalid requests previously accepted on .NET 11 may now return HTTP 400. Path constraints are not validated; error keys are C# property names.
- Binding models in `{Namespace}.Endpoints.MinimalOpenApiEndpointBindings` are public only so ASP.NET Core validation can see them; they are hidden from IntelliSense. Never reference them from application code.
- `allOf` object flattening is supported, but incompatible properties can trigger MOA007 with a `JsonElement` fallback. This is not general union support.
- Security declarations do not configure authentication or authorization for you; apply ASP.NET Core policies using endpoint configuration.

An agent must not quietly discard unsupported OpenAPI semantics, substitute an unrelated construct, or claim support based solely on OpenAPI validity. Explain the constraint, inspect the generator diagnostics, and agree on a contract-preserving path where possible.

For precise details and future changes, consult [the feature support matrix](https://github.com/Kralizek/MinimalOpenApi/blob/master/docs/schema-feature-roadmap.md) and the installed package's release notes.
