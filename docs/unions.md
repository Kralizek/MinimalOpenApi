# Schema unions

Both `oneOf` and `anyOf` can generate the same native C# union. This component generates `public union Value(int, bool);`:

```yaml
components:
  schemas:
    Value:
      oneOf:
        - type: integer
          format: int32
        - type: boolean
```

Unions can also be inline in JSON request and response schemas, object properties, and array items. The generated handler can use a schema union as a typed result payload, such as `Results<Ok<Value>, NoContent>`; the outer `Results<>` still represents HTTP statuses.

Use the .NET 11 SDK and C# 15 (`<LangVersion>15.0</LangVersion>` if not already selected). On `net11.0`, use the framework's System.Text.Json 11. On `net10.0`, add an explicit `System.Text.Json` 11 package reference to the application; MinimalOpenAPI supplies the compiler marker types for unions. If the union API is missing, MOA026 points to the OpenAPI file. Applications without schema unions don't need this additional reference.

On `net10.0`, PolySharp sees MinimalOpenAPI's union markers with the default two-phase generation. With single-phase generation, both generators can emit `IUnion` and `UnionAttribute`, causing duplicate-type errors. If PolySharp (1.17.1 or later, with both markers enabled) supplies them, set `<MinimalOpenApiEmitUnionPolyfills>false</MinimalOpenApiEmitUnionPolyfills>` in that project. Leave the default unchanged unless another source supplies both markers. This setting does not disable other PolySharp features or change generated union declarations.

For split `Contracts` and `Endpoints` projects, set the opt-out in the project that generates the union, not in the project that only consumes it. MinimalOpenAPI does not infer marker availability from a PolySharp package reference: PolySharp's settings and the compilation's existing types determine which markers it emits.

Use a generated union through its own type: convert from a case (`Pet pet = new Dog { ... };`), read `Value`, and pattern-match on the cases (`pet switch { Dog d => ..., Cat c => ... }`). That code is the same on `net10.0` and `net11.0`. Don't depend on `System.Runtime.CompilerServices.IUnion`:

- On `net11.0`, generated unions implement the framework's public `IUnion`.
- On `net10.0`, the framework has no `IUnion`. Each assembly that generates unions declares its own **internal** copy, so other assemblies can't use generated unions as `IUnion`. A single public copy would conflict with any other library that publishes one.
- A library built only for `net10.0` keeps its internal copy when a `net11.0` application uses it: its unions don't implement the framework `IUnion` there, although they still serialize, deserialize and pattern-match normally. Multi-target the library (`net10.0;net11.0`) if its `net11.0` consumers need the framework interface.

- Use scalar alternatives with distinct JSON token types, or object alternatives with distinct required properties. Object alternatives can be inline or local component references. Under ASP.NET Core's web JSON defaults, strings and numbers cannot share a union because quoted numbers may be accepted as numbers.
- Scalar and object alternatives can be mixed, for example an id or the expanded object (`string | Pet`): JSON objects select an object case and other tokens the scalar case of their type. Several object cases still need distinct required properties.
- A string enum component (declaring `type: string`) can be an alternative next to boolean or object cases, for example `PetStatus | Dog | Cat`. An enum cannot share a union with string, number or other enum alternatives. Reference the enum as a component; inline enum alternatives, and enums without `type: string`, are not supported. A generated enum alternative reads the same spellings as the enum elsewhere (`on-hold`, `OnHold`) and writes its schema value (`on-hold`); see [Generated enums](enums.md#schema-unions).
- For objects that cannot be distinguished structurally, use an authored string discriminator with explicit mappings for every referenced object case. The property must survive directionality filtering. Missing, unknown, or duplicate discriminator properties and payloads that cannot be classified are rejected during JSON binding (HTTP 400 with default Minimal API error handling). A discriminator declared as a generated enum property also accepts the enum's other spellings, after the exact mapping values.
- An object alternative mapped to an existing CLR type with `<MinimalOpenApiType>` becomes that type in the union; it is still classified by the wire shape its schema declares. An enum alternative can be mapped to an existing enum that declares `[JsonConverter(typeof(JsonStringEnumConverter))]` (or a converter deriving from it) whose names match the schema's values; a converter registered only in the JSON options cannot be seen at build time. A union component that is itself mapped generates no union and needs no System.Text.Json 11 reference.
- MOA025 reports unsupported shapes, including unions in parameters or multipart bodies, an enum next to string, number or other enum alternatives, mapped scalar alternatives, mapped enums without a string enum converter, a discriminator combined with scalar alternatives, nullable union schemas/cases, a union used directly as another union's case, and conflicting composition. See the [schema roadmap](schema-feature-roadmap.md) for boundaries.

Classification selects a CLR case; it is **not JSON Schema validation** and does not enforce `oneOf` exclusivity or `anyOf` match counts. The authored document and JSON wire shape are unchanged. Two-phase generation supplies JSON metadata for generated unions; a single-phase build needs reflection-based metadata for generated types. Trimming and Native AOT are not supported.
