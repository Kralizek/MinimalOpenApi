# Spike #141 — Generated enum serialization, binding and performance

Technical report. Branch `spike/141-enum-codecs` (not for merge). Everything referenced here is
reproducible from `spikes/enum-codecs/` (see §12). Each claim is tagged:

- **[verified]** — observed in an executable test or benchmark in this spike;
- **[measured]** — a benchmark number (see §6 for its uncertainty);
- **[assumption]** — reasoning not backed by an experiment here.

## 0. Executive summary

1. **Generated codecs work and are fast for realistic enums.** A generator-emitted, reflection-free
   `TryParse`/`Format` pair with generation-time precedence (authored → CLR name → unambiguous
   ordinal-ignore-case → reject) compiles for every tested contract, including colliding identifiers,
   escaped/Unicode/empty values and authored numeric strings **[verified]**. For 3–100 members it parses
   1.2–7× faster than `Enum.TryParse` and formats 2.5–3.5× faster than `Enum.ToString`, with zero
   allocations **[measured]**. A single big `switch` is *not* acceptable for very large enums: the JIT
   never optimizes it (“Tier-0 switched MinOpts”) and a 500-member codec was 4–13× slower than
   baseline; splitting by length into small methods fixes that (§6.1) **[verified]**.
2. **Generic vs specialized is a wash at runtime.** The static-abstract generic converter/adapter
   (`CodecEnumJsonConverter<TEnum,TCodec>`, `EnumParameter<TEnum,TCodec>`) performs within noise of the
   fully specialized generated code **[measured]**, generates ~5% less source and keeps the policy in one
   runtime place. **Recommendation: generic runtime components over generated codecs.**
3. **Native C# unions and native STJ classification can be kept.** A custom enum converter breaks
   native classification, but the native `JsonUnionTypeStructuralClassifier` can be *reused*: MOA
   generates a tiny classifier factory that builds the native structural classifier against a copy of
   the options in which each generated enum case reads strings only. Object classification stays
   native, aliases are accepted, numbers are rejected, no `IUnion` or union converter is hand-written
   **[verified]**. Unions with ≤1 object case get a 5-line token classifier **[verified]**.
4. **JSON can be made contract-compliant**, but the change is **wire-breaking beyond ordinals**
   (canonical output; whitespace, comma-combined and case-ambiguous inputs rejected; some inputs
   *reinterpreted*) — §5 lists every case. None of these can be avoided while also meeting the stated
   contract semantics; most can be kept behind an opt-in or a deliberately chosen extra tolerance.
5. **Binding: parsable adapters (A) are the only framework-owned approach**, but every binding
   approach changes what **endpoint filters, ApiExplorer and `IParameterBindingMetadata` observe** for
   operations with enum parameters, because the delegate's parameter types change **[verified]**. A
   generated two-filter “shim” restores endpoint-level filter arguments (`GetArgument<Parameters>(1)`
   works again) but cannot help **group-level** filters, and metadata still shows adapter types
   **[verified]**. This conflicts with the compatibility invariant and **needs a maintainer decision**.
   String binding with explicit conversion (B) is not viable: it turns invalid values into **500**
   under `UseExceptionHandler` **[verified]**. No other supported extension point exists (C) **[verified]**.
6. **The top-level enum body bug is a bigger bug class** (all scalar bodies, including `string`, are read
   from the query) and can be fixed independently with `[FromBody]` (no public API change; breaks only
   clients that relied on the bug) **[verified]**.
7. Baseline has additional pre-existing defects worth tracking separately (§2.3): numeric authored
   values bind **by ordinal** (`?n=1` → `Value2`), `"InTransit,Delivered"` binds as a flags OR,
   enum "cookie" parameters actually bind from the query, `$ref` parameter defaults are ignored,
   identifier collisions fail to compile, and member-name normalization is not idempotent.

**Decisions required** are collected in §10; nothing that relaxes an invariant was adopted autonomously.

## 1. Environment and baseline

| item | value |
|---|---|
| baseline commit | `f2eeca2f434742c1fb1b50098fe966cb8ce0bdbd` (master, “support mixed scalar, enum and object union alternatives (#140)”) |
| SDK | .NET SDK 11.0.100 (MSBuild 18.12.2) |
| runtimes | .NET 10.0.15 and .NET 11.0.0 (ASP.NET Core 10.0.15 / 11.0.0) |
| System.Text.Json | 11.0.0 on both frameworks (net10 via package, as in MOA's union tests) |
| C# | LangVersion 15 (native `union`) |
| OS / CPU | Windows 11 10.0.26300, Intel Core i7-12700K, 20 logical cores |
| BenchmarkDotNet | 0.15.8, in-process emit toolchain |

Every matrix run records mode, runtime and STJ version in the first line of its TSV.
.NET 10 and .NET 11 produced **identical outcomes for every matrix row in every mode** **[verified]**
(`results/compat-*.md`, “differ between net10.0 and net11.0: 0”).

### 1.1 Enum groups on master

| group | how generated on master | JSON reads | JSON writes |
|---|---|---|---|
| ordinary generated enum (component, inline property, array item) | `[JsonConverter(typeof(JsonStringEnumConverter))]` | CLR names, any casing; ordinals | CLR name; undefined → number |
| union-read enum (enum union alternative, discriminator property) | same + `[JsonStringEnumMemberName("<authored>")]` | authored value, exact casing; **ordinals too** | authored value; undefined → number |
| mapped enum (`<MinimalOpenApiType>`) | consumer type, untouched | consumer converter | consumer converter |

Path/query/header use `Enum.TryParse` for all groups (attributes are ignored there) **[verified]**.

## 2. Verified baseline behaviour

Full raw outcomes: `results/http-Baseline-*.tsv`, `results/json-Baseline-*.tsv`,
`results/behavior-Baseline-*.tsv`. Probe contract: `contracts/enum-probe.yaml`
(`ShipmentState: [in-transit, delivered]`, numeric, case-shadow, alias-overlap, empty, Unicode,
union-read `PetStatus`, mapped `Switch`, unions, discriminated union).

### 2.1 #141's findings re-verified

All rows of the issue's tables reproduced **[verified]**: JSON reads CLR names in any casing and
authored values only where they equal a CLR name ignoring case; union-read enums read exact authored
values only; path/query/header accept exact CLR names; form accepts CLR names in any casing;
integers and numeric strings are read as ordinals (undefined ones too); writes use CLR names
(authored values for union-read enums); top-level enum bodies never bind from the body.

### 2.2 Additional accepted inputs the issue did not list (all **[verified]**)

| input | where accepted on master | result |
|---|---|---|
| leading/trailing whitespace (`" delivered"`, `" Delivered"`) | JSON (all locations), path, query, form | trimmed (`Enum.TryParse` semantics) |
| comma-separated names (`"InTransit, Delivered"`) | JSON, path, query, header, form | **bitwise OR of ordinals** → `Delivered` |
| numeric strings for enums with authored numeric values (`NumericCode: ["1","2","10"]`) | JSON, path, query, form | `"1"` → `Value2` (ordinal 1), `"2"` → `Value10`, `"10"` → undefined `10` |
| case variants that match several members (`AliasOverlap: [in-transit, intransit]`, input `"INTRANSIT"`) | JSON | first declared member (`InTransit`) |
| `"intransit"` (exact authored value of `Intransit`) | JSON | **`InTransit`** — the authored value loses to a case-insensitive CLR match |
| `CaseShadow: [Active, ACTIVE]`, input `"active"` | JSON | `Active` (declaration order) |
| numbers for union-read enums (`1`, `42`) | JSON property and inside unions | `Adopted`, undefined `42` |
| mapped `Switch` (`JsonStringEnumMemberName`) | JSON | exact authored only, numbers accepted |

### 2.3 Pre-existing defects found (independent of #141's wire policy; all **[verified]**)

1. **Scalar request bodies are never read from the body.** Not only enums: a `type: string` body is
   bound from `?request=`; the JSON body is ignored (`/json/string-body?request=fromquery` → `fromquery`).
2. **Enum “cookie” parameters bind from the query string** by CLR property name
   (`?SessionState=Delivered` binds, the `session-state` cookie does not), because the `Parameters`
   property has no binding attribute.
3. **`default` on a `$ref` enum parameter is ignored** (`d` with `default: delivered` → `null`).
4. **Optional enum query parameter with an empty value (`?q=`) → 400**, while an empty header → `null`
   and an empty optional form field → `null`.
5. **Identifier collisions do not compile** (CS0102): `[a, A]`, `[on-hold, on_hold, onHold]`,
   `["", Empty]`, `[1st, Value1st]`, `[x.y, "x y", XY]` (`EnumSpike.Generator.Tests`).
6. **Member-name normalization is not idempotent**: 2.2% of random inputs give `N(N(x)) ≠ N(x)`
   (e.g. `"+z"` → `z` but `"z"` → `Z`). Hence `["+z", "z"]` compiles with members `z` and `Z`, and the
   authored value `"z"` equals the *other* member's CLR name (relevant to precedence, §5.3).
7. **A pure `$ref` alias of a generated enum as a union alternative reports MOA025.**
8. **`AddValidation()` does not validate MOA endpoints**: the validation source generator does not
   see MOA's generated `MapGet` calls; the same `[MinLength]` on a user-code endpoint returns 400.
9. **Consumer `JsonSerializerContext` cannot include MOA-generated types in the same project**
   (SYSLIB1030: source generators do not see each other's output); it works from another assembly.
10. **Nested unions** (a union case that is a union) fail natively (`NotSupportedException` /
    `JsonException`) — unchanged by every prototype.

## 3. Alternatives investigated

| area | alternative | status |
|---|---|---|
| codec | fully specialized generated codec + converter + adapter (`Specialized` mode) | viable |
| codec | generated codec behind static abstract `IEnumCodec<TEnum>`, reusable generic converter/adapter (`Generic` mode) | viable — **preferred** |
| codec | single big switch per enum | **fails** for large enums (JIT MinOpts), replaced by per-length methods above 64 spellings |
| codec | span-based core with string overload | adopted (string overload is a one-line wrapper) |
| JSON | built-in `JsonStringEnumConverter<T>` (+ member-name attributes / naming policy) | fails the requirements: cannot accept authored values *and* CLR names; exact-only with attributes; `Enum.TryParse`-based |
| JSON | derived/configured built-in converter | not possible: the enum converter is internal; a naming policy maps to one name only |
| JSON | generated / generic codec converter | viable |
| unions | native classification with custom enum converter | fails (“ambiguous for union type”, structural classifier refuses to build) |
| unions | generated classifier composing the **native structural classifier** over shadow options | viable — preferred for ≥2 object cases |
| unions | generated token classifier (≤1 object case) | viable |
| unions | custom `IUnion`/union converter | not needed (no limitation found that requires it) |
| binding | A: parsable adapters + internal binding models | viable, with the filter/metadata caveats of §7 |
| binding | A+shim: A plus two generated endpoint filters re-presenting public argument types | viable for endpoint-level filters only |
| binding | B: bind strings, convert in the delegate | **fails**: errors bypass framework handling (500 under `UseExceptionHandler`) |
| binding | C1: C# 14 static extension `TryParse` on the enum | **fails**: Minimal APIs use `Enum.TryParse` for enums |
| binding | C2: `IBindableFromHttpContext` (`BindAsync`) binding model | works, but reimplements binding (names, sources, arrays, errors) and erases parameter metadata |
| body | `[FromBody]` on scalar/enum JSON bodies (`BodyFix` mode) | viable, independently deliverable |

## 4. Prototypes

| prototype | where |
|---|---|
| experimental generator mode (`MinimalOpenApiExperimentalEnumCodecs` = `Generic` \| `Specialized` \| `BodyFix`; unset = byte-identical master output) | `src/MinimalOpenAPI/CodeGen/Experimental/EnumCodecEmitter.cs` + small gated hooks in `DtoGenerator`, `EndpointMappingGenerator`, `MinimalOpenApiGenerator` |
| runtime pieces (`IEnumCodec<T>`, `CodecEnumJsonConverter<T,TCodec>`, `JsonEnumText`, `EnumParameter<T,TCodec>`) | `spikes/enum-codecs/EnumSpike.Runtime` (spike-only library, `IsAotCompatible`) |
| hand-written binding strategies A / A+shim / B / C over the **generated handler bases** | `EnumSpike.Tests/ExperimentalMappings.cs` |
| union experiments for shapes MOA rejects today | `EnumSpike.Tests/UnionExperimentsTests.cs`, `NestedUnionTests.cs` |

### 4.1 Generated codec shape (Generic mode, abridged)

```csharp
[JsonConverter(typeof(CodecEnumJsonConverter<ShipmentState, MinimalOpenApiEnumCodecs.ShipmentStateCodec>))]
public enum ShipmentState { InTransit, Delivered }          // members, values, attributes as on master

public static partial class MinimalOpenApiEnumCodecs
{
    [EditorBrowsable(EditorBrowsableState.Never)]
    public sealed class ShipmentStateCodec : IEnumCodec<ShipmentState>
    {
        public static bool TryParse(ReadOnlySpan<char> value, out ShipmentState result)
        {
            switch (value)
            {
                case "in-transit": result = ShipmentState.InTransit; return true;   // 1. authored
                case "delivered":  result = ShipmentState.Delivered; return true;
                case "InTransit":  result = ShipmentState.InTransit; return true;   // 2. CLR names (non-shadowed)
                case "Delivered":  result = ShipmentState.Delivered; return true;
            }
            return TryParseIgnoreCase(value, out result);                           // 3. unambiguous OrdinalIgnoreCase
        }
        public static string? Format(ShipmentState value) => value switch { /* authored */ _ => null };
    }
}
```

Generation-time analysis deduplicates spellings, drops CLR names shadowed by another member's authored
value, groups case-folded spellings and emits a case-insensitive branch only for groups that identify
one member (spellings without cased characters such as `"1"` or `""` get none). The generated code
documents shadowed and ambiguous spellings as comments.

### 4.2 Test results

| suite | result |
|---|---|
| `EnumSpike.Generator.Tests` (codec precedence, collisions, escaping, randomized cross-check vs runtime `OrdinalIgnoreCase`, large enums, normalization) | 21/21 pass on net10.0 and net11.0 |
| `EnumSpike.Tests` matrix (HTTP, JSON, behaviour, unions, public API) × {Baseline, BodyFix, Generic, Specialized} × {net10.0, net11.0} | all pass; outcomes recorded in `results/` |
| repository checks with the experimental mode **off** (`dotnet format --verify-no-changes`, `dotnet build --warnaserror`, `dotnet test MinimalOpenApi.slnx`) | all pass on net10.0/net11.0 (Generator.Tests 704/704, UnionCompatibilityTests 58/58, IntegrationTests 41/41, Runtime 17/17, ClassLibrary 11/11, MultipartNested 10/10, TypeReuse 5/5) |

The randomized test generates 72 random enums over an alphabet including `é/É`, `ß`, `ı/İ` and the
Kelvin sign and checks every authored value, every CLR name and random case variants against an oracle
computed with runtime `StringComparison.OrdinalIgnoreCase` — the generation-time ambiguity analysis
agreed in every case on the .NET hosts used **[verified]**.

## 5. Compatibility matrix

Generated per mode by `scripts/compare.py` into `results/compat-<Mode>.md` (every row, with the
baseline and experimental outcome). Generic and Specialized produced **identical** outcomes
**[verified]**. Summary of observable changes (Generic):

### 5.1 Source / binary compatibility

- Consumer handlers (`Handlers.cs`) compile **unchanged** in every mode **[verified]**.
- Public API diff (`results/api-*.txt`) **[verified]**:
  - `BodyFix`: identical to baseline.
  - `Generic`/`Specialized`: enums, member names, underlying values, handler bases, `HandleAsync`
    signatures, `Parameters`/`Request` models, DTOs and unions are **unchanged**. Changed: the
    `[JsonConverter]` type on generated enums and the `[JsonUnion(TypeClassifier = …)]` on unions with
    generated enum cases. Added: `MinimalOpenApiEnumCodecs` (codecs; Specialized also converters and
    adapters) and `<Union>JsonClassifier` types.
- The added types must be **public** because contracts and endpoints may live in different
  assemblies (ClassLibrary layout); they are `[EditorBrowsable(Never)]`. **[assumption]** binary
  compatible for consumers compiled against master (only additions plus attribute arguments).

### 5.2 JSON (host options, web defaults)

| change | examples | class |
|---|---|---|
| authored values accepted everywhere | `"in-transit"`, `"us-east"`, `"IN-TRANSIT"` | new acceptance (agreed) |
| CLR names accepted for union-read enums and discriminators | `"OnHold"`, `"Available"`, `kind: "Created"` | **changes established union rejection** (decision §10) |
| numbers and numeric strings rejected | `1`, `42`, `"0"`, `"42"` (incl. dictionary keys, arrays, unions) | ordinal removal (agreed) |
| authored numeric strings **reinterpreted** | `NumericCode` `"1"`: `Value2` → `Value1`; `"2"`: `Value10` → `Value2`; `"10"`: undefined → `Value10` | **silent meaning change** (decision) |
| whitespace-padded values rejected | `" delivered"`, `"delivered "` | **non-ordinal break** |
| comma-combined values rejected | `"InTransit, Delivered"` | **non-ordinal break** |
| case-ambiguous inputs rejected instead of declaration order | `CaseShadow` `"active"`; `AliasOverlap` `"INTRANSIT"`, `"inTransit"` | **non-ordinal break** |
| authored value wins over a case-insensitive CLR match | `AliasOverlap` `"intransit"`: `InTransit` → `Intransit` | **reinterpretation** |
| canonical output | `"InTransit"` → `"in-transit"`, `"Café"` → `"café"`, `"Empty"` → `""`, `"Value1"` → `"1"`, dictionary keys too | **wire-breaking for readers that match CLR names** |
| undefined values fail to serialize | `(ShipmentState)42` (was `42`) | agreed; response becomes an error |
| mapped enums | unchanged in every location | — |

Consumer serializer configuration **[verified]**:

- `options.Converters.Add(new JsonStringEnumConverter(...))` (with or without a naming policy) still
  **overrides** MOA's type-level converter, so such consumers keep their exact current enum behaviour —
  except inside unions, where the generated classifier now rejects numbers that the consumer's
  converter would accept (classifier/converter disagreement). Mitigation **[assumption]**: the
  classifier factory falls back to native classification when `options.GetConverter(caseType)` is not
  MOA's converter.
- Because master emits `[JsonStringEnumMemberName]` only on union-read enums, the prototypes emit
  *exactly the same* attributes, so a consumer's own `JsonStringEnumConverter` sees no change.
- `PropertyNameCaseInsensitive`, `NumberHandling` do not interact with the codec.

### 5.3 Precedence edge cases (generation-level, **[verified]**)

| contract | input | master | codec |
|---|---|---|---|
| `[Active, ACTIVE]` | `active` | `Active` (JSON) | rejected (ambiguous) |
| `[in-transit, intransit]` | `INTRANSIT` | `InTransit` (JSON) | rejected |
| `[+z, z]` (compiles on master) | `z` | member `z` (exact CLR name) | member `Z` (authored value wins) |
| `[a, A]` (does not compile on master) | — | CS0102 | members `A`, `A2`; `"A"` → `A2`, `"a"` → `A` |
| `[on-hold, on_hold, onHold]` | `onhold` | CS0102 | rejected (CLR `OnHold` vs authored `onHold`) |

Within an enum that compiles on master, an authored value can equal another member's CLR name only
through non-idempotent normalization (2.2% of random strings, typically leading punctuation or
non-ASCII casing); with the contract-first rule such a spelling changes member. This is the only
*reinterpretation* the precedence rule itself introduces.

### 5.4 Textual binding (approach A vs master)

| change | locations | class |
|---|---|---|
| authored values and case-insensitive spellings accepted | path, query, header, form | new acceptance (agreed) |
| ordinals rejected (`0`, `1`, `42`, `-1`) | all | agreed |
| comma-combined values rejected | all | **non-ordinal break** |
| whitespace-padded values rejected (`" Delivered"` was accepted) | path, query, form | **non-ordinal break** |
| empty optional **form** field → 400 (was `null`) | form | **non-ordinal break**; fixable (empty-aware optional adapter) |
| authored `""` bindable via query (`?e=` → `Empty`) | query | new acceptance |
| numeric authored strings reinterpreted (`?n=1` → `Value1`) | all | reinterpretation |
| error status for invalid values | all | unchanged (400; `BadHttpRequestException` with `ThrowOnBadRequest`) |

### 5.5 Behaviour beyond signatures (`results/behavior-*.tsv`, **[verified]**)

| observable | master | A | A+shim | B |
|---|---|---|---|---|
| endpoint filter `context.Arguments` | `ShipmentState, Parameters, …` | `EnumParameter<…>, ProbeParamsBindingA, …` | public types | `String, ProbeParamsBindingB, …` |
| consumer filter `GetArgument<Parameters>(1)` | OK | **InvalidCastException** | OK | **InvalidCastException** |
| group-level filter arguments | public types | binding types | **binding types** | binding types |
| `IProducesResponseTypeMetadata` / typed-result inference | `200:BindingEcho` | same | same | same |
| `IParameterBindingMetadata` / ApiExplorer parameter types | `ShipmentState`, `Nullable<ShipmentState>` | `EnumParameter<…>` | `EnumParameter<…>` | `String` |
| invalid value, no middleware | 400 | 400 | 400 | exception (TestServer) / 400 (Kestrel) |
| invalid value, `AddProblemDetails` + `UseExceptionHandler` | 400 | 400 | 400 | **500** |
| invalid value, `ThrowOnBadRequest = true` | `BadHttpRequestException` | same | same | same |
| DI / handler resolution / cancellation | handler from DI | same | same | same |
| validation (`AddValidation`) | not applied to MOA endpoints | not applied | not applied | not applied |

The shim must mirror Minimal APIs' rule that filters run even after a binding failure and only the
final invocation short-circuits on status ≥ 400; a first version that skipped that check returned
**200 with default values for invalid input** **[verified]** — a trap any implementation must test.

## 6. Performance

Raw results: `results/bench/<tfm>/results/*.csv|md` (v2, bucketed codecs) and
`results/bench-v1-single-switch/` (v1). Condensed: `results/bench-summary.md`.
Method: BenchmarkDotNet 0.15.8, in-process toolchain, 4 warmup + 12 × 150 ms iterations, Release,
same machine, run sequentially for .NET 10 then .NET 11 with nothing else running. Errors are 99.9%
CI half-widths. In-process + short runs were chosen because package restore/evaluation on this machine
intermittently took 4–40 minutes (cause in the correction below), which made per-benchmark project builds impractical; the
statistical error columns show the resulting precision.

**Correction on the build slowness.** The slowness was not the network. Every generator mode
of `EnumSpike.Tests` wrote its `bin/<Mode>` and `obj/<Mode>` *inside* the project folder, and the Web
SDK's default content globs copied the other modes' outputs into each new output, so the tree grew on
every run (MSBuild nodes reached 9 GB; deleting the tree took 38 minutes). Fixed in
`Directory.Build.props` (`DefaultItemExcludes`); the full matrix now runs in about 67 s. The benchmark
project was never affected (separate folders), but the two benchmark runs happened while orphaned
test processes from that problem might still have been running. The v1/v2 runs saw the same
conditions and their baseline rows agree within a few percent, but treat absolute numbers as
indicative. Treat sub-nanosecond differences and the
end-to-end HTTP numbers (±10–60%) as noise.

Input categories (per size): **Authored** (schema values), **ClrName** (CLR names — the only
*equivalent-workload* comparison, both implementations accept them), **IgnoreCase** (upper-cased
authored), **Invalid** (near misses), **Ordinal** (`"0"`…; accepted by `Enum.TryParse`, rejected by
codecs — different semantics), **Mixed** (random mix, defeats branch prediction). 64 inputs per
invocation. Bench contract: `contracts/bench.yaml` (3/20/100/500 members, kebab-case values of
5–40 chars, generated by `scripts/make-bench-contract.py`).

### 6.1 Codec — v1 single switch vs v2 per-length methods **[measured]**

The first version emitted one `switch` per enum. For 500 members (≈1000 spellings) the method has
51,874 bytes of IL; `DOTNET_JitDisasmSummary` shows **“Tier-0 switched MinOpts”** — it is never
optimized **[verified]**. Above 64 spellings v2 emits one small method per length bucket (all reach
Tier1).

| `ClrName`, .NET 11 (ns/op) | `Enum.TryParse` | v1 codec | v2 codec |
|---|---:|---:|---:|
| 3 members | 6.2 | 2.9 | 2.4 |
| 20 | 11.8 | 2.6 | 2.9 |
| 100 | 25.7 → 42.4¹ | 21.4 | 9.5 |
| 500 | 139.8 | **596.3** | 11.3 |

¹ two runs. v1 500-member JSON read: 805–818 ns vs 58–62 ns baseline (13×); v2: 48–55 ns.

### 6.2 Codec parse, v2 (.NET 10 / .NET 11, ns/op, 0 B allocated in every row) **[measured]**

| size | category | `Enum.TryParse` exact | `Enum.TryParse` ignoreCase | specialized | generic (static abstract) |
|---|---|---:|---:|---:|---:|
| 3 | ClrName | 7.4 / 6.2 | 14.8 / 7.7 | 2.4 / 2.4 | 2.1 / 2.9 |
| 3 | Mixed | 6.3 / 6.3 | 9.2 / 7.3 | 4.6 / 4.4 | ≈ |
| 20 | ClrName | 10.4 / 11.8 | 15.7 / 10.9 | 2.8 / 2.9 | 2.6 / 2.5 |
| 20 | Mixed | 13.4 / 16.2 | 18.6 / 13.7 | 4.7 / 4.2 | ≈ |
| 100 | ClrName | 38.0 / 42.4 | — | 9.8 / 9.5 | 9.5 / 9.6 |
| 100 | IgnoreCase | 83.0 / 87.0² | — | 10.7 / 9.8 | 10.6 / 9.9 |
| 100 | Invalid | 80.4 / 87.9 | — | 21.9 / 17.1 | 29.5 / 24.0 |
| 100 | Mixed | 62.9 / 66.3 | — | 11.3 / 10.3 | ≈ |
| 500 | ClrName | 141.0 / 147.1 | — | 11.8 / 11.3 | 11.7 / 11.6 |
| 500 | IgnoreCase | 338.7 / 304.1² | — | 16.0 / 13.7 | 16.3 / 14.5 |
| 500 | Invalid | 328.6 / 280.7 | — | 99.7 / 71.5 | 138.6 / 113.5 |
| 500 | Mixed | 277.6 / 269.7 | — | 31.0 / 21.4 | ≈ |

² `Enum.TryParse` *rejects* these inputs (different semantics): the time is its failure path.

Observations: (1) codecs are 2.5–25× faster than `Enum.TryParse` on equivalent workloads; (2) the
generic static-abstract path is within noise of specialized code except for invalid inputs on large
enums (+20–40 ns: the case-insensitive fallback is not inlined through the generic adapter); (3) the
slowest remaining path is a near-miss against a large enum (linear `OrdinalIgnoreCase` checks within
a length bucket, 70–140 ns), still 2–4× faster than baseline; (4) adapters (`EnumParameter<…>`,
generated `…Parameter`) cost the same as the codec (`results/bench-summary.md`).

### 6.3 Format **[measured]**

`Enum.ToString`: 5.0–5.9 ns and **24 B** per call; codec `Format` (both styles): 1.5–2.3 ns, **0 B**,
independent of enum size (jump table).

### 6.4 JSON (v2) **[measured]**

| benchmark (.NET 10 / .NET 11) | baseline | generic | specialized |
|---|---:|---:|---:|
| read single value, 20 members (ns) | 57.0 / 60.9 | 49.8 / 51.6 | 48.6 / 50.0 |
| read single value, 500 members | 59.6 / 58.2 | 58.0 / 53.0 | 56.2 / 52.6 |
| read CLR-name alias, 500 members | — | — | 57.1 / 55.4 |
| write single value (any size) | 20.4–21.5 | 21.0–23.9 | 21.5–23.9 |
| `Order` DTO read (5 enums + 16-item array + 8-entry map + union) | 1761 / 1650 | 1695 / 1606 | 1621 / 1588 |
| `Order` DTO write | 562 / 561 | 777 / 764 | 757 / 739 |
| 16-item enum array read | 556 / 529 | — | 532 / 509 |
| 20 dictionary keys write | 244 / 238 | — | 327 / 314 |
| union enum case (native structural vs composed) | 82.7 / 79.2 | — | 84.8 / 75.3 |
| union object case | 428 / 401 | — | 441 / 399 |
| token union enum case (native default vs generated) | 76.1 / 67.3 | — | 77.4 / 68.2 |
| mixed valid/invalid read incl. exceptions (per value) | 1822–1979 (633–668 B) | — | 1308–1479 (**288 B**) |
| new options + first round trip | 1230 / 1251 | 1372 / 1219 | 1377 / 1203 |

Allocations are identical except on failure paths (generated converters allocate ~55% less when
throwing). **Regression: writes.** Each enum write costs ~2–7 ns more (DTO write +36%, dictionary
keys +34%): the codec converter writes a `string` that the writer must transcode and escape, while
the built-in converter caches pre-encoded `JsonEncodedText`. **[assumption]** Mitigable by emitting
UTF-8 literals (`"…"u8`) or caching `JsonEncodedText` per member when `options.Encoder` is the default;
not prototyped. In absolute terms: ~200 ns per response with 29 enum values.

The composed classifier has **no measurable steady-state cost** (native and composed within noise);
its one-time cost (options copy + classifier build) is part of “first round trip”, which is within
±12%. Caveat: that benchmark is not process-cold (STJ shares reflection metadata caches across
options instances); process-cold start was not measured separately.

### 6.5 HTTP binding (v2) **[measured]**

Endpoint: path `Size20` + query `Size3`, `Size100`, `Size500`, 3 × `Size20` array + header `Size3`;
identical handler logic (`Logic.Sum`), canonical spellings per strategy (CLR names for native).

| strategy | binding only, `RequestDelegate` on a prepared context (µs, .NET 10 / 11) | allocated | end-to-end TestServer (µs) |
|---|---:|---:|---:|
| native (`Enum.TryParse`) | 2.01 / 2.01 | 3.51 / 3.54 KB | 15.6 ± 2.0 / 18.1 ± 5.5 |
| A generic adapters | 1.60 / 1.48 | 3.63 / 3.66 KB | 66.6 ± 22.5 / 40.1 ± 17.8³ |
| A specialized adapters | 1.58 / 1.50 | 3.63 / 3.66 KB | 22.0 ± 4.3 / 25.1 ± 1.2 |
| A + filter shim | 1.60 / 1.55 | 3.71 / 3.74 KB | 24.8 ± 4.0 / 21.4 ± 3.4 |
| B strings | 1.54 / 1.45 | 3.59 / 3.63 KB | 13.1 ± 2.3 / 16.7 ± 3.3 |
| multipart, native vs A specialized | — | 51.0 vs 51.3 KB | 45.4 vs 44.7 / 44.3 vs 44.9 |
| host start + first request | 5.4 / 6.3 ms native; 4.3–5.0 / 4.9–5.9 ms A; 2.7 / 2.9 ms B | | |

³ unstable (outliers); the end-to-end numbers have 10–60% error and are **not conclusive** at this
precision. With v1 codecs the binding-only result was the opposite (native 1.9 µs, A 2.25–2.42 µs);
the v2 gain is mostly the 500-member parameter, where `Enum.TryParse` costs ~140 ns.

Allocation overhead of A: **+120 B/request** (binding model + projected public model + array copy);
the shim adds **+80 B** (new invocation context) and ~0.05 µs. These are below the end-to-end noise
floor (~13 KB and ±2–20 µs per request through TestServer). **[assumption]** Not meaningful for
realistic applications; the codec choice matters more than the binding strategy.

### 6.6 Code size and compilation **[measured]**

`contracts/bench.yaml` (623 enum members in 4 enums + DTOs/unions), net10.0, Release:

| mode | generated `Dtos.g.cs` | assembly | generator time (ReportAnalyzer) | `Csc` (3 runs) |
|---|---:|---:|---:|---:|
| Baseline | 18 KB | 34 KB | 9–14 ms | 60–97 ms |
| Generic | 576 KB | 180 KB | 12–13 ms | 186–204 ms |
| Specialized | 605 KB | 186 KB | 11–13 ms | 190–224 ms |

≈ 0.9 KB of source and 0.24 KB of IL per enum member; generator time is unaffected; compile time
grows ~0.2 ms per member. Generic emits 5% less source than Specialized.

## 7. Architecture comparison

| criterion | Generic codec + generic runtime (rec.) | Specialized generated | built-in converter | A adapters | A+shim | B strings |
|---|---|---|---|---|---|---|
| source compatibility | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| public API additions | codecs + classifiers | codecs + converters + adapters + classifiers | none | (internal models) | (internal models) | (internal models) |
| wire compatibility | breaking (§5) | breaking (§5) | unchanged | breaking (§5.4) | same as A | same as A |
| contract fidelity | ✅ | ✅ | ❌ | ✅ | ✅ | ✅ |
| union compatibility | ✅ native kept, classifier generated | ✅ | n/a | — | — | — |
| filters / metadata | — | — | — | ❌ changed | ⚠ endpoint OK, group/metadata changed | ❌ changed |
| framework error handling | — | — | — | ✅ | ✅ | ❌ 500 |
| AOT/trim (enum infra) | ✅ Native AOT verified (§8) | ✅ | ✅ | ⚠ RDF itself is MOA's blocker | same | same |
| runtime speed | ✅ ≥ baseline after bucketing | same | baseline | +0.3–0.5 µs/request binding | +0.05 µs over A | ≈ A |
| allocations | 0 in codec | 0 | Enum.ToString 24 B | +~120 B/request | +~200 B/request | +~80 B/request |
| generated code volume | ~5% less than Specialized | most | none | binding models | + 2 filters | binding models |
| runtime library complexity | small (3 types) | none | none | none | none | none |
| maintenance | policy in runtime, data generated | policy duplicated per enum | — | moderate | higher (subtle short-circuit rule) | — |

## 8. Native AOT and trimming

Probe: `EnumSpike.Aot` (references the Generic and Specialized bench contracts; source-generated
`JsonSerializerContext`s in the probe assembly). It covers only the enum infrastructure — not MOA's
endpoint mapping.

| experiment | .NET 10 | .NET 11 |
|---|---|---|
| Roslyn trim/AOT analyzers on `EnumSpike.Runtime` (`IsAotCompatible`) and the probe | 0 warnings | 0 warnings |
| AOT/trim analyzers on the generated contract libraries (all modes) | 2 warnings, both in MOA's existing `ServiceCollectionExtensions.cs:234` (`MapGet(…, Delegate)`), identical in Baseline | same |
| `PublishTrimmed`, `TrimMode=full`, self-contained: ILLink warnings | **0** | **0** |
| trimmed binary: 17 checks (codecs, generic + specialized converters, adapters, dictionary keys, composed structural classifier, token classifier, ordinal rejection, undefined-value failure) | **all pass** | **all pass** |
| `PublishAot` (ILC + MSVC link): IL/AOT warnings | **0** | **0** |
| Native AOT binary: same 17 checks, `RuntimeFeature.IsDynamicCodeSupported == false` | **all pass** (3.3 MB exe) | **all pass** (3.1 MB exe) |

Findings: the prototypes use only compile-time mappings, closed generic types and static abstract
members; no reflection, `MakeGenericType` or dynamic code **[verified by analyzers and trimming]**.
The composed classifier works with a source-generated resolver because it only copies options and
inserts `JsonStringEnumConverter<TCase>` instances, which are AOT-safe **[verified under trimming]**.
Native AOT was verified end to end on both frameworks: ILC reports no warnings and the native
binary (no dynamic code) passes every check **[verified]**. This applies to the enum infrastructure
only; it does **not** mean MOA is AOT-compatible.

Toolchain note: Native AOT on Windows needs the MSVC linker (“Desktop development with C++” /
VS Build Tools `VCTools`). With ILCompiler 10.0.15 `vswhere.exe` must also be on `PATH`
(`C:\Program Files (x86)\Microsoft Visual Studio\Installer`); ILCompiler 11.0.0 finds it itself.
MOA's own AOT blockers (reflection-based Request Delegate Factory via `MapGet(…, Delegate)`,
startup registration) are unchanged and out of scope; parameter adapters work with RDF today and
would be compatible with the Request Delegate Generator because they follow the `IParsable<T>`
pattern **[assumption]**.

## 9. Recommended strategy

1. **Codec**: generate one codec per generated enum implementing a static-abstract
   `IEnumCodec<TEnum>`; reuse a single runtime `CodecEnumJsonConverter<TEnum,TCodec>` and
   `EnumParameter<TEnum,TCodec>`. Emit per-length methods above a spelling threshold (64 in the
   prototype). Do not touch mapped enums.
2. **Unions**: keep native C# unions. For unions with a generated enum case, generate a classifier
   factory: ≥2 object cases → native `JsonUnionTypeStructuralClassifier` over shadow options with
   `JsonStringEnumConverter<TCase>(null, false)` per enum case; otherwise a token-type switch.
   Discriminator classifiers keep the exact mapping switch and fall back to the discriminator enum
   codecs, rejecting spellings accepted by more than one case.
3. **Bodies**: ship `[FromBody]` for scalar/enum JSON bodies as an independent fix (and note the
   broader `string` body defect).
4. **Binding**: approach A (adapters + internal binding models projected to the public models) is the
   only framework-owned option. Whether to add the filter shim, and whether the filter/metadata change
   is acceptable at all, is a maintainer decision (§10, D1).
5. **Wire policy rollout**: the measured breaks (§5) exceed “ordinal removal only”. The spike does not
   choose a rollout; options are listed in §10, D2.

## 10. Decisions requiring maintainer approval

- **D1 — Filters and metadata.** Every binding approach changes `EndpointFilterInvocationContext`
  arguments and ApiExplorer/`IParameterBindingMetadata` types for operations with enum
  path/query/header/form inputs. Options: (a) accept and document; (b) A+shim (endpoint-level filters
  preserved; group-level filters and metadata still change; +~0.05–0.15 µs and ~80 B per request);
  (c) restrict new binding to an opt-in; (d) keep `Enum.TryParse` binding for parameters (no authored
  values in URLs/headers/forms).
- **D2 — JSON/binding wire changes beyond ordinals** (§5.2/5.4): canonical output; rejection of
  whitespace-padded, comma-combined and case-ambiguous inputs; reinterpretation of authored numeric
  strings and of non-idempotent-normalization spellings. Options per item: accept; add a lowest-precedence
  compatibility tolerance (e.g. trimmed retry — cheap, generation-time safe; comma-combinations should
  not be preserved); or put the new policy behind an opt-in / major version.
- **D3 — Union-read enums becoming lenient** (`"OnHold"`, discriminator `"Created"` now accepted):
  required by “semantics must not depend on union participation” but changes established union
  rejection behaviour.
- **D4 — Identifier collisions**: suffixing (`A`, `A2`) only affects contracts that do not compile on
  master; approve the scheme or keep MOA014-style diagnostics.
- **D5 — Public surface**: codecs/converters/classifiers must be public for split-assembly layouts.
- **D6 — Case-insensitive semantics on .NET Framework compiler hosts**: generation-time folding
  matched runtime `OrdinalIgnoreCase` on .NET hosts; on a .NET Framework host (VS) non-ASCII results
  could differ **[assumption]**. Options: ASCII-only case-insensitive fallback, or generated code that
  re-checks ambiguity at runtime for non-ASCII inputs.
- **D7 — enum + string / multiple-enum unions** (rejected today): aliases change selection
  (`"Available"` → enum vs string depending on policy); if ever supported, union classification
  should probably use authored values only.
- **D8 — Undefined values on write**: a JSON exception during response serialization (currently a
  number is written).

## 11. Implementation plan (independently reviewable increments)

1. `[FromBody]` for scalar/enum JSON bodies (+ generator and integration tests). No public API change.
2. Runtime: `IEnumCodec<T>`, `CodecEnumJsonConverter<T,TCodec>`, `EnumParameter<T,TCodec>` (+ unit tests).
3. Generator: codec emission (precedence, dedup, bucketing, escaping, collisions per D4) + generator
   tests ported from `EnumSpike.Generator.Tests`. Not yet wired to converters.
4. Generator: switch generated enums to the codec converter; union classifiers (structural
   composition, token, discriminator aliases); migrate the pinned union tests; JSON matrix tests.
5. Generator: binding adapters + internal binding models for path, `[AsParameters]` and multipart
   (+ shim per D1), required-field filter index updates; HTTP matrix on both frameworks.
6. Docs, migration notes and changelog per D2/D3.

## 12. Reproduction

From `spikes/enum-codecs/` (SDK 11.0.100):

```bash
# Generator-level codec tests (net10.0 + net11.0)
dotnet test EnumSpike.Generator.Tests

# Compatibility matrix: every mode x both frameworks -> results/*.tsv
./scripts/run-matrix.sh
python scripts/compare.py                    # -> results/compat-<Mode>.md

# Benchmarks (contracts regenerated from scripts/make-bench-contract.py)
python scripts/make-bench-contract.py && python scripts/make-codec-benchmarks.py
dotnet build bench/EnumSpike.Benchmarks -c Release
dotnet run -c Release -f net10.0 --project bench/EnumSpike.Benchmarks --no-build -- --filter "*"
dotnet run -c Release -f net11.0 --project bench/EnumSpike.Benchmarks --no-build -- --filter "*"
python scripts/summarize-bench.py            # -> results/bench-summary.md

# AOT / trimming probe
dotnet publish EnumSpike.Aot -c Release -f net10.0 -r win-x64
```

Generator modes are selected with `-p:EnumCodecMode=Baseline|BodyFix|Generic|Specialized` on
`EnumSpike.Tests`; any other project opts in with `<MinimalOpenApiExperimentalEnumCodecs>` plus
`<CompilerVisibleProperty Include="MinimalOpenApiExperimentalEnumCodecs" />`.
