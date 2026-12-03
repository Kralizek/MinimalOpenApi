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
# Usage: scripts/generator-orchestration-probe.sh [output-dir] [dotnet ...]
#   output-dir  defaults to artifacts/generator-orchestration-probe; summary.md there is the report.
#   dotnet      dotnet executables to build with (default: dotnet on PATH). Install older SDKs side by side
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

rm -rf "$out"
mkdir -p "$out/feed"
out="$(cd "$out" && pwd)"
export NUGET_PACKAGES="$out/packages"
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
for dotnet in "${dotnets[@]}"; do
  sdk="$(cd "$out" && "$dotnet" --version)"
  dotnet_root="$(dirname "$(readlink -f "$dotnet")")"
  compiler="$("$dotnet" "$dotnet_root/sdk/$sdk/Roslyn/bincore/csc.dll" -version 2>/dev/null | head -1)"
  tfms="net10.0"
  if [[ "${sdk%%.*}" -ge 11 ]]; then
    tfms="net10.0;net11.0"
  fi

  for mode in default false reflection-free; do
    work="$out/consumer-$sdk-$mode"
    cp -r "$repo_root/sample/SmokeTest" "$work"
    rm -rf "$work/bin" "$work/obj"
    sed -i "s#<add key=\"local-artifacts\" value=\"[^\"]*\" />#<add key=\"local-artifacts\" value=\"$out/feed\" />#" "$work/nuget.config"
    sed -i "s#<TargetFramework>net10.0</TargetFramework>#<TargetFrameworks>$tfms</TargetFrameworks>#" "$work/SmokeTest.csproj"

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
        items="$(curl -s -o /dev/null -w '%{http_code}' "http://127.0.0.1:$port/tenants/$(cat /proc/sys/kernel/random/uuid)/items")"
        bad="$(curl -s -o /dev/null -w '%{http_code}' -X POST -H 'content-type: application/json' -d '{' "http://127.0.0.1:$port/accounts")"
        kill "$pid" 2>/dev/null
        wait "$pid" 2>/dev/null
        http="GET /ping $ping, GET items $items, malformed POST $bad"
        if [[ "$mode" == reflection-free && "$moa027" == yes ]]; then
          # Single-phase generation has no JSON contexts, so payloads need reflection: expected to fail.
          http="$http (expected without generated JSON contexts)"
        elif [[ "$ping" != 200 ]]; then
          failed=1
        fi
      fi

      echo "| $sdk | $compiler | $mode | $tfm | $status | $interceptors | $moa027 | ${warnings:-none} | $http |" >> "$summary"
    done
  done
done

cat "$summary"
exit $failed
