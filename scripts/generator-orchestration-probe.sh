#!/usr/bin/env bash
# Generator orchestration probe (#128): which orchestration the packed MinimalOpenAPI generator selects on
# each compiler, and whether the consumer still builds and serves requests.
#
# Packs MinimalOpenAPI, then for every given SDK builds a copy of sample/SmokeTest as a package consumer
# (net10.0, plus net11.0 on SDK 11 or later) with the Request Delegate Generator enabled, once with the default
# orchestration, once with MinimalOpenApiPreCompilation=false, and once with the default orchestration and
# reflection-based System.Text.Json disabled (JsonSerializerIsReflectionEnabledByDefault=false, "reflection-free"),
# where only generated JSON contexts can serialize payloads. Per build it reports the compiler version,
# MOA027, other warnings, how many of MinimalOpenAPI's Map* calls the Request Delegate Generator intercepted
# (only possible when the generated endpoints are emitted before compilation), and HTTP checks against the
# running app.
#
# Usage: scripts/generator-orchestration-probe.sh [output-dir] [dotnet-or-sdk ...]
#   output-dir  defaults to artifacts/generator-orchestration-probe; summary.md there is the report.
#   dotnet-or-sdk  dotnet executables or installed SDK versions (default: dotnet on PATH). Install SDKs side by side
#               with dotnet-install.sh --install-dir, e.g. 10.0.100 (Roslyn 5.0) and 10.0.404 (Roslyn 5.9).
#               The consumer is built outside the repository, so the repository's global.json does not apply.
set -u

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
out="${1:-$repo_root/artifacts/generator-orchestration-probe}"
shift || true
dotnets=("$@")
if (( ${#dotnets[@]} == 0 )); then
  dotnets=("$(command -v dotnet)")
fi

if [[ -e "$out" ]]; then
  echo "Output path already exists; choose a new directory: $out" >&2
  exit 1
fi
mkdir -p "$out/feed"
out="$(cd "$out" && pwd)"
export NUGET_PACKAGES="$out/packages"
feed="$out/feed"
if command -v cygpath > /dev/null; then
  export NUGET_PACKAGES="$(cygpath -m "$NUGET_PACKAGES")"
  feed="$(cygpath -m "$feed")"
fi
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
version="0.0.0-orchestration.$(date +%s)"

echo "::group::Pack $version"
if ! (cd "$repo_root" && dotnet pack src/MinimalOpenAPI/MinimalOpenAPI.csproj -c Release -o "$out/feed" -p:MinVerVersionOverride="$version") > "$out/pack.log" 2>&1; then
  echo "pack failed, see $out/pack.log" >&2
  exit 1
fi
echo "::endgroup::"

summary="$out/summary.md"
{
  echo "# Generator orchestration probe (#128)"
  echo
  echo "Package \`MinimalOpenAPI $version\` from $(cd "$repo_root" && git rev-parse --short HEAD), consumer \`sample/SmokeTest\` with \`EnableRequestDelegateGenerator=true\`."
  echo
  echo "| SDK | Compiler | Mode | TFM | Build | RDG interceptors | MOA027 | Other warnings | HTTP |"
  echo "|---|---|---|---|---|---|---|---|---|"
} > "$summary"

port=5310
failed=0
for tool in "${dotnets[@]}"; do
  if [[ "$tool" =~ ^[0-9]+\.[0-9]+\.[0-9]+([.-].*)?$ ]]; then
    dotnet="$(command -v dotnet)"
    sdk="$tool"
  else
    dotnet="$tool"
    sdk="$(cd "$out" && "$dotnet" --version | tr -d '\r')"
  fi
  sdk_root="$("$dotnet" --list-sdks | tr -d '\r' | awk -v sdk="$sdk" '$1 == sdk { sub(/^[^[]*\[/, ""); sub(/\]$/, ""); print }')"
  if [[ -z "$sdk_root" ]]; then
    echo "SDK $sdk is not installed for $dotnet" >&2
    exit 1
  fi
  compiler="$("$dotnet" "$sdk_root/$sdk/Roslyn/bincore/csc.dll" -version 2>/dev/null | head -1 | tr -d '\r')"
  tfms="net10.0"
  if [[ "${sdk%%.*}" -ge 11 ]]; then
    tfms="net10.0;net11.0"
  fi

  for mode in default false reflection-free; do
    work="$out/consumer-$sdk-$mode"
    cp -r "$repo_root/sample/SmokeTest" "$work"
    rm -rf "$work/bin" "$work/obj"
    sed -i "s#<add key=\"local-artifacts\" value=\"[^\"]*\" />#<add key=\"local-artifacts\" value=\"$feed\" />#" "$work/nuget.config"
    sed -i "s#<TargetFramework>net10.0</TargetFramework>#<TargetFrameworks>$tfms</TargetFrameworks>#" "$work/SmokeTest.csproj"
    printf '{"sdk":{"version":"%s","rollForward":"disable"}}\n' "$sdk" > "$work/global.json"

    args=(-c Release -p:MinimalOpenAPIVersion="$version" -p:EnableRequestDelegateGenerator=true -p:EmitCompilerGeneratedFiles=true)
    if [[ "$mode" == false ]]; then
      args+=(-p:MinimalOpenApiPreCompilation=false)
    elif [[ "$mode" == reflection-free ]]; then
      args+=(-p:JsonSerializerIsReflectionEnabledByDefault=false)
    fi

    echo "::group::SDK $sdk, MinimalOpenApiPreCompilation=$mode"
    (cd "$work" && "$dotnet" build "${args[@]}" -v n) > "$work/build.log" 2>&1
    build_exit=$?
    echo "::endgroup::"
    if (( build_exit != 0 )); then
      # The logs are uploaded as CI artifacts; print the end of this one too, so the failure is visible in the job log.
      echo "Build failed for SDK $sdk (MinimalOpenApiPreCompilation=$mode); last lines of $work/build.log:" >&2
      tail -n 60 "$work/build.log" >&2
    fi

    IFS=';' read -ra tfm_list <<< "$tfms"
    for tfm in "${tfm_list[@]}"; do
      status=ok
      if (( build_exit != 0 )); then
        status="**failed** (see consumer-$sdk-$mode/build.log)"
        failed=1
      fi
      rdg_file="$(find "$work/obj/Release/$tfm/generated" -path '*RequestDelegateGenerator*' -name '*.cs' 2>/dev/null | head -1)"
      interceptors=0
      if [[ -n "$rdg_file" ]]; then
        interceptors="$(grep -c 'InterceptsLocationAttribute(1,' "$rdg_file")"
      fi
      moa027="$(grep -c "warning MOA027" "$work/build.log" | tr -d ' ')"
      [[ "$moa027" -gt 0 ]] && moa027="yes" || moa027="no"
      expected_interceptors=4
      [[ "$moa027" == yes ]] && expected_interceptors=0
      if (( build_exit == 0 && interceptors != expected_interceptors )); then
        echo "Expected $expected_interceptors RDG interceptors, got $interceptors ($sdk, $mode, $tfm)" >&2
        failed=1
      fi
      warnings="$(grep -oE "warning [A-Z]+[0-9]+" "$work/build.log" | grep -v MOA027 | sort | uniq -c | awk '{print $3" ×"$1}' | paste -sd ',' - | sed 's/,/, /g')"

      http="-"
      dll="$work/bin/Release/$tfm/SmokeTest.dll"
      if (( build_exit == 0 )) && [[ -f "$dll" ]]; then
        port=$((port + 1))
        (cd "$work" && DOTNET_ROLL_FORWARD=Major exec "$dotnet" "$dll" --urls "http://127.0.0.1:$port" > "$work/run-$tfm.log" 2>&1) &
        pid=$!
        for _ in $(seq 1 60); do
          curl -s -o /dev/null "http://127.0.0.1:$port/ping" && break
          sleep 0.5
        done
        ping="$(curl -s -o /dev/null -w '%{http_code}' "http://127.0.0.1:$port/ping")"
        items="$(curl -s -o /dev/null -w '%{http_code}' "http://127.0.0.1:$port/tenants/11111111-1111-1111-1111-111111111111/items")"
        bad="$(curl -s -o /dev/null -w '%{http_code}' -X POST -H 'content-type: application/json' -d '{' "http://127.0.0.1:$port/accounts")"
        kill "$pid" 2>/dev/null
        wait "$pid" 2>/dev/null
        http="GET /ping $ping, GET items $items, malformed POST $bad"
        if [[ "$mode" == reflection-free && "$moa027" == yes ]]; then
          # Single-phase generation has no JSON contexts, so payloads need reflection: expected to fail.
          http="$http (expected without generated JSON contexts)"
          if [[ "$ping" != 500 || "$items" != 500 || "$bad" != 500 ]]; then
            failed=1
          fi
        elif [[ "$ping" != 200 || "$items" != 200 || "$bad" != 400 ]]; then
          failed=1
        fi
      fi

      echo "| $sdk | $compiler | $mode | $tfm | $status | $interceptors | $moa027 | ${warnings:-none} | $http |" >> "$summary"
    done
  done
done

cat "$summary"
exit $failed
