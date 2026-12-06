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
# Usage: scripts/generator-orchestration-probe.sh [new-output-dir] [sdk-version-or-dotnet ...]
#   output-dir  defaults to artifacts/generator-orchestration-probe; summary.md there is the report.
#   sdk-version-or-dotnet  exact installed SDK versions (e.g. 10.0.100, 10.0.404, 11.0.100)
#               or separate dotnet executables. Defaults to dotnet on PATH.
#               The consumer is built outside the repository, so the repository's global.json does not apply.
#   MINIMALOPENAPI_PROBE_PACKAGE  exact prebuilt .nupkg to test instead of packing from source.
set -u

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
out="${1:-$repo_root/artifacts/generator-orchestration-probe}"
shift || true
dotnets=("$@")
if (( ${#dotnets[@]} == 0 )); then
  dotnets=("$(command -v dotnet)")
fi

mkdir -p "$(dirname "$out")" && mkdir "$out" && mkdir "$out/feed" || exit 1
out="$(cd "$out" && pwd)"
export NUGET_PACKAGES="$out/packages"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
if [[ -n "${MINIMALOPENAPI_PROBE_PACKAGE:-}" ]]; then
  package="$(basename "$MINIMALOPENAPI_PROBE_PACKAGE")"
  if [[ "$package" != MinimalOpenAPI.*.nupkg ]]; then
    echo "Expected a MinimalOpenAPI .nupkg, got $package" >&2
    exit 1
  fi
  version="${package#MinimalOpenAPI.}"
  version="${version%.nupkg}"
  cp "$MINIMALOPENAPI_PROBE_PACKAGE" "$out/feed/" || exit 1
  package_origin="from supplied artifact (SHA-256 $(sha256sum "$out/feed/$package" | cut -d' ' -f1))"
else
  version="0.0.0-orchestration.$(date +%s)"
  echo "::group::Pack $version"
  if ! (cd "$repo_root" && dotnet pack src/MinimalOpenAPI/MinimalOpenAPI.csproj -c Release -o "$out/feed" -p:MinVerVersionOverride="$version") > "$out/pack.log" 2>&1; then
    tail -n 60 "$out/pack.log" >&2
    exit 1
  fi
  echo "::endgroup::"
  package_origin="packed from $(cd "$repo_root" && git rev-parse --short HEAD)"
fi

summary="$out/summary.md"
{
  echo "# Generator orchestration probe (#128)"
  echo
  echo "Package \`MinimalOpenAPI $version\` $package_origin, consumer \`sample/SmokeTest\` with \`EnableRequestDelegateGenerator=true\`."
  echo
  echo "| SDK | Compiler | Mode | TFM | Build | RDG interceptors | MOA027 | Other warnings | HTTP |"
  echo "|---|---|---|---|---|---|---|---|---|"
} > "$summary"

port=5310
failed=0
index=0
for tool in "${dotnets[@]}"; do
  index=$((index + 1))
  sdk_dir="$out/sdk-$index"
  mkdir "$sdk_dir" || exit 1
  if [[ "$tool" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
    printf '{"sdk":{"version":"%s","rollForward":"disable"}}\n' "$tool" > "$sdk_dir/global.json"
    tool=dotnet
  fi
  dotnet="$(command -v "$tool")" || exit 1
  sdk="$(cd "$sdk_dir" && "$dotnet" --version)" || exit 1
  dotnet_root="$(dirname "$(readlink -f "$dotnet")")"
  compiler="$("$dotnet" "$dotnet_root/sdk/$sdk/Roslyn/bincore/csc.dll" -version 2>/dev/null | head -1)"
  if [[ ! "$compiler" =~ ^([0-9]+)\.([0-9]+)\. ]]; then
    echo "Cannot determine Roslyn version for SDK $sdk" >&2
    exit 1
  fi
  compiler_major="${BASH_REMATCH[1]}"
  compiler_minor="${BASH_REMATCH[2]}"
  tfms="net10.0"
  if [[ "${sdk%%.*}" -ge 11 ]]; then
    tfms="net10.0;net11.0"
  fi

  for mode in default false reflection-free; do
    work="$sdk_dir/consumer-$sdk-$mode"
    cp -r "$repo_root/sample/SmokeTest" "$work"
    rm -rf "$work/bin" "$work/obj"
    sed -i 's#<add key="local-artifacts" value="[^"]*" />#<add key="local-artifacts" value="../../feed" />#' "$work/nuget.config"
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
    if (( build_exit != 0 )); then
      echo "Build failed for SDK $sdk ($mode); log: $work/build.log" >&2
      tail -n 60 "$work/build.log" >&2
    fi

    IFS=';' read -ra tfm_list <<< "$tfms"
    for tfm in "${tfm_list[@]}"; do
      status=ok
      if (( build_exit != 0 )); then
        status="**failed** (see sdk-$index/consumer-$sdk-$mode/build.log)"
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
      expected_interceptors=4
      expected_moa027=no
      if [[ "$mode" == false ]] || (( compiler_major < 5 || (compiler_major == 5 && compiler_minor < 9) )); then
        expected_interceptors=0
        expected_moa027=yes
      fi
      if (( build_exit == 0 )) && [[ "$interceptors" != "$expected_interceptors" || "$moa027" != "$expected_moa027" ]]; then
        status="**unexpected orchestration**"
        failed=1
      fi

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
        if [[ "$mode" == reflection-free && "$expected_moa027" == yes ]]; then
          # Single-phase generation has no JSON contexts, so payloads need reflection: expected to fail.
          http="$http (expected without generated JSON contexts)"
        elif [[ "$ping" != 200 || "$items" != 200 || "$bad" != 400 ]]; then
          failed=1
        fi
      elif (( build_exit == 0 )); then
        echo "Build succeeded but did not produce $dll" >&2
        failed=1
      fi

      echo "| $sdk | $compiler | $mode | $tfm | $status | $interceptors | $moa027 | ${warnings:-none} | $http |" >> "$summary"
    done
  done
done

cat "$summary"
exit $failed
