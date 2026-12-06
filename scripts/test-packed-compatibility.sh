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

candidate="${packages[0]#artifacts/MinimalOpenAPI.}"
candidate="${candidate%.nupkg}"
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
done
