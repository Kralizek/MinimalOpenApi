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
| DTO-property `default` | Not generated; operation-parameter scalar defaults are supported. |
| `example` / `examples` | Not generated into C#; keep them in the authored document for documentation tools. |
| `deprecated` | No generated `[Obsolete]` equivalent yet. |

## Partial support and runtime caveats

- Native AOT certification is in progress ([phase 5 baseline](https://github.com/Kralizek/MinimalOpenApi/blob/master/docs/native-aot-phase5.md)). A focused packed-package native HTTP gate does not certify mapped-complex multipart forms or all library-hosted layouts. Generated contexts also include framework validation problems for documents without multipart bodies, preserving validation error details with reflection disabled; typed/untyped problem wrappers use the configured HTTP JSON metadata.
- On a package version that supports schema unions, `oneOf` and `anyOf` generate native C# 15 unions for JSON. Use the .NET 11 SDK, C# 15, and System.Text.Json 11 (reference it explicitly on `net10.0`). Cases must have distinguishable JSON tokens or distinct required object properties, or be referenced objects with an explicit string discriminator mapping. Scalar, string enum component (`type: string`) and object cases can be mixed (`string | Pet`, `PetStatus | Dog | Cat`), but an enum cannot share a union with string, number or other enum cases, and discriminators need object-only cases. A generated enum used as a case or discriminator reads the same spellings as everywhere else (authored values, C# names, unambiguous case variants) and writes its authored values. Object cases mapped with `<MinimalOpenApiType>` use the existing type, as do enum cases mapped to an enum declaring a string enum converter (also through a `$ref` alias component); other mapped scalar cases report MOA025, and a mapped union component generates no union. MOA025 identifies unsupported shapes. With the .NET SDK 10.0.400 or later or the .NET 11 SDK (two-phase generation), MinimalOpenAPI generates and registers a JSON context for its payloads, so do not hand-maintain a `JsonSerializable` list for generated types. To customize them, extend the resolver (insert contexts first, or wrap `TypeInfoResolver` with modifiers) rather than replacing it. Ordinary additive JSON configuration works before or after `AddMinimalOpenApi()`. A later `PostConfigure<Microsoft.AspNetCore.Http.Json.JsonOptions>` that replaces `TypeInfoResolver` or clears `TypeInfoResolverChain` can remove the generated contexts; consumers doing so must preserve or supply equivalent payload metadata. Missing metadata can fail serialization with reflection disabled. With older compilers, payloads use reflection-based metadata, and a `JsonSerializerContext` in the same project cannot see generated contracts (`SYSLIB1030`). Trimming and Native AOT support are not established. This feature selects one CLR case; it does not validate composition match counts or change the authored OpenAPI document.
- Generated string enums read and write the authored OpenAPI values in JSON and in route, query, header and form inputs; C# member names and unambiguous case variants are also read, integers and flag combinations are rejected, and writing an undefined value throws. Endpoint filters of operations with enum inputs or a multipart body see binding types: read arguments with `context.GetHandlerArgument<T>(index)`. An application-wide `JsonStringEnumConverter` replaces the generated converter.
- Cookie parameters appear in generated parameter models, but ASP.NET Core doesn't automatically bind them; access `HttpContext` or supply application binding.
- Generated `DataAnnotations` attributes do **not** execute validation automatically in ASP.NET Core Minimal APIs. With `builder.Services.AddValidation()`, ASP.NET Core enforces them on generated endpoints only when MinimalOpenAPI generates in two phases (.NET SDK 10.0.400 or later, or the .NET 11 SDK; see the README's compiler support section): JSON bodies, query/header parameters and multipart fields, the same on .NET 10 and .NET 11. Endpoints mapped in a referenced class library and path parameters are not validated; error keys are C# property names. See the README's Validation section.
- Binding models in `{Namespace}.Endpoints.MinimalOpenApiEndpointBindings` are public only so ASP.NET Core validation can see them; they are hidden from IntelliSense. Never reference them from application code.
- `allOf` object flattening is supported, but incompatible properties can trigger MOA007 with a `JsonElement` fallback. This is not general union support.
- Security declarations do not configure authentication or authorization for you; apply ASP.NET Core policies using endpoint configuration.

An agent must not quietly discard unsupported OpenAPI semantics, substitute an unrelated construct, or claim support based solely on OpenAPI validity. Explain the constraint, inspect the generator diagnostics, and agree on a contract-preserving path where possible.

For precise details and future changes, consult [the feature support matrix](https://github.com/Kralizek/MinimalOpenApi/blob/master/docs/schema-feature-roadmap.md) and the installed package's release notes.
