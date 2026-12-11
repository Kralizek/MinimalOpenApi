# Compiler support and other source generators

On a compiler with Roslyn's pre-compilation source output (Roslyn 5.9 or later: the .NET SDK 10.0.400 or later, or the .NET 11 SDK), MinimalOpenAPI generates in two phases:

- **Before compilation**, everything that depends only on the contract: DTOs, generated enums and unions, handler and endpoint configuration base classes, and endpoint mapping. Other source generators see these types and calls, as if you had written them: the ASP.NET Core Request Delegate Generator (`EnableRequestDelegateGenerator`, on by default with `PublishAot`) intercepts the generated `Map*` calls, and the System.Text.Json source generator can see generated contracts.
- **During compilation**, everything that depends on your code: handler discovery, DI registration, the document entry point and every `MOA` diagnostic.

With two-phase generation, every project that generates a document's endpoints also gets a generated, internal `JsonSerializerContext` (`{SpecName}MinimalOpenApiJsonContext_{hash}`) of the document's JSON request and response payloads, including inline, problem, union and mapped types and the types they reach. The generated registration adds it to the HTTP JSON options, so JIT applications use source-generated metadata with no JSON type list to maintain. It works with reflection-based serialization disabled (`JsonSerializerIsReflectionEnabledByDefault=false`).

The registration runs before your own `ConfigureHttpJsonOptions` calls, wherever they are made:

- Contexts you insert at the start of `TypeInfoResolverChain` keep precedence.
- Resolver modifiers you wrap around `TypeInfoResolver` (`options.SerializerOptions.TypeInfoResolver = options.SerializerOptions.TypeInfoResolver!.WithAddedModifier(...)`) apply to generated payloads, configured before or after `AddMinimalOpenApi()`.
- Converters, naming policies and the other settings of the options apply to the generated metadata.
- Prefer **additive configuration**: insert your contexts into the existing chain or wrap the existing resolver with modifiers. These patterns work before or after `AddMinimalOpenApi()`.
- If you **replace** the resolver during ordinary `ConfigureHttpJsonOptions` configuration (`options.SerializerOptions.TypeInfoResolver = MyContext.Default`), MOA's post-configuration appends its generated contexts after yours. A modifier on the replacement resolver does not reach the appended contexts.

**Configuration boundary:** replacing `TypeInfoResolver` or clearing `TypeInfoResolverChain` discards existing metadata. In particular, a later `PostConfigure<Microsoft.AspNetCore.Http.Json.JsonOptions>(...)` callback can remove MOA's contexts after MOA's own post-configuration has run. MOA does not force its registration to run last. If you replace or clear the resolver chain, you are responsible for preserving the required metadata or supplying equivalent metadata for all payloads. Missing metadata may cause serialization failures (including HTTP 500 responses) when reflection-based serialization is disabled. Prefer extending the existing resolver even in post-configuration.

Older compilers (earlier SDKs, or an IDE that bundles an older compiler than your SDK) generate everything during compilation, as before, without JSON contexts. Your handlers, the generated types and their public API are the same either way.

Pre-compilation source output is an **experimental Roslyn API** ([dotnet/roslyn#83089](https://github.com/dotnet/roslyn/issues/83089)). MinimalOpenAPI detects it in the compiler that runs the generator and falls back to the single-phase generation when it is missing or changed. To opt out:

```xml
<PropertyGroup>
  <MinimalOpenApiPreCompilation>false</MinimalOpenApiPreCompilation>
</PropertyGroup>
```

A project that sets `PublishAot` or `EnableRequestDelegateGenerator` but generates in a single phase gets warning `MOA027`. Not reported in IDE design-time builds.

Two-phase generation is a prerequisite for Native AOT, not Native AOT support. Trimming and Native AOT are not supported yet; [#128](https://github.com/Kralizek/MinimalOpenApi/issues/128) tracks the remaining work. Two differences from single-phase generation:

- With the Request Delegate Generator enabled (also implied by `PublishAot`), it now builds the generated endpoints, including multipart operations, and it reports its own diagnostics for any it cannot build. With `TreatWarningsAsErrors`, such a build fails.
- ASP.NET Core's validation source generator can see generated endpoints and enforce generated data annotations. Registration is explicit per assembly on .NET 10 and automatic by default on .NET 11. See [Validation](validation.md).
- A `<MinimalOpenApiType>` whose `ClrType` cannot be resolved still reports `MOA024`, but because the contract was generated before compilation the build also reports compiler errors for the missing type.
