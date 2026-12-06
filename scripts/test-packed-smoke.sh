#!/usr/bin/env bash
# Shared downstream smoke checks for PRs and the exact release artifact.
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
if [[ $# -gt 0 && "$1" != "$version" ]]; then
  echo "Expected MinimalOpenAPI $1, found $version." >&2
  exit 1
fi

out="$(mktemp -d)"
trap 'rm -rf "$out"' EXIT
export NUGET_PACKAGES="$out/nuget"
export MinimalOpenAPIVersion="[$version]"

project=sample/SmokeTest/SmokeTest.csproj
dotnet restore "$project" --force --no-cache --configfile sample/SmokeTest/nuget.config
jq -e --arg package "MinimalOpenAPI/$version" '
  .libraries[$package] != null
  and all(.libraries | keys[]; startswith("System.Text.Json/11.") | not)
' sample/SmokeTest/obj/project.assets.json
dotnet build "$project" --no-restore --configuration Release --warnaserror
dotnet publish "$project" --no-restore --configuration Release --output "$out/smoke"

mapfile -t specs < <(find "$out/smoke/openapi/schemas" -name 'openapi.yaml')
test "${#specs[@]}" -eq 1
cmp sample/SmokeTest/openapi.yaml "${specs[0]}"

bash scripts/smoke-test-class-library.sh "$out/class-library"
