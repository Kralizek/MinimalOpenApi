#!/usr/bin/env bash
# Package-consumption smoke test for the class-library layout (sample/ClassLibrarySmokeTest).
#
# Restores, builds (--warnaserror) and publishes the host against the MinimalOpenAPI package in
# artifacts/, then runs the published host and checks the endpoints of every OpenAPI document:
# two declared in referenced full API class libraries, one split into a Contracts and an Endpoints
# library whose handler and endpoint configuration live in the host, and one declared by the host itself.
#
# Usage: scripts/smoke-test-class-library.sh [publish-dir] [port] [mode] [net10.0|net11.0]
#
# Modes:
#   jit      builds and publishes the host for JIT.
#   native   publishes the host with PublishAot=true in the host only; the endpoint-generating libraries opt into
#            the Request Delegate Generator explicitly in their own projects (MinimalOpenAPI never enables it).
#            Treats build, trim and native compiler warnings as errors; checks that the resolved package is
#            byte-for-byte the packed artifact and that the Request Delegate Generator intercepted every generated
#            mapping in every compilation that contains one (each library and the host); then runs the native binary.
#   native-prebuilt
#            as native, but the libraries are built first, on their own, and the host is published against those
#            prebuilt outputs (BuildProjectReferences=false): their interception comes from their own compilation.
#   native-without-library-rdg
#            negative control: the libraries are built without the Request Delegate Generator
#            (SmokeLibraryRequestDelegateGenerator=false). The native publish must fail with error MOA028 for each
#            of their documents; nothing is run.
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
sample_root="$repo_root/sample/ClassLibrarySmokeTest"
host_project="$sample_root/Host/Host.csproj"
publish_dir="${1:-${RUNNER_TEMP:-${TMPDIR:-/tmp}}/class-library-smoke-publish}"
port="${2:-5187}"
mode="${3:-jit}"
tfm="${4:-net10.0}"
base_url="http://127.0.0.1:$port"
case "$mode" in jit|native|native-prebuilt|native-without-library-rdg) ;; *) echo "Unsupported mode: $mode" >&2; exit 1 ;; esac
case "$tfm" in net10.0|net11.0) ;; *) echo "Unsupported TFM: $tfm" >&2; exit 1 ;; esac
framework=(-p:SmokeTargetFramework="$tfm")

if [[ "$mode" == jit ]]; then
  echo "::group::Restore, build and publish"
  dotnet restore "$host_project" --force --no-cache "${framework[@]}"
  dotnet build "$host_project" --no-restore --configuration Release --warnaserror "${framework[@]}"
  rm -rf "$publish_dir"
  dotnet publish "$host_project" --no-restore --configuration Release --output "$publish_dir" "${framework[@]}"
  echo "::endgroup::"
  host_command=(dotnet "$publish_dir/Host.dll")
else
  shopt -s nullglob
  packages=("$repo_root"/artifacts/MinimalOpenAPI.*.nupkg)
  [[ ${#packages[@]} -eq 1 ]] || { echo "Expected exactly one MinimalOpenAPI package in artifacts/" >&2; exit 1; }
  version="$(basename "${packages[0]}" .nupkg)"
  version="${version#MinimalOpenAPI.}"
  rm -rf "$publish_dir"
  mkdir -p "$publish_dir"
  publish_dir="$(cd "$publish_dir" && pwd)"
  export NUGET_PACKAGES="$publish_dir.packages"
  rm -rf "$NUGET_PACKAGES"
  # Interceptions are read from each project's generated files; stale outputs of other builds must not count.
  for project in "$sample_root"/*/; do rm -rf "$project/obj" "$project/bin"; done
  dotnet --info > "$publish_dir.sdk.txt"
  common=("${framework[@]}" -p:MinimalOpenAPIVersion="$version" -p:EmitCompilerGeneratedFiles=true)
  [[ "$mode" == native-without-library-rdg ]] && common+=(-p:SmokeLibraryRequestDelegateGenerator=false)
  publish_args=(-p:SmokePublishAot=true -p:TrimmerSingleWarn=false -p:ILLinkTreatWarningsAsErrors=true -p:IlcTreatWarningsAsErrors=true)
  if [[ "$mode" == native-prebuilt ]]; then
    echo "::group::Build the libraries on their own ($tfm, MinimalOpenAPI $version)"
    for project in Catalog Billing Inventory.Api; do
      dotnet build "$sample_root/$project/$project.csproj" --configuration Release --warnaserror "${common[@]}"
    done
    echo "::endgroup::"
    publish_args+=(-p:BuildProjectReferences=false)
  fi
  echo "::group::Native AOT publish ($mode, $tfm, MinimalOpenAPI $version)"
  status=0
  dotnet publish "$host_project" --configuration Release --output "$publish_dir" "${common[@]}" "${publish_args[@]}" \
    --warnaserror > "$publish_dir.publish.log" 2>&1 || status=$?
  echo "::endgroup::"
  if [[ "$mode" == native-without-library-rdg ]]; then
    # The host must refuse to publish: one MOA028 error per document of the three libraries, naming the reason.
    [[ $status -ne 0 ]] || { cat "$publish_dir.publish.log" >&2; echo "The native publish succeeded without the libraries' Request Delegate Generator" >&2; exit 1; }
    for expected in "Catalog.CatalogMinimalOpenApi' in referenced assembly 'Catalog'" \
      "Billing.BillingMinimalOpenApi' in referenced assembly 'Billing'" \
      "Stock.StockMinimalOpenApi' in referenced assembly 'Inventory.Api'"; do
      grep -F "error MOA028: The endpoints of OpenAPI document '" "$publish_dir.publish.log" | grep -F "$expected" \
        | grep -q "compiled without the Request Delegate Generator" || {
        cat "$publish_dir.publish.log" >&2
        echo "Expected error MOA028 for $expected" >&2
        exit 1
      }
    done
    echo "Class-library smoke test passed ($mode, $tfm): the native publish failed with MOA028 for every library."
    exit 0
  fi
  [[ $status -eq 0 ]] || { cat "$publish_dir.publish.log" >&2; exit 1; }
  if ! cmp -s "${packages[0]}" "$NUGET_PACKAGES/minimalopenapi/${version,,}/minimalopenapi.${version,,}.nupkg"; then
    echo "The resolved MinimalOpenAPI package does not match the packed artifact" >&2
    exit 1
  fi
  # PublishAot is set in Host.csproj only (SmokePublishAot), not as a global property that would reach the libraries:
  # their interception must come from their own explicit EnableRequestDelegateGenerator. Every endpoint-generating
  # compilation must supply its own evidence: a root without any fails the verifier.
  for project in Catalog Billing Inventory.Api Host; do
    python3 "$repo_root/scripts/verify-rdg-interceptions.py" "$sample_root/$project/obj"
  done
  # The generated validation registration is per compilation (#168): Catalog sets
  # MinimalOpenApiValidationRegistration=false and keeps its own AddCatalogValidation(); the host and the other
  # endpoint-generating libraries keep the generated one (it compiles to nothing on .NET 10).
  for project in Catalog Billing Inventory.Api Host; do
    expected=1
    [[ "$project" == Catalog ]] && expected=0
    actual="$(find "$sample_root/$project/obj" -name 'ValidationRegistration.g.cs' -path '*MinimalOpenApi*' | wc -l | tr -d ' ')"
    [[ "$actual" == "$expected" ]] || {
      echo "Expected $expected generated validation registration(s) in $project, found $actual" >&2
      exit 1
    }
  done
  echo "Generated validation registrations: Catalog opted out; Billing, Inventory.Api and Host registered"
  [[ -f "$publish_dir/Host" || -f "$publish_dir/Host.exe" ]] && [[ ! -f "$publish_dir/Host.dll" ]] || {
    echo "Publish did not produce a native binary" >&2
    exit 1
  }
  host_command=("$publish_dir/Host")
  [[ -f "$publish_dir/Host.exe" ]] && host_command=("$publish_dir/Host.exe")
fi

log_file="$publish_dir/host.log"
"${host_command[@]}" --urls "$base_url" > "$log_file" 2>&1 &
host_pid=$!
trap 'kill "$host_pid" 2>/dev/null || true' EXIT

for _ in $(seq 1 60); do
  if curl --silent --output /dev/null "$base_url/health"; then
    break
  fi
  if ! kill -0 "$host_pid" 2>/dev/null; then
    echo "Published host exited during startup:" >&2
    cat "$log_file" >&2
    exit 1
  fi
  sleep 1
done

failures=0

# expect <path> <expected status> <expected body fragment> [expected header]
expect() {
  local path="$1" status="$2" fragment="$3" header="${4:-}"
  local headers body actual
  headers="$(mktemp)"
  body="$(curl --silent --show-error --dump-header "$headers" "$base_url$path" || true)"
  actual="$(head -n 1 "$headers" | awk '{print $2}')"

  if [[ "$actual" != "$status" ]]; then
    echo "FAIL $path: expected status $status, got '${actual:-<none>}'" >&2
    failures=$((failures + 1))
  elif [[ -n "$fragment" && "$body" != *"$fragment"* ]]; then
    echo "FAIL $path: body does not contain '$fragment': $body" >&2
    failures=$((failures + 1))
  elif [[ -n "$header" ]] && ! grep -qi "^$header" "$headers"; then
    echo "FAIL $path: missing response header '$header'" >&2
    failures=$((failures + 1))
  else
    echo "ok   $path -> $status"
  fi
  rm -f "$headers"
}

expect /catalog/items/42 200 '"name":"Item 42"'
expect /catalog/items/0 404 ''
expect /billing/invoices/2 200 '"total":21' 'X-Billing-Configured: true'
expect /inventory/stock/abc 200 '"quantity":3' 'X-Inventory-Configured: true'
expect /inventory/stock/unknown 404 ''
# Sku is mapped to an existing type with MinimalOpenApiType (#111): invalid values are rejected by binding.
expect /inventory/stock/abc123 400 ''
expect /health 200 '"status":"ok"'
# Validation is per project: the host's AddValidation() covers its own endpoints...
expect '/health?probe=12345678' 200 '"status":"ok"'
expect '/health?probe=123456789' 400 '"Probe"'

# Authored documents copied from the referenced libraries into the publish output (#106);
# billing's and the host's documents are both named openapi.yaml.
expect /openapi/catalog.yaml 200 'title: Catalog API'
expect /openapi/billing.yaml 200 'title: Billing API'
expect /openapi/inventory.yaml 200 'title: Inventory API'
expect /openapi/health.yaml 200 'operationId: getHealth'

# expect_form <path> <expected status> <expected body fragment> <curl -F arguments...>
expect_form() {
  local path="$1" status="$2" fragment="$3"
  shift 3
  local form_args=() field body actual
  for field in "$@"; do
    form_args+=(-F "$field")
  done
  body="$(curl --silent --show-error --write-out '\n%{http_code}' "${form_args[@]}" "$base_url$path" || true)"
  actual="${body##*$'\n'}"
  body="${body%$'\n'*}"

  if [[ "$actual" != "$status" ]]; then
    echo "FAIL POST $path: expected status $status, got '${actual:-<none>}': $body" >&2
    failures=$((failures + 1))
  elif [[ -n "$fragment" && "$body" != *"$fragment"* ]]; then
    echo "FAIL POST $path: body does not contain '$fragment': $body" >&2
    failures=$((failures + 1))
  else
    echo "ok   POST $path -> $status"
  fi
}

# Multipart endpoint declared and handled in a library (#128): bound field by field by the framework.
image_file="$(mktemp)"
printf 'png' > "$image_file"
if command -v cygpath > /dev/null; then
  # Git Bash on Windows runs a native curl, which cannot read MSYS paths.
  image_file="$(cygpath -m "$image_file")"
fi
expect_form /catalog/items/7/images 200 '"kind":"full-size"' "image=@$image_file;filename=front.png" "kind=full-size" "tags=a" "tags=b" "crop.width=640"
expect_form /catalog/items/7/images 400 '"crop.width"' "image=@$image_file;filename=front.png" "kind=thumbnail" "crop.height=1"
expect_form /catalog/items/7/images 400 '' "image=@$image_file;filename=front.png" "kind=huge"
# ...and the library's AddCatalogValidation() covers the endpoints mapped in the library.
expect_form /catalog/items/7/images 200 '"caption":"twenty characters ok"' "image=@$image_file;filename=front.png" "kind=thumbnail" "caption=twenty characters ok"
expect_form /catalog/items/7/images 400 '"Caption"' "image=@$image_file;filename=front.png" "kind=thumbnail" "caption=twenty-one characters!"
rm -f "$image_file"

if [[ $failures -ne 0 ]]; then
  echo "$failures check(s) failed. Host log:" >&2
  cat "$log_file" >&2
  exit 1
fi

if grep -q "mapped no endpoints" "$log_file"; then
  echo "FAIL: the host logged that no MinimalOpenAPI endpoints were mapped." >&2
  exit 1
fi

echo "Class-library smoke test passed ($mode, $tfm)."
