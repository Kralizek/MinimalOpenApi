#!/usr/bin/env bash
# Legacy-compiled library consumed by a Native AOT host (#128, phase 5).
#
# Compiles the Billing full API library of sample/ClassLibrary with a compiler host without pre-compilation
# source output (default SDK 10.0.100, Roslyn 5.0: single-phase generation), against the freshly packed
# package. A host built with the repository's SDK references the compiled assembly (not the project), so the
# library keeps its legacy generated code. The script checks that:
#   - the JIT host serves the legacy library's endpoint (legacy behaviour is retained);
#   - publishing the host with PublishAot=true fails with error MOA028 naming the library and the reason, so the
#     unavailable Native AOT capability fails the build instead of the published application at run time.
#
# Usage: scripts/smoke-test-legacy-library.sh [new-output-directory] [port] [legacy-sdk] [package-feed]
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
out="${1:-$repo_root/artifacts/legacy-library}"
port="${2:-5199}"
legacy_sdk="${3:-10.0.100}"
feed="$(cd "${4:-$repo_root/artifacts}" && pwd)"
if [[ -e "$out" ]]; then
  echo "Output path already exists; choose a new directory: $out" >&2
  exit 1
fi
shopt -s nullglob
packages=("$feed"/MinimalOpenAPI.*.nupkg)
[[ ${#packages[@]} -eq 1 ]] || { echo "Expected exactly one MinimalOpenAPI package in $feed" >&2; exit 1; }
version="$(basename "${packages[0]}" .nupkg)"
version="${version#MinimalOpenAPI.}"
mkdir -p "$out/library" "$out/host"
out="$(cd "$out" && pwd)"
export NUGET_PACKAGES="$out/packages"
billing="$repo_root/sample/ClassLibrary/Billing"

cat > "$out/Directory.Build.props" <<'XML'
<Project>
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
XML
printf '<Project />\n' > "$out/Directory.Packages.props"
printf '<Project />\n' > "$out/Directory.Build.targets"

# The library, compiled by the legacy compiler host.
printf '{ "sdk": { "version": "%s", "rollForward": "disable" } }\n' "$legacy_sdk" > "$out/library/global.json"
cat > "$out/library/Billing.csproj" <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <RootNamespace>Billing</RootNamespace>
  </PropertyGroup>
  <ItemGroup>
    <FrameworkReference Include="Microsoft.AspNetCore.App" />
    <PackageReference Include="MinimalOpenAPI" Version="$version" />
    <Compile Include="$billing/*.cs" />
    <OpenApi Include="$billing/openapi.yaml" Namespace="Billing" />
  </ItemGroup>
</Project>
XML
(cd "$out/library" && dotnet --version > "$out/library-sdk.txt" &&
  dotnet build -c Release -p:RestoreAdditionalProjectSources="$feed" -o "$out/library/bin-out" > "$out/library-build.log" 2>&1) || {
  cat "$out/library-build.log" >&2
  exit 1
}
echo "Library compiled by SDK $(cat "$out/library-sdk.txt")"

# The host, built by the repository's SDK, referencing the compiled library.
cp "$repo_root/global.json" "$out/host/global.json"
cat > "$out/host/Host.csproj" <<XML
<Project Sdk="Microsoft.NET.Sdk.Web">
  <ItemGroup>
    <PackageReference Include="MinimalOpenAPI" Version="$version" />
    <Reference Include="Billing" HintPath="$out/library/bin-out/Billing.dll" />
  </ItemGroup>
</Project>
XML
cat > "$out/host/Program.cs" <<'CS'
using MinimalOpenAPI;

var builder = WebApplication.CreateSlimBuilder(args);
builder.Services.AddMinimalOpenApi();
var app = builder.Build();
app.MapMinimalOpenApiEndpoints();
app.Run();
CS
cd "$out/host"
dotnet --version > "$out/host-sdk.txt"
dotnet build -c Release -p:RestoreAdditionalProjectSources="$feed" > "$out/host-build.log" 2>&1 || {
  cat "$out/host-build.log" >&2
  exit 1
}
if grep -qE '(warning|error) MOA028' "$out/host-build.log"; then
  echo "A JIT host build reported MOA028" >&2
  exit 1
fi

pid=""
trap 'if [[ -n "$pid" ]]; then kill "$pid" 2>/dev/null || true; wait "$pid" 2>/dev/null || true; fi' EXIT
dotnet bin/Release/net10.0/Host.dll --urls "http://127.0.0.1:$port" > "$out/host.log" 2>&1 &
pid=$!
for _ in $(seq 1 60); do
  curl --silent --output /dev/null "http://127.0.0.1:$port/billing/invoices/2" && break
  sleep 0.5
done
response="$(curl --silent --show-error --fail "http://127.0.0.1:$port/billing/invoices/2")"
[[ "$response" == *'"total":21'* ]] || { echo "Unexpected response: $response" >&2; cat "$out/host.log" >&2; exit 1; }
kill "$pid"
wait "$pid" || true
pid=""
echo "JIT host serves the legacy library: $response"

# Publishing the host natively fails with the library's limitation (MOA028 is an error when publishing with
# Native AOT or trimming), without --warnaserror.
if dotnet publish -c Release -r "$(dotnet --info | sed -n 's/^[[:space:]]*RID:[[:space:]]*//p' | tr -d '\r')" \
  -p:PublishAot=true -p:RestoreAdditionalProjectSources="$feed" -o "$out/publish" > "$out/host-publish.log" 2>&1; then
  echo "PublishAot succeeded with a legacy-compiled library" >&2
  exit 1
fi
moa028="$(grep -m1 -oE 'error MOA028: [^[]*' "$out/host-publish.log" || true)"
[[ -n "$moa028" ]] || { echo "PublishAot did not fail with error MOA028" >&2; tail -40 "$out/host-publish.log" >&2; exit 1; }
[[ "$moa028" == *Billing* ]] || { echo "MOA028 does not name the library: $moa028" >&2; exit 1; }
# The reason is the library's recorded single-phase limitation, not an unknown or another compatibility problem.
legacy_reason='it was compiled by a compiler without pre-compilation source output (Roslyn 5.9 or later, as in the .NET SDK 10.0.400 or later, is required), so the Request Delegate Generator could not see its endpoints'
[[ "$moa028" == *"$legacy_reason"* ]] || { echo "MOA028 does not give the legacy single-phase reason: $moa028" >&2; exit 1; }
echo "$moa028"
echo "Legacy library smoke test passed (library SDK $(cat "$out/library-sdk.txt"), host SDK $(cat "$out/host-sdk.txt"))"
