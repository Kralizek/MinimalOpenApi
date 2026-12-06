#!/usr/bin/env bash
# Shared HTTP contract for a running certification host (JIT or native).
set -euo pipefail

base="${1:?expected base URL}"
validates="${2:?expected validation mode}"
out="${3:?expected scratch directory}"
repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
mkdir -p "$out"
body="$out/body"
headers="$out/headers"

expect() {
  local method="$1" path="$2" expected="$3" query="$4" status
  shift 4
  status="$(curl --silent --show-error --connect-timeout 2 --max-time 20 --output "$body" --dump-header "$headers" \
    --write-out '%{http_code}' --request "$method" "$@" "$base$path")"
  if [[ "$status" != "$expected" ]] || { [[ -n "$query" ]] && ! jq -e "$query" "$body" > /dev/null; }; then
    echo "FAIL $method $path: expected $expected and '${query:-any body}', got $status" >&2
    cat "$body" >&2
    exit 1
  fi
  echo "ok $method $path -> $status"
}

expect GET /ping 200 '. == "pong"'
expect GET /tenants/11111111-1111-1111-1111-111111111111/items 200 '. == "items"'
expect GET /tenants/not-a-guid/items 404 ''
expect POST /accounts 201 '.email == "jit@example.org" and .profile.displayName == "Client" and (.id | length > 0) and (.profile.createdAt | length > 0) and (has("password") | not)' \
  -H 'content-type: application/json' --data '{"email":"jit@example.org","password":"secret","profile":{"displayName":"Client"}}'
expect POST /accounts 400 '' -H 'content-type: application/json' --data '{'
expect PUT /labels 204 '' -H 'content-type: application/json' \
  --data '{"resourceId":"11111111-1111-1111-1111-111111111111","labels":{"a":{"name":"client","color":null}}}'
expect GET /openapi/schema.yaml 200 ''
cmp "$repo_root/sample/SmokeTest/openapi.yaml" "$body"
expect GET /openapi/schema.yaml 203 '' -H 'x-replace-schema: true'
grep -qx 'replaced schema file' "$body"

expect GET '/cert/items/7?color=dark-red&tags=a&tags=b' 200 '. == {"itemId":7,"color":"dark-red","appearance":"dark-red","tags":["a","b"],"trace":"t1","visit":"primary"}' -H 'X-Trace: t1'
grep -qi '^x-group-filter: on' "$headers"
expect GET '/cert/items/7?color=dark-red&appearance=light-blue&visit=query' 200 \
  '.appearance == "light-blue" and .visit == "cookie"' -H 'X-Trace: t' --cookie visit=cookie
expect GET '/cert/items/404?color=light-blue' 404 '. == {"itemId":404}' -H 'X-Trace: t'
grep -qi '^content-type: application/problem+json' "$headers"
expect GET '/cert/items/7?color=green' 400 '' -H 'X-Trace: t'
expect GET '/cert/items/0?color=dark-red' 200 '.itemId == 0' -H 'X-Trace: t'
expect GET '/cert/items/7?color=dark-red&appearance=&appearance=light-blue' 400 '' -H 'X-Trace: t'
expect GET '/cert/items/7?color=dark-red' 400 ''
expect POST /cert/readings 201 '. == {"temperature":21.3,"label":"lab"}' -H 'content-type: application/json' \
  --data '{"temperature":21.26,"label":"lab"}'
expect POST /cert/readings 201 '. == {"temperature":21.3,"label":null}' -H 'content-type: application/json' \
  --data '{"temperature":21.26,"label":null}'
expect POST /cert/readings 400 '' -H 'content-type: application/json' --data '{"temperature":21.26}'
expect POST /cert/pets 201 '. == {"id":"p1","name":"Rex","owner":{"name":"Ann:pin","since":"2024"},"labels":{"a":"b"},"notes":{"n1":{"text":"hi","editedBy":"handler"}}}' \
  -H 'content-type: application/json' \
  --data '{"id":"client","name":"Rex","owner":{"name":"Ann","pin":"1234","since":"client"},"labels":{"a":"b"},"notes":{"n1":{"text":"hi","editedBy":"client"}}}'
expect GET /cert/inventory 200 '. == {"apples":3,"pears":0}'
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
expect POST /cert/shapes 200 '. == {"area":9,"shape":{"kind":"square","side":3}}' -H 'content-type: application/json' \
  --data '{"kind":"square","side":3}'
expect POST /cert/shapes 200 '.area == 3.14 and .shape.kind == "circle"' -H 'content-type: application/json' \
  --data '{"kind":"circle","radius":1}'
expect POST /cert/shapes 400 '' -H 'content-type: application/json' --data '{"kind":"hexagon"}'

jar="$out/cookies.txt"
expect GET /cert/antiforgery 200 '.token | length > 0' --cookie-jar "$jar"
token="$(jq -r .token "$body")"
printf 'abc' > "$out/a.txt"
printf 'hello' > "$out/b.txt"
form_auth=(--cookie "$jar" --form-string "__RequestVerificationToken=$token")
expect POST /cert/uploads 200 '.text == "Doc:4|a.txt=3,b.txt=5|1,2|x,y|LightBlue"' "${form_auth[@]}" \
  -F meta.title=Doc -F meta.rating=4 -F "files=@$out/a.txt" -F "files=@$out/b.txt" \
  -F scores=1 -F scores=2 -F labels=x -F labels=y -F color=light-blue
grep -qi '^x-operation-filter: uploadCertFiles' "$headers"
grep -qi '^x-group-filter: on' "$headers"
expect POST /cert/uploads 400 '' -F meta.title=Doc -F "files=@$out/a.txt"
expect POST /cert/uploads 400 '.errors.files | length > 0' "${form_auth[@]}" -F meta.title=Doc
expect POST /cert/uploads 400 '' "${form_auth[@]}" -F meta.title=Doc -F "files=@$out/a.txt" -F scores=x
expect POST /cert/uploads 200 '.text | endswith("|Alice:unspecified")' "${form_auth[@]}" \
  -F meta.title=Doc -F "files=@$out/a.txt" -F profile.display-name=Alice
expect POST /cert/uploads 400 '.errors["profile.display-name"] | length > 0' "${form_auth[@]}" \
  -F meta.title=Doc -F "files=@$out/a.txt" -F profile.region=EU

pet='{"name":"Waytoolongpetname"}'
reading='{"temperature":1,"label":"waytoolonglabel"}'
if [[ "$validates" == true ]]; then
  expect GET '/cert/items/7?color=dark-red' 400 '.errors["Visit.Value"] | length > 0' -H 'X-Trace: t' --cookie visit=x
  expect POST /cert/pets 400 '.errors.Name | length > 0' -H 'content-type: application/json' --data "$pet"
  expect POST /cert/readings 400 '.errors.Label | length > 0' -H 'content-type: application/json' --data "$reading"
  expect POST /cert/uploads 400 '.errors.Meta_Title | length > 0' "${form_auth[@]}" \
    -F meta.title=Waytoolongtitle -F "files=@$out/a.txt"
  expect POST /cert/uploads 400 '.errors["Profile.DisplayName"] | length > 0' "${form_auth[@]}" \
    -F meta.title=Doc -F "files=@$out/a.txt" -F profile.display-name=TooLong
else
  expect GET '/cert/items/7?color=dark-red' 200 '.visit == "x"' -H 'X-Trace: t' --cookie visit=x
  expect POST /cert/pets 201 '.name == "Waytoolongpetname" and .id == "p1"' -H 'content-type: application/json' --data "$pet"
  expect POST /cert/readings 201 '.label == "waytoolonglabel"' -H 'content-type: application/json' --data "$reading"
  expect POST /cert/uploads 200 '.text | startswith("Waytoolongtitle:-|a.txt=3")' "${form_auth[@]}" \
    -F meta.title=Waytoolongtitle -F "files=@$out/a.txt"
  expect POST /cert/uploads 200 '.text | endswith("|TooLong:unspecified")' "${form_auth[@]}" \
    -F meta.title=Doc -F "files=@$out/a.txt" -F profile.display-name=TooLong
fi
