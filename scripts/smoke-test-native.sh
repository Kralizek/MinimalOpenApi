#!/usr/bin/env bash
# Focused packed-package native regression gate, not the complete #128 certification matrix.
# Usage: scripts/smoke-test-native.sh [net10.0|net11.0] [new-output-directory] [port] [package-feed]
# MINIMALOPENAPI_SMOKE_VALIDATION_REGISTRATION=false publishes with MinimalOpenApiValidationRegistration=false: the
# generated AddValidation() registration is omitted, so only the binary's explicit AddValidation() call validates.
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
tfm="${1:-net10.0}"
out="${2:-$repo_root/artifacts/native-$tfm}"
port="${3:-5198}"
project="$repo_root/tests/MinimalOpenAPI.NativeAotSmoke/MinimalOpenAPI.NativeAotSmoke.csproj"
registration="${MINIMALOPENAPI_SMOKE_VALIDATION_REGISTRATION:-true}"
case "$tfm" in net10.0|net11.0) ;; *) echo "Unsupported TFM: $tfm" >&2; exit 1 ;; esac
case "$registration" in true|false) ;; *) echo "Unsupported registration: $registration" >&2; exit 1 ;; esac
command -v jq > /dev/null || { echo "jq is required" >&2; exit 1; }
if [[ -e "$out" ]]; then
  echo "Output path already exists; choose a new directory: $out" >&2
  exit 1
fi
shopt -s nullglob
feed="${4:-$repo_root/artifacts}"
packages=("$feed"/MinimalOpenAPI.*.nupkg)
[[ ${#packages[@]} -eq 1 ]] || { echo "Expected exactly one MinimalOpenAPI package in $feed" >&2; exit 1; }
version="$(basename "${packages[0]}" .nupkg)"
version="${version#MinimalOpenAPI.}"
mkdir -p "$out"
out="$(cd "$out" && pwd)"
export NUGET_PACKAGES="$out/packages"
generated="$out/generated"
if command -v cygpath > /dev/null; then
  export NUGET_PACKAGES="$(cygpath -m "$NUGET_PACKAGES")"
  feed="$(cygpath -m "$feed")"
  generated="$(cygpath -m "$generated")"
fi

dotnet --info > "$out/sdk.txt"
rid="$(sed -n 's/^[[:space:]]*RID:[[:space:]]*//p' "$out/sdk.txt" | tr -d '\r')"
printf 'TFM: %s\nRID: %s\nPackage: MinimalOpenAPI %s\nValidation registration: %s\n' "$tfm" "$rid" "$version" "$registration" \
  | tee "$out/target.txt"
dotnet publish "$project" -c Release -f "$tfm" -p:TargetFrameworks="$tfm" \
  -p:MinimalOpenAPIVersion="$version" -p:RestoreAdditionalProjectSources="$feed" \
  -p:PublishAot=true -p:TrimmerSingleWarn=false \
  -p:ILLinkTreatWarningsAsErrors=true -p:IlcTreatWarningsAsErrors=true \
  -p:CompilerGeneratedFilesOutputPath="$generated" -p:MinimalOpenApiValidationRegistration="$registration" \
  --output "$out/publish" --warnaserror > "$out/publish.log" 2>&1 || {
    cat "$out/publish.log" >&2
    exit 1
  }
if ! cmp -s "${packages[0]}" "$NUGET_PACKAGES/minimalopenapi/${version,,}/minimalopenapi.${version,,}.nupkg"; then
  echo "The resolved MinimalOpenAPI package does not match the freshly packed artifact" >&2
  exit 1
fi
rdg="$(find "$out/generated" -path '*RequestDelegateGenerator*' -name '*.cs' | head -1)"
[[ -n "$rdg" ]] || { echo "RDG emitted no interceptors" >&2; exit 1; }
count="$(grep -c 'InterceptsLocationAttribute(1,' "$rdg")"
[[ "$count" == 7 ]] || { echo "Expected 7 RDG interceptions, got $count" >&2; exit 1; }
echo "RDG interceptions: $count"
registrations="$(find "$out/generated" -name 'ValidationRegistration.g.cs' | wc -l | tr -d ' ')"
expected_registrations=1
[[ "$registration" == true ]] || expected_registrations=0
[[ "$registrations" == "$expected_registrations" ]] || {
  echo "Expected $expected_registrations generated validation registration(s), got $registrations" >&2
  exit 1
}
echo "Generated validation registrations: $registrations"

binary="$out/publish/MinimalOpenAPI.NativeAotSmoke"
[[ -f "$binary.exe" ]] && binary="$binary.exe"
[[ ! -f "$out/publish/MinimalOpenAPI.NativeAotSmoke.dll" ]] || {
  echo "Publish produced a managed application instead of a native binary" >&2
  exit 1
}
pid=""
trap 'if [[ -n "$pid" ]]; then kill "$pid" 2>/dev/null || true; wait "$pid" 2>/dev/null || true; fi' EXIT
base="http://127.0.0.1:$port"
body="$out/body.json"
headers="$out/headers.txt"

expect() {
  local method="$1" path="$2" expected="$3" query="$4" status
  shift 4
  status="$(curl --silent --show-error --connect-timeout 2 --max-time 20 --output "$body" --dump-header "$headers" \
    --write-out '%{http_code}' --request "$method" "$@" "$base$path")"
  if [[ "$status" != "$expected" ]]; then
    echo "FAIL $method $path: expected $expected, got $status" >&2
    cat "$body" >&2
    exit 1
  fi
  [[ -z "$query" ]] || jq -e "$query" "$body" > /dev/null
  echo "ok $method $path -> $status"
}

for validation in false true; do
  if (: > "/dev/tcp/127.0.0.1/$port") 2>/dev/null; then
    echo "Port $port is already in use; choose another port" >&2
    exit 1
  fi
  "$binary" --urls "$base" --validation "$validation" > "$out/run-$validation.log" 2>&1 &
  pid=$!
  ready=false
  for _ in $(seq 1 60); do
    if curl --silent --fail --connect-timeout 1 --max-time 2 --output /dev/null "$base/ping"; then ready=true; break; fi
    if ! kill -0 "$pid" 2>/dev/null; then break; fi
    sleep 0.5
  done
  if [[ "$ready" != true ]] || ! kill -0 "$pid" 2>/dev/null; then cat "$out/run-$validation.log" >&2; exit 1; fi

  expect GET /ping 200 '. == "pong"'
  expect GET /tenants/11111111-1111-1111-1111-111111111111/items 200 '. == "items"'
  expect GET /tenants/not-a-guid/items 404 ''
  expect POST /accounts 201 '.email == "native@example.org" and .profile.displayName == "Native" and (.id | length > 0) and (.profile.createdAt | length > 0) and (has("password") | not)' \
    -H 'content-type: application/json' --data '{"email":"native@example.org","password":"secret","profile":{"displayName":"Native"}}'
  expect POST /accounts 400 '' -H 'content-type: application/json' --data '{'
  expect PUT /labels 204 '' -H 'content-type: application/json' \
    --data '{"resourceId":"11111111-1111-1111-1111-111111111111","labels":{"a":{"name":"native","color":null}}}'
  expect GET /problems/missing 404 '.title == "Missing" and .status == 404'
  grep -qi '^content-type: application/problem+json' "$headers"
  expect GET /problems/taken 409 '.reason == "Taken"'
  grep -qi '^content-type: application/problem+json' "$headers"
  expect GET /openapi/schema.yaml 200 ''
  cmp "$repo_root/sample/SmokeTest/openapi.yaml" "$body"
  # The schema endpoint's filter awaits next, sees the file result and replaces it (result-producing endpoint).
  expect GET /openapi/schema.yaml 203 '' -H 'x-replace-schema: true'
  grep -qx 'replaced PhysicalFileHttpResult' "$body"
  expect POST /validated 204 '' -H 'content-type: application/json' --data '{"name":"valid"}'
  expect POST /validated 204 '' -H 'content-type: application/json' \
    --data '{"name":"valid","exact":9007199254740993,"upper":9223372036854775806,"lower":-9223372036854775807,"fractional":9007199254740993}'
  expect POST /validated 204 '' -H 'content-type: application/json' --data '{"name":"valid","small":2,"negative":-2}'
  expect POST /validated 204 '' -H 'content-type: application/json' \
    --data '{"name":"valid","shortName":"ok","code":"abc","items":[1,2],"tags":["x"]}'
  # Mapped multipart components constructed field by field: the consumer's initializer, Add method and validation.
  expect POST /forms/contacts 200 '.text == "Ann/7/1,2"' -F contact.name=Ann -F contact.age=7 -F scores=1 -F scores=2
  expect POST /forms/contacts 200 '.text == "Ann/-1/"' -F contact.name=Ann
  expect POST /forms/contacts 400 '' -F contact.name=Ann -F contact.age=x
  expect POST /forms/contacts 400 '.errors.contact | length > 0' -F scores=1
  # A mapped type created by its IMinimalOpenApiFactory implementation from the generated input.
  expect POST /forms/contacts 200 '.text == "Ann/-1//abc:anonymous"' -F contact.name=Ann -F pass.code=abc
  expect POST /forms/contacts 400 '.errors["pass.code"] | length > 0' -F contact.name=Ann -F pass.holder=Bo
  # On .NET 11 the generated assembly-local registration run by AddMinimalOpenApi() validates without an explicit
  # AddValidation() call (#168), unless the project opts out; on .NET 10 only the explicit call does.
  if [[ "$validation" == true || ( "$tfm" == net11.0 && "$registration" == true ) ]]; then
    expect POST /forms/contacts 400 '.errors["Contact.Name"] | length > 0' -F contact.name=Annabel
    expect POST /forms/contacts 400 '.errors["Pass.Code"] | length > 0' -F contact.name=Ann -F pass.code=toolong
  else
    expect POST /forms/contacts 200 '.text == "Annabel/-1/"' -F contact.name=Annabel
    expect POST /forms/contacts 200 '.text == "Ann/-1//toolong:anonymous"' -F contact.name=Ann -F pass.code=toolong
  fi
  if [[ "$validation" == true || ( "$tfm" == net11.0 && "$registration" == true ) ]]; then
    expect POST /validated 400 '.errors.Name | length > 0' -H 'content-type: application/json' --data '{"name":"x"}'
    expect POST /validated 400 '(.errors.Exact | length > 0) and (.errors.Upper | length > 0) and (.errors.Lower | length > 0) and (.errors.Fractional | length > 0)' \
      -H 'content-type: application/json' --data '{"name":"valid","exact":9007199254740992,"upper":9223372036854775807,"lower":-9223372036854775808,"fractional":9007199254740992}'
    expect POST /validated 400 '(.errors.Small | length > 0) and (.errors.Negative | length > 0) and (.errors.Impossible | length > 0)' \
      -H 'content-type: application/json' --data '{"name":"valid","small":1,"negative":-1,"impossible":0}'
    expect POST /validated 400 '(.errors.ShortName | length > 0) and (.errors.Code | length > 0) and (.errors.Items | length > 0) and (.errors.Tags | length > 0)' \
      -H 'content-type: application/json' --data '{"name":"valid","shortName":"x","code":"long","items":[1,2,3],"tags":[]}'
  else
    expect POST /validated 204 '' -H 'content-type: application/json' --data '{"name":"x"}'
    expect POST /validated 204 '' -H 'content-type: application/json' \
      --data '{"name":"valid","exact":9007199254740992,"upper":9223372036854775807,"lower":-9223372036854775808,"fractional":9007199254740992}'
    expect POST /validated 204 '' -H 'content-type: application/json' --data '{"name":"valid","small":1,"negative":-1,"impossible":0}'
    expect POST /validated 204 '' -H 'content-type: application/json' \
      --data '{"name":"valid","shortName":"x","code":"long","items":[1,2,3],"tags":[]}'
  fi
  kill "$pid"
  wait "$pid" || true
  pid=""
done
echo "Native HTTP smoke passed ($tfm, validation registration $registration, with and without an explicit AddValidation() call)"
