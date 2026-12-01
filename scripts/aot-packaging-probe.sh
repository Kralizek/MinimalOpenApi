#!/usr/bin/env bash
# Compiler-version-specific analyzer packaging probe for issue #128 (tests/Aot/Packaging).
#
# Packs a generator built twice from one engine (analyzers/dotnet/roslyn4.11/cs: regular pipeline,
# analyzers/dotnet/roslyn5.9/cs: pre-compilation pipeline), plus a single-asset variant that detects the
# pre-compilation API at run time. It then builds and runs a multi-targeted consumer with every installed
# SDK of the list, as a package reference, an adaptive package reference and project references, and
# reports per build: the compiler, the analyzer passed to csc, analyzer-loading diagnostics and which
# pipeline ran. Finally it simulates an IDE whose compiler is older than the SDK's (the SDK selects the
# analyzer folder; the IDE's own compiler loads it) by forcing CompilerApiVersion above the compiler.
#
# Usage: scripts/aot-packaging-probe.sh [output-dir] [sdk-version ...]
#   output-dir   defaults to artifacts/aot-packaging-probe; summary.md there is the report.
#   sdk-version  defaults to 10.0.100 10.0.303 10.0.404 11.0.100 (Roslyn 5.0, 5.6, 5.9, 5.12); SDKs that
#                are not installed are skipped.
set -eu  # no pipefail: report greps may match nothing; build failures are captured explicitly

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
probe="$repo_root/tests/Aot/Packaging"
out="${1:-$repo_root/artifacts/aot-packaging-probe}"
shift || true
sdks=("$@")
if (( ${#sdks[@]} == 0 )); then
  sdks=(10.0.100 10.0.303 10.0.404 11.0.100)
fi

rm -rf "$out"
mkdir -p "$out/feed"
out="$(cd "$out" && pwd)"
export NUGET_PACKAGES="$(cygpath -m "$out/packages" 2>/dev/null || echo "$out/packages")"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

echo "::group::Pack"
dotnet pack "$probe/Package/MoaPackagingProbe.csproj" -c Release -o "$out/feed" > "$out/pack.log" 2>&1
dotnet pack "$probe/Package/MoaPackagingProbe.Adaptive.csproj" -c Release -o "$out/feed" >> "$out/pack.log" 2>&1
echo "::endgroup::"

installed="$(dotnet --list-sdks | awk '{print $1}')"
dotnet_root="$(dirname "$(command -v dotnet)")"

roslyn_of() {
  grep -a -oE '[45]\.[0-9]+\.[0-9]+(-[0-9a-z.]+)?\+[0-9a-f]{7}' "$dotnet_root/sdk/$1/Roslyn/bincore/Microsoft.CodeAnalysis.dll" 2>/dev/null | head -1 | sed -E 's/[-+].*//'
}

# A path the dotnet host understands (C:/... under Git Bash on Windows).
native_path() { cygpath -m "$1" 2>/dev/null || echo "$1"; }

rows=()
details=()

# probe <label> <sdk> <mode> [extra msbuild args...]
probe_build() {
  local label="$1" sdk="$2" mode="$3"
  shift 3
  local work="$out/consumers/$label"
  rm -rf "$work"
  mkdir -p "$work"
  cp "$probe/Consumer/"* "$work/"
  # A clean consumer: none of the repository's Directory.* files (central package management, MinVer).
  echo '<Project />' > "$work/Directory.Build.props"
  echo '<Project />' > "$work/Directory.Build.targets"
  echo '<Project><PropertyGroup><ManagePackageVersionsCentrally>false</ManagePackageVersionsCentrally></PropertyGroup></Project>' > "$work/Directory.Packages.props"
  printf '{ "sdk": { "version": "%s", "rollForward": "disable" } }\n' "$sdk" > "$work/global.json"
  cat > "$work/nuget.config" <<EOF
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="probe" value="$(native_path "$out/feed")" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
</configuration>
EOF
  local tfms="net10.0;net11.0"
  [[ "$sdk" == 10.* ]] && tfms="net9.0;net10.0"

  local status="ok"
  (cd "$work" && dotnet build -c Release -v:n -p:ProbeMode="$mode" -p:ProbeRoot="$(native_path "$probe")" -p:ProbeSdkBand="${sdk%%.*}" "$@" > build.log 2>&1) || status="FAILED"

  # The analyzer arguments of the consumer's csc invocations (one per target framework).
  local analyzers
  analyzers="$(grep -E 'csc(\.dll|\.exe)? .*/out:obj' "$work/build.log" | grep -oE '/analyzer:[^ ]*MoaPackagingProbe\.Generator\.dll' \
    | sed -E 's#.*[/\\]analyzers[/\\]dotnet[/\\]([^/\\]+)[/\\].*#package:analyzers/dotnet/\1#; s#.*MoaPackagingProbe[.]Generator[.](Roslyn[0-9]+|Adaptive)[/\\].*#project:\1#' \
    | sort | uniq -c | awk '{printf "%s csc calls: %s; ", $1, $2}')"
  # Exactly one generator per compilation: the most probe generators any single csc call received.
  analyzers+="max per call: $(grep -E 'csc(\.dll|\.exe)? .*/out:obj' "$work/build.log" | awk '{ print gsub(/MoaPackagingProbe[.]Generator[.]dll/, "") }' | sort -n | tail -1)"
  local diagnostics
  diagnostics="$(grep -oE '(warning|error) (CS8032|CS9057|CS8784|CS8785|AD0001|CS0101|CS0103|CS0234|CS0246|NU[0-9]{4}|RS[0-9]{4})' "$work/build.log" | sort | uniq -c | awk '{printf "%s %s×%s; ", $2, $3, $1}')"
  local runs=""
  if [[ "$status" == "ok" ]]; then
    IFS=';' read -ra tf <<< "$tfms"
    for t in "${tf[@]}"; do
      runs+="**$t**: $(cd "$work" && DOTNET_ROLL_FORWARD=Major dotnet "bin/Release/$t/Consumer.dll" 2>&1 | head -1)<br>"
    done
  fi
  rows+=("| $label | $sdk | $(roslyn_of "$sdk") | $mode | $status | ${analyzers:-none} | ${diagnostics:-none} | ${runs:-—} |")
  if [[ "$status" != "ok" ]]; then
    details+=("### $label" "" '```' "$(grep -oE '(error|warning) (CS|AD)[0-9]+: .*' "$work/build.log" | sed -E 's/ \[[^]]*\]$//' | sort -u | head -6)" '```' "")
  fi
}

for sdk in "${sdks[@]}"; do
  if ! grep -qx "$sdk" <<< "$installed"; then
    rows+=("| — | $sdk | — | — | not installed | — | — | — |")
    continue
  fi
  for mode in package adaptive project; do
    echo "::group::SDK $sdk, $mode"
    probe_build "$sdk-$mode" "$sdk" "$mode"
    echo "::endgroup::"
  done
done

# An IDE host older than the SDK: the SDK resolves the analyzer folder for its own compiler, the IDE loads
# it into an older one. Simulated with the oldest installed SDK and a forced CompilerApiVersion.
for sdk in "${sdks[@]}"; do
  if grep -qx "$sdk" <<< "$installed" && [[ "$(roslyn_of "$sdk")" < "5.9" ]]; then
    for mode in package adaptive; do
      echo "::group::Simulated older host: SDK $sdk, $mode, CompilerApiVersion=roslyn5.12"
      probe_build "older-host-$sdk-$mode" "$sdk" "$mode" -p:CompilerApiVersion=roslyn5.12
      echo "::endgroup::"
    done
    break
  fi
done

{
  echo "# Analyzer packaging probe (#128)"
  echo
  echo "Generated $(date -u +%Y-%m-%dT%H:%MZ) from $(git -C "$repo_root" rev-parse --short HEAD 2>/dev/null || echo 'an unknown commit')."
  echo "Packages: \`MoaPackagingProbe\` (analyzers/dotnet/roslyn4.11/cs and roslyn5.9/cs) and \`MoaPackagingProbe.Adaptive\` (analyzers/dotnet/cs)."
  echo
  echo "| Build | SDK | Roslyn | Mode | Build | Analyzer per csc call | Analyzer and duplicate diagnostics | Pipeline that ran (per TFM) |"
  echo "|---|---|---|---|---|---|---|---|"
  printf '%s\n' "${rows[@]}"
  echo
  if (( ${#details[@]} > 0 )); then
    echo "## Failed builds"
    echo
    printf '%s\n' "${details[@]}"
  fi
} > "$out/summary.md"

cat "$out/summary.md"
