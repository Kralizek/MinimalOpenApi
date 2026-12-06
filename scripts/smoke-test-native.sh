#!/usr/bin/env bash
# Packed-package native certification gate (#128): publishes tests/MinimalOpenAPI.NativeAotSmoke against the
# freshly packed package, with warnings (including ILLink/ILC) as errors, verifies the Request Delegate Generator
# intercepted every generated mapping, then runs the published application with and without an explicit
# AddValidation() call (on .NET 11 the generated registration validates either way) and checks it over HTTP.
#
# Usage: scripts/smoke-test-native.sh [net10.0|net11.0] [new-output-directory] [port] [package-feed] [native|trimmed]
#
# native (default) publishes with PublishAot=true and requires a native binary. trimmed publishes a self-contained,
# trimmed CoreCLR application (PublishTrimmed=true) and requires the framework to have been trimmed; it enables the
# application's workaround for a framework trimming defect (see TrimmedStartupWorkaround.cs).
#
# MINIMALOPENAPI_SMOKE_SDK=<version> builds with that installed SDK (a global.json in the output directory,
# rollForward disabled) instead of the repository's, for example 10.0.404 (Roslyn 5.9).
#
# MINIMALOPENAPI_SMOKE_VALIDATION_REGISTRATION=false publishes with MinimalOpenApiValidationRegistration=false: the
# generated AddValidation() registration is omitted, so only the binary's explicit AddValidation() call validates.
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
tfm="${1:-net10.0}"
out="${2:-$repo_root/artifacts/native-$tfm}"
port="${3:-5198}"
mode="${5:-native}"
project="$repo_root/tests/MinimalOpenAPI.NativeAotSmoke/MinimalOpenAPI.NativeAotSmoke.csproj"
registration="${MINIMALOPENAPI_SMOKE_VALIDATION_REGISTRATION:-true}"
case "$tfm" in net10.0|net11.0) ;; *) echo "Unsupported TFM: $tfm" >&2; exit 1 ;; esac
case "$mode" in
  native) publish_mode=(-p:PublishAot=true -p:IlcTreatWarningsAsErrors=true) ;;
  trimmed) publish_mode=(-p:PublishTrimmed=true -p:SelfContained=true -p:TrimmedStartupWorkaround=true) ;;
  *) echo "Unsupported mode: $mode" >&2; exit 1 ;;
esac
case "$registration" in true|false) ;; *) echo "Unsupported registration: $registration" >&2; exit 1 ;; esac
command -v jq > /dev/null || { echo "jq is required" >&2; exit 1; }
if [[ -e "$out" ]]; then
  echo "Output path already exists; choose a new directory: $out" >&2
  exit 1
fi
shopt -s nullglob
feed="$(cd "${4:-$repo_root/artifacts}" && pwd)"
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

if [[ -n "${MINIMALOPENAPI_SMOKE_SDK:-}" ]]; then
  printf '{ "sdk": { "version": "%s", "rollForward": "disable" } }\n' "$MINIMALOPENAPI_SMOKE_SDK" > "$out/global.json"
else
  cp "$repo_root/global.json" "$out/global.json"
fi
# Run dotnet from the output directory, so that its global.json (if any) selects the SDK.
cd "$out"
dotnet --info > "$out/sdk.txt"
rid="$(sed -n 's/^[[:space:]]*RID:[[:space:]]*//p' "$out/sdk.txt" | tr -d '\r')"
printf 'TFM: %s\nRID: %s\nMode: %s\nPackage: MinimalOpenAPI %s\nValidation registration: %s\n' \
  "$tfm" "$rid" "$mode" "$version" "$registration" | tee "$out/target.txt"
dotnet publish "$project" -c Release -f "$tfm" -p:TargetFrameworks="$tfm" \
  -p:MinimalOpenAPIVersion="$version" -p:RestoreAdditionalProjectSources="$feed" \
  -r "$rid" "${publish_mode[@]}" -p:TrimmerSingleWarn=false -p:ILLinkTreatWarningsAsErrors=true \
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
# Native unions (/cert/shapes) are compiled only by the .NET 11 SDK (C# 15).
unions=false
[[ -z "$(find "$generated" -name 'Unions.EndpointMapping.g.cs')" ]] || unions=true
# The generated mappings (13, plus the union operation) and the handwritten /cert/antiforgery endpoint.
expected=14
[[ "$unions" != true ]] || expected=15
[[ "$count" == "$expected" ]] || { echo "Expected $expected RDG interceptions, got $count" >&2; exit 1; }
echo "RDG interceptions: $count"
python3 "$repo_root/scripts/verify-rdg-interceptions.py" "$generated"
registrations="$(find "$generated" -name 'ValidationRegistration.g.cs' | wc -l | tr -d ' ')"
expected_registrations=1
[[ "$registration" == true ]] || expected_registrations=0
[[ "$registrations" == "$expected_registrations" ]] || {
  echo "Expected $expected_registrations generated validation registration(s), got $registrations" >&2
  exit 1
}
echo "Generated validation registrations: $registrations"

binary="$out/publish/MinimalOpenAPI.NativeAotSmoke"
[[ -f "$binary.exe" ]] && binary="$binary.exe"
if [[ "$mode" == native ]]; then
  [[ ! -f "$out/publish/MinimalOpenAPI.NativeAotSmoke.dll" ]] || {
    echo "Publish produced a managed application instead of a native binary" >&2
    exit 1
  }
else
  # A self-contained application whose framework was trimmed: its System.Private.CoreLib is smaller than the runtime pack's.
  trimmed="$out/publish/System.Private.CoreLib.dll"
  pack="$(find "$NUGET_PACKAGES" -ipath "*microsoft.netcore.app.runtime.$rid/*/System.Private.CoreLib.dll" | head -1)"
  [[ -f "$out/publish/MinimalOpenAPI.NativeAotSmoke.dll" && -f "$trimmed" && -f "$pack" ]] || {
    echo "Publish did not produce a self-contained managed application" >&2
    exit 1
  }
  (( $(stat -c %s "$trimmed") < $(stat -c %s "$pack") )) || { echo "The framework was not trimmed" >&2; exit 1; }
fi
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
  # On .NET 11 the generated registration validates without an explicit AddValidation() call (#168), unless the
  # project opts out with MinimalOpenApiValidationRegistration=false.
  validates="$validation"
  [[ "$tfm" != net11.0 || "$registration" != true ]] || validates=true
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
  if [[ "$validates" == true ]]; then
    expect POST /forms/contacts 400 '.errors["Contact.Name"] | length > 0' -F contact.name=Annabel
    expect POST /forms/contacts 400 '.errors["Pass.Code"] | length > 0' -F contact.name=Ann -F pass.code=toolong
  else
    expect POST /forms/contacts 200 '.text == "Annabel/-1/"' -F contact.name=Annabel
    expect POST /forms/contacts 200 '.text == "Ann/-1//toolong:anonymous"' -F contact.name=Ann -F pass.code=toolong
  fi
  # Certification coverage: parameters, enums, typed problems, application JSON options, unions, nested multipart
  # with files, antiforgery, and route-group and operation-level filters.
  expect GET '/cert/items/7?color=dark-red&tags=a&tags=b' 200 '. == {"itemId":7,"color":"dark-red","tags":["a","b"],"trace":"t1"}' -H 'X-Trace: t1'
  grep -qi '^x-group-filter: on' "$headers"
  expect GET '/cert/items/404?color=light-blue' 404 '. == {"itemId":404}' -H 'X-Trace: t'
  grep -qi '^content-type: application/problem+json' "$headers"
  expect GET '/cert/items/7?color=green' 400 '' -H 'X-Trace: t'
  expect GET '/cert/items/7?color=dark-red' 400 ''
  expect POST /cert/readings 201 '. == {"temperature":21.3,"label":"lab"}' -H 'content-type: application/json' \
    --data '{"temperature":21.26,"label":"lab"}'
  # allOf with read-only and write-only members in nested objects and dictionary values, and dictionaries: the
  # request ignores read-only members, the response omits write-only ones.
  expect POST /cert/pets 201 '. == {"id":"p1","name":"Rex","owner":{"name":"Ann:pin","since":"2024"},"labels":{"a":"b"},"notes":{"n1":{"text":"hi","editedBy":"handler"}}}' \
    -H 'content-type: application/json' \
    --data '{"id":"client","name":"Rex","owner":{"name":"Ann","pin":"1234","since":"client"},"labels":{"a":"b"},"notes":{"n1":{"text":"hi","editedBy":"client"}}}'
  # The constraint comes from the allOf base (PetBase.name: maxLength 12).
  if [[ "$validates" == true ]]; then
    expect POST /cert/pets 400 '.errors.Name | length > 0' -H 'content-type: application/json' --data '{"name":"Waytoolongpetname"}'
  else
    expect POST /cert/pets 201 '.name == "Waytoolongpetname" and .id == "p1"' -H 'content-type: application/json' --data '{"name":"Waytoolongpetname"}'
  fi
  expect GET /cert/inventory 200 '. == {"apples":3,"pears":0}'
  # Seven result types (tail-nested Results<>): a handler-returned file, typed values and typed problems.
  expect GET /cert/outcomes/200 200 ''
  grep -qi '^content-type: application/octet-stream' "$headers"
  grep -qi '^content-disposition: attachment; filename=report.bin' "$headers"
  [[ "$(cat "$body")" == report-200 ]] || { echo "Unexpected file content" >&2; exit 1; }
  expect GET /cert/outcomes/201 201 '. == {"code":201}'
  expect GET /cert/outcomes/202 202 '. == {"code":202}'
  expect GET /cert/outcomes/204 204 ''
  expect GET /cert/outcomes/404 404 '. == {"itemId":404}'
  grep -qi '^content-type: application/problem+json' "$headers"
  expect GET /cert/outcomes/409 409 '. == {"code":409}'
  expect GET /cert/outcomes/422 422 '. == {"itemId":422}'
  grep -qi '^content-type: application/problem+json' "$headers"
  if [[ "$unions" == true ]]; then
    expect POST /cert/shapes 200 '. == {"area":9,"shape":{"kind":"square","side":3}}' -H 'content-type: application/json' \
      --data '{"kind":"square","side":3}'
    expect POST /cert/shapes 200 '.area == 3.14 and .shape.kind == "circle"' -H 'content-type: application/json' \
      --data '{"kind":"circle","radius":1}'
    expect POST /cert/shapes 400 '' -H 'content-type: application/json' --data '{"kind":"hexagon"}'
  fi
  jar="$out/cookies-$validation.txt"
  expect GET /cert/antiforgery 200 '.token | length > 0' --cookie-jar "$jar"
  token="$(jq -r .token "$body")"
  printf 'abc' > "$out/a.txt"
  printf 'hello' > "$out/b.txt"
  expect POST /cert/uploads 200 '.text == "Doc:4|a.txt=3,b.txt=5|1,2|x,y|LightBlue"' --cookie "$jar" \
    --form-string "__RequestVerificationToken=$token" -F meta.title=Doc -F meta.rating=4 -F "files=@$out/a.txt" \
    -F "files=@$out/b.txt" -F scores=1 -F scores=2 -F labels=x -F labels=y -F color=light-blue
  grep -qi '^x-operation-filter: uploadCertFiles' "$headers"
  grep -qi '^x-group-filter: on' "$headers"
  expect POST /cert/uploads 400 '' -F meta.title=Doc -F "files=@$out/a.txt"
  expect POST /cert/uploads 400 '.errors.files | length > 0' --cookie "$jar" --form-string "__RequestVerificationToken=$token" -F meta.title=Doc
  expect POST /cert/uploads 400 '' --cookie "$jar" --form-string "__RequestVerificationToken=$token" -F meta.title=Doc \
    -F "files=@$out/a.txt" -F scores=x
  if [[ "$validates" == true ]]; then
    expect POST /cert/readings 400 '.errors.Label | length > 0' -H 'content-type: application/json' \
      --data '{"temperature":1,"label":"waytoolonglabel"}'
    expect POST /cert/uploads 400 '.errors.Meta_Title | length > 0' --cookie "$jar" \
      --form-string "__RequestVerificationToken=$token" -F meta.title=Waytoolongtitle -F "files=@$out/a.txt"
  else
    expect POST /cert/readings 201 '.label == "waytoolonglabel"' -H 'content-type: application/json' \
      --data '{"temperature":1,"label":"waytoolonglabel"}'
    expect POST /cert/uploads 200 '.text | startswith("Waytoolongtitle:-|a.txt=3")' --cookie "$jar" \
      --form-string "__RequestVerificationToken=$token" -F meta.title=Waytoolongtitle -F "files=@$out/a.txt"
  fi
  if [[ "$validates" == true ]]; then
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
echo "Native HTTP smoke passed ($tfm, $mode, unions $unions, validation registration $registration, with and without an explicit AddValidation() call)"
