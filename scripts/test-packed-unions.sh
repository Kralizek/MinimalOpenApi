#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")/.."
shopt -s nullglob
packages=(artifacts/MinimalOpenAPI.*.nupkg)
if (( ${#packages[@]} != 1 )); then
  echo "Expected exactly one packed MinimalOpenAPI package in artifacts/." >&2
  exit 1
fi

version="${packages[0]#artifacts/MinimalOpenAPI.}"
version="${version%.nupkg}"
# HTTP tests that compile generated contracts against the packed package: schema unions, and generated
# enums (whose codecs, converter and binding adapters live in the package's runtime assembly).
projects=(
  tests/MinimalOpenAPI.UnionCompatibilityTests/MinimalOpenAPI.UnionCompatibilityTests.csproj
  tests/MinimalOpenAPI.EnumIntegrationTests/MinimalOpenAPI.EnumIntegrationTests.csproj
)

# Restore into an empty package cache: NuGet checks its global packages folder before any feed, so a
# MinimalOpenAPI package of the same version restored earlier would be used instead of the one in artifacts/.
packages_dir="$(mktemp -d)"
trap 'rm -rf "$packages_dir"' EXIT
export NUGET_PACKAGES="$packages_dir"

for project in "${projects[@]}"; do
  dotnet restore "$project" --configfile sample/SmokeTest/nuget.config "-p:PackedMinimalOpenApiVersion=$version"
  dotnet test "$project" --no-restore --configuration Release "-p:PackedMinimalOpenApiVersion=$version" --warnaserror
done

union_project="${projects[0]}"
dotnet restore "$union_project" --configfile sample/SmokeTest/nuget.config \
  "-p:PackedMinimalOpenApiVersion=$version" -p:TestWithPolySharp=true
dotnet test "$union_project" --no-restore --configuration Release --warnaserror \
  "-p:PackedMinimalOpenApiVersion=$version" -p:TestWithPolySharp=true
dotnet test "$union_project" --no-restore --configuration Release --warnaserror \
  "-p:PackedMinimalOpenApiVersion=$version" -p:TestWithPolySharp=true \
  -p:MinimalOpenApiPreCompilation=false -p:MinimalOpenApiEmitUnionPolyfills=false
