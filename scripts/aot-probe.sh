#!/usr/bin/env bash
# Native AOT probe for issue #128 (tests/Aot).
#
# For each layout and target framework, this script
#   - Host: contracts in a class library, endpoints and handlers in the host with a JsonSerializerContext;
#   - SingleProject: everything in one project, without a JsonSerializerContext (it cannot see the contracts);
#   - Precompiled: SingleProject's generated files compiled as ordinary source with the MinimalOpenAPI
#     generator removed (design option B), so the Request Delegate Generator and the JSON source
#     generator see them, plus a JsonSerializerContext;
#   - PreCompilation: the same files, added by a source generator through Roslyn's experimental
#     RegisterPreCompilationSourceOutput instead of as Compile items;
#   1. publishes the app with PublishAot=true and records every trim/AOT warning, grouped by origin
#      (generated code, the MinimalOpenAPI runtime, the probe's own code, or the framework);
#   2. runs the self-test (tests/Aot/Shared/ProbeChecks.cs) against the JIT build and the native binary.
# It also builds the MinimalOpenAPI runtime and the contracts library with IsAotCompatible=true, so the
# Roslyn trim/AOT analyzers report what a library author would see.
#
# Every check passes on JIT; a check that fails only natively is an AOT gap. The script reports, it does
# not fail on gaps: it exits non-zero only when a JIT self-test fails.
#
# Usage:
#   scripts/aot-probe.sh [--docker] [output-dir]
#
#   --docker    run inside mcr.microsoft.com/dotnet/sdk:11.0-aot (needs Docker; works from Windows/macOS).
#               Without it the script runs in the current Linux environment, which needs the Native AOT
#               prerequisites (clang, zlib1g-dev) and the .NET 11 SDK.
#   output-dir  defaults to artifacts/aot-probe. summary.md there is the report.
#
# AOT_PROBE_REPORT_ONLY=1 rebuilds summary.md from the logs of an earlier run in output-dir.
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
image="${AOT_PROBE_IMAGE:-mcr.microsoft.com/dotnet/sdk:11.0-aot}"

if [[ "${1:-}" == "--docker" ]]; then
  shift
  out_rel="${1:-artifacts/aot-probe}"
  mkdir -p "$repo_root/$out_rel"
  # The repository is mounted read-only and copied without bin/obj, so the container never touches
  # the host's build outputs (their assets files carry host paths). NuGet packages are cached in a volume.
  # The image only ships the .NET 11 runtime; the ASP.NET Core 10 runtime is installed for the net10.0 JIT run.
  exec docker run --rm \
    -v "$repo_root:/src:ro" \
    -v "$repo_root/$out_rel:/out" \
    -v moa-aot-probe-nuget:/root/.nuget/packages \
    -e DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    -e DOTNET_NOLOGO=1 \
    -w /work \
    "$image" \
    bash -c 'set -e
      curl -sSL https://dot.net/v1/dotnet-install.sh | bash -s -- --channel 10.0 --runtime aspnetcore --install-dir "$(dirname "$(readlink -f "$(command -v dotnet)")")" > /dev/null
      tar -C /src --exclude=bin --exclude=obj --exclude=./artifacts --exclude=./spikes --exclude=./BenchmarkDotNet.Artifacts -cf - . | tar -xf -
      bash scripts/aot-probe.sh /out'
fi

out="${1:-$repo_root/artifacts/aot-probe}"
mkdir -p "$out"
out="$(cd "$out" && pwd)"
cd "$repo_root"

rid="linux-x64"
case "$(uname -m)" in
  aarch64|arm64) rid="linux-arm64" ;;
esac

variants=(Host SingleProject Precompiled PreCompilation AutoJson AutoJsonSplit)
frameworks=(net10.0 net11.0)
jit_failed=0

# Prints "<origin>\t<code>\t<location> — <message>" for each distinct trim/AOT warning of a build log, and
# for each Request Delegate Generator diagnostic (RDGxxx: an endpoint RDG skips falls back to reflection).
# The Roslyn analyzers and ILC report most warnings twice, at file(line,column) and file(line); one is kept.
warning_codes='IL[0-9]{4}|SYSLIB[0-9]{4}|RDG[0-9]{3}'
extract_warnings() {
  grep -E "warning ($warning_codes)" "$1" \
    | sed -E 's/ \[[^]]*\.csproj[^]]*\]$//' \
    | sort -u \
    | while IFS= read -r line; do
        code="$(grep -oE "warning ($warning_codes)" <<<"$line" | head -1 | sed 's/^warning //')"
        # Generated files are under obj/.../generated/MinimalOpenAPI/, or compiled as source by the
        # Precompiled layout from obj/generated/<tfm>/MinimalOpenAPI/. Generated types live in the
        # AotProbe.<Document> namespaces.
        # Output of other source generators in the same compilation (ASP.NET Core's validation generator, RDG,
        # System.Text.Json) is the framework's, even when it names the probe's types.
        if grep -qE '/(Microsoft\.Extensions\.Validation\.ValidationsGenerator|Microsoft\.AspNetCore\.Http\.RequestDelegateGenerator|System\.Text\.Json\.SourceGeneration)/|Microsoft\.Extensions\.Validation\.Generated\.|Microsoft\.AspNetCore\.Http\.Generated\.' <<<"$line"; then
          origin="other-generators"
        elif grep -qE '/generated/(net[0-9.]+/)?MinimalOpenAPI/|MinimalOpenAPI.Generator.MinimalOpenApiGenerator/|AotProbe\.(Json|Parameters|Files|Multipart|Unions|Configuration|Validation|Catalog)\.|MinimalOpenApiGenerated' <<<"$line"; then
          origin="generated"
        elif grep -qE '/src/MinimalOpenAPI/|MinimalOpenAPI\.(Enums|MinimalOpenApi|OpenApi|ServiceCollection|EndpointRouteBuilder|HandlerArgument)|: MinimalOpenAPI\.' <<<"$line"; then
          origin="runtime"
        elif grep -qE '/tests/Aot/|AotProbe\.' <<<"$line"; then
          origin="probe"
        else
          origin="framework"
        fi
        message="$(sed -E "s/^.*warning ($warning_codes): //" <<<"$line")"
        location="$(sed -E 's/: (Trim|AOT) analysis warning.*//; s/: warning (IL|SYSLIB|RDG).*//; s#^.*/(src|tests|generated)/#\1/#; s/\(([0-9]+),[0-9]+\)$/(\1)/' <<<"$line")"
        printf '%s\t%s\t%s — %s\n' "$origin" "$code" "$location" "$message"
      done \
    | awk -F'\t' '{
        # Key on origin, code and file(line); ILC warnings without a file location keep their message.
        split($3, parts, " — ")
        key = $1 FS $2 FS (parts[1] ~ /\([0-9]+\)$/ ? parts[1] : $3)
        if (!(key in seen)) { seen[key] = 1; print }
      }'
}

# Prints "passed/total" of a self-test phase, or why there is none.
#   "52/54 (2 xfail)": expected failures (XFAIL) are known gaps of the layout or runtime, not counted as failures.
phase_summary() {
  local line
  line="$(grep -E "^\[SUMMARY\] $2 " "$1" 2>/dev/null | head -1)"
  [[ -z "$line" ]] && { echo "no result"; return; }
  sed -E 's/^\[SUMMARY\] [a-z]+ ([0-9]+\/[0-9]+) passed, ([0-9]+) expected failures.*/\1 (\2 xfail)/' <<< "$line"
}

count_origin() { awk -F'\t' -v o="$2" '$1 == o' "$1" | wc -l | tr -d ' '; }

# AOT_PROBE_REPORT_ONLY=1 rebuilds summary.md from the logs of an earlier run in output-dir (for example after
# changing how warnings are classified) without building, publishing or running anything.
report_only="${AOT_PROBE_REPORT_ONLY:-}"

if [[ -z "$report_only" ]]; then
  echo "Generated $(date -u +%Y-%m-%dT%H:%MZ) on $rid with $(dotnet --version) from $(git -C "$repo_root" rev-parse --short HEAD 2>/dev/null || echo 'an unknown commit')." > "$out/environment.txt"
  echo "::group::Restore"
  dotnet restore tests/Aot/MinimalOpenAPI.Aot.Host/MinimalOpenAPI.Aot.Host.csproj -r "$rid" > "$out/restore.log" 2>&1
  dotnet restore tests/Aot/MinimalOpenAPI.Aot.SingleProject/MinimalOpenAPI.Aot.SingleProject.csproj -r "$rid" >> "$out/restore.log" 2>&1
  echo "::endgroup::"
fi

# ── Analyzer view: libraries marked IsAotCompatible ─────────────────────────────────────────────
analyzer_rows=()
for tfm in "${frameworks[@]}"; do
  echo "::group::IsAotCompatible analyzers ($tfm)"
  log="$out/analyzers-$tfm.log"
  # The MinimalOpenAPI runtime is built for net10.0 only in the project-reference layout; the packed
  # package carries a net11.0 build too, so both are analyzed here directly.
  if [[ -z "$report_only" ]]; then
    {
      dotnet build src/MinimalOpenAPI/MinimalOpenAPI.csproj -f "$tfm" -c Release --no-incremental -p:IsAotCompatible=true
      dotnet build tests/Aot/MinimalOpenAPI.Aot.Contracts/MinimalOpenAPI.Aot.Contracts.csproj -f "$tfm" -c Release --no-incremental -p:IsAotCompatible=true
    } > "$log" 2>&1 || true
  fi
  extract_warnings "$log" > "$out/analyzers-$tfm.warnings.tsv" || true
  analyzer_rows+=("| $tfm | $(count_origin "$out/analyzers-$tfm.warnings.tsv" generated) | $(count_origin "$out/analyzers-$tfm.warnings.tsv" runtime) |")
  echo "::endgroup::"
done

# ── Publish and run every variant ───────────────────────────────────────────────────────────────
rows=()
for variant in "${variants[@]}"; do
  project="tests/Aot/MinimalOpenAPI.Aot.$variant/MinimalOpenAPI.Aot.$variant.csproj"
  for tfm in "${frameworks[@]}"; do
    name="$variant-$tfm"
    dir="$out/$name"
    if [[ -n "$report_only" ]]; then
      publish="FAILED"
      grep -q '^\[SUMMARY\]' "$dir/native-selftest.log" 2>/dev/null && publish="ok"
      jit_summary="$(phase_summary "$dir/jit-selftest.log" combined) / $(phase_summary "$dir/jit-selftest.log" isolated) / $(phase_summary "$dir/jit-selftest.log" target)"
      extract_warnings "$dir/publish.log" > "$dir/warnings.tsv" || true
      rows+=("| $variant | $tfm | $jit_summary | $publish | $(phase_summary "$dir/native-selftest.log" combined) | $(phase_summary "$dir/native-selftest.log" isolated) | $(phase_summary "$dir/native-selftest.log" target) | $(count_origin "$dir/warnings.tsv" generated) | $(count_origin "$dir/warnings.tsv" runtime) | $(count_origin "$dir/warnings.tsv" probe) | $(count_origin "$dir/warnings.tsv" other-generators) | $(count_origin "$dir/warnings.tsv" framework) |")
      continue
    fi

    rm -rf "$dir"
    mkdir -p "$dir"

    echo "::group::JIT self-test ($name)"
    if dotnet run --project "$project" -f "$tfm" -c Release -- --self-test > "$dir/jit-selftest.log" 2>&1; then
      jit="pass"
    else
      jit="FAIL"
      jit_failed=1
    fi
    jit_summary="$(phase_summary "$dir/jit-selftest.log" combined) / $(phase_summary "$dir/jit-selftest.log" isolated) / $(phase_summary "$dir/jit-selftest.log" target)"
    echo "::endgroup::"

    echo "::group::Native AOT publish ($name)"
    if dotnet publish "$project" -f "$tfm" -r "$rid" -c Release \
         -p:AotProbePublish=true -p:TrimmerSingleWarn=false \
         -o "$dir/bin" > "$dir/publish.log" 2>&1; then
      publish="ok"
    else
      publish="FAILED"
    fi
    extract_warnings "$dir/publish.log" > "$dir/warnings.tsv" || true
    echo "::endgroup::"

    native_combined="not run"
    native_isolated="not run"
    native_target="not run"
    if [[ "$publish" == "ok" ]]; then
      echo "::group::Native self-test ($name)"
      timeout 120 "$dir/bin/MinimalOpenAPI.Aot.$variant" --self-test > "$dir/native-selftest.log" 2>&1 || true
      native_combined="$(phase_summary "$dir/native-selftest.log" combined)"
      native_isolated="$(phase_summary "$dir/native-selftest.log" isolated)"
      native_target="$(phase_summary "$dir/native-selftest.log" target)"
      echo "::endgroup::"
    fi

    rows+=("| $variant | $tfm | $jit_summary | $publish | $native_combined | $native_isolated | $native_target | $(count_origin "$dir/warnings.tsv" generated) | $(count_origin "$dir/warnings.tsv" runtime) | $(count_origin "$dir/warnings.tsv" probe) | $(count_origin "$dir/warnings.tsv" other-generators) | $(count_origin "$dir/warnings.tsv" framework) |")
  done
done

# ── Report ──────────────────────────────────────────────────────────────────────────────────────
{
  echo "# Native AOT probe (#128)"
  echo
  cat "$out/environment.txt" 2>/dev/null || echo "Generated from logs of an unknown run."
  echo
  echo "## Matrix"
  echo
  echo "Warnings are distinct trim/AOT warnings (IL2xxx, IL3xxx, SYSLIBxxxx) and Request Delegate Generator diagnostics (RDGxxx) from the Native AOT publish, by origin. *Other generators*: output of ASP.NET Core's and System.Text.Json's source generators in the same compilation."
  echo
  echo "| Layout | TFM | JIT (combined / isolated / target) | AOT publish | Native combined | Native isolated | Native target | Generated | MOA runtime | Probe | Other generators | Framework |"
  echo "|---|---|---|---|---|---|---|---|---|---|---|---|"
  printf '%s\n' "${rows[@]}"
  echo
  echo "## Analyzers with IsAotCompatible=true"
  echo
  echo "| TFM | Generated contracts | MOA runtime |"
  echo "|---|---|---|"
  printf '%s\n' "${analyzer_rows[@]}"

  for variant in "${variants[@]}"; do
    for tfm in "${frameworks[@]}"; do
      dir="$out/$variant-$tfm"
      echo
      echo "## $variant / $tfm"
      echo
      if [[ -f "$dir/native-selftest.log" ]] && grep -q '^\[SUMMARY\]' "$dir/native-selftest.log"; then
        echo "### Native failures, combined app (distinct causes)"
        echo
        if grep -q '^\[FAIL\] combined' "$dir/native-selftest.log"; then
          # One endpoint that cannot be built fails every request, so group the checks by cause.
          grep '^\[FAIL\] combined' "$dir/native-selftest.log" \
            | awk -F' [|] ' '{ cause = $4; sub(/^expected [0-9]+, got /, "got ", cause); count[cause]++ }
                END { for (cause in count) printf "- %d check(s): %s\n", count[cause], cause }' \
            | sort -t' ' -k2,2nr
        else
          echo "None."
        fi
        echo
        echo "### Native failures, one app per area"
        echo
        if grep -q '^\[FAIL\] isolated' "$dir/native-selftest.log"; then
          grep '^\[FAIL\] isolated' "$dir/native-selftest.log" | sed -E 's/^\[FAIL\] isolated \| /- /'
        else
          echo "None."
        fi
        if grep -qE '^\[X(FAIL|PASS)\] isolated' "$dir/native-selftest.log"; then
          echo
          echo "### Expected failures (XFAIL) and unexpected passes (XPASS), one app per area"
          echo
          grep -E '^\[X(FAIL|PASS)\] isolated' "$dir/native-selftest.log" | sed -E 's/^\[(X[A-Z]+)\] isolated \| /- **\1** /' | cut -c1-260
        fi
      else
        echo "### Native self-test"
        echo
        echo "The native binary did not report results. Last lines of its output:"
        echo
        echo '```'
        tail -n 20 "$dir/native-selftest.log" 2>/dev/null || tail -n 20 "$dir/publish.log"
        echo '```'
      fi
      echo
      echo "### Publish warnings (generated code, MOA runtime, probe)"
      echo
      if awk -F'\t' '$1 != "framework"' "$dir/warnings.tsv" | grep -q .; then
        awk -F'\t' '$1 != "framework" { printf "- **%s** `%s` %s\n", $1, $2, $3 }' "$dir/warnings.tsv"
      else
        echo "None."
      fi
    done
  done

  for tfm in "${frameworks[@]}"; do
    echo
    echo "## Analyzer warnings ($tfm)"
    echo
    if grep -q . "$out/analyzers-$tfm.warnings.tsv"; then
      awk -F'\t' '{ printf "- **%s** `%s` %s\n", $1, $2, $3 }' "$out/analyzers-$tfm.warnings.tsv"
    else
      echo "None."
    fi
  done
} > "$out/summary.md"

cat "$out/summary.md"
exit "$jit_failed"
