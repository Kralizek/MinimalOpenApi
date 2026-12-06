#!/usr/bin/env bash
# Compile the same v1.1.0 handlers and OpenAPI inputs against the published baseline and the candidate.
set -euo pipefail

cd "$(dirname "$0")/.."
shopt -s nullglob
packages=(artifacts/MinimalOpenAPI.*.nupkg)
if (( ${#packages[@]} != 1 )); then
  echo "Expected exactly one packed MinimalOpenAPI package in artifacts/." >&2
  exit 1
fi
git rev-parse --verify 'refs/tags/v1.1.0^{commit}' >/dev/null
command -v jq >/dev/null || { echo "jq is required for the runtime API comparison." >&2; exit 1; }

candidate="${packages[0]#artifacts/MinimalOpenAPI.}"
candidate="${candidate%.nupkg}"
if [[ "$candidate" == 1.1.0 ]]; then
  echo "The staged candidate must differ from the 1.1.0 baseline." >&2
  exit 1
fi
out="$(mktemp -d)"
trap 'rm -rf "$out"' EXIT
mkdir "$out/feed"
cp "${packages[0]}" "$out/feed/"
projects=(SmokeTest BasicTodo Parameters MultipartNested ResponseResults SchemaShapes)
paths=("${projects[@]/#/sample/}")

for version in 1.1.0 "$candidate"; do
  workspace="$out/$version"
  mkdir "$workspace"
  git archive v1.1.0 "${paths[@]}" | tar -x -C "$workspace"
  config="$workspace/NuGet.Config"
  if [[ "$version" == "$candidate" ]]; then
    cat > "$config" <<'XML'
<configuration>
  <packageSources>
    <clear />
    <add key="candidate" value="../feed" />
    <add key="nuget" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="candidate"><package pattern="MinimalOpenAPI" /></packageSource>
    <packageSource key="nuget"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
XML
  else
    cat > "$config" <<'XML'
<configuration>
  <packageSources>
    <clear />
    <add key="nuget" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
</configuration>
XML
  fi
  export NUGET_PACKAGES="$workspace/packages"

  for name in "${projects[@]}"; do
    project="$workspace/sample/$name/$name.csproj"
    if [[ "$name" != SmokeTest ]]; then
      sed -i 's#<Import Project="../../src/MinimalOpenAPI/buildTransitive/MinimalOpenAPI.targets" />#<ItemGroup><PackageReference Include="MinimalOpenAPI" Version="$(MinimalOpenAPIVersion)" /></ItemGroup>#' "$project"
    fi
    echo "Compile v1.1.0 $name against MinimalOpenAPI $version"
    dotnet restore "$project" --configfile "$config" "-p:MinimalOpenAPIVersion=[$version]"
    dotnet build "$project" --no-restore -c Release "-p:MinimalOpenAPIVersion=[$version]"
  done

  if ! cmp -s "${packages[0]}" "$out/$candidate/packages/minimalopenapi/$candidate/minimalopenapi.$candidate.nupkg"; then
    echo "The restored compatibility candidate does not match the staged package." >&2
    exit 1
  fi

  baseline_dll="1.1.0/packages/minimalopenapi/1.1.0/lib/net10.0/MinimalOpenAPI.dll"
  candidate_dll="$candidate/packages/minimalopenapi/$candidate/lib/net10.0/MinimalOpenAPI.dll"
  api_diff="$out/runtime-api.json"
  (cd "$out" && dotnet tool exec dotnet-inspect@0.27.0 -y -- diff --library "$baseline_dll..$candidate_dll" --breaking --json) | tee "$api_diff"
  # v1.1.0 accidentally exposed a generator implementation type; it is not a supported runtime API.
  jq -e --arg excluded 'MinimalOpenAPI.Generator.MinimalOpenApiGenerator' '
    .outcome == "available" and
    .document.before.isComplete and .document.after.isComplete and
    (.document.rows | type == "array") and
    .document.summary.breakingCount == ([.document.rows[].changes[] | select(.classification == 1)] | length) and
    all(.document.rows[];
        .identifier == $excluded and .before.identifier == $excluded and .after == null)
  ' "$api_diff" >/dev/null || { echo "The runtime API comparison is incomplete or contains unexpected breaking changes." >&2; exit 1; }
done
