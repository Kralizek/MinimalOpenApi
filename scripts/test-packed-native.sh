#!/usr/bin/env bash
# Publish the certification consumer from the exact package staged in artifacts/ as a Native AOT and as a
# trimmed self-contained application, and run the certification HTTP assertions against the published binaries.
# Any trimming or AOT warning fails the publish (--warnaserror).
set -euo pipefail

cd "$(dirname "$0")/.."
shopt -s nullglob
packages=(artifacts/MinimalOpenAPI.*.nupkg)
if (( ${#packages[@]} != 1 )); then
  echo "Expected exactly one packed MinimalOpenAPI package in artifacts/." >&2
  exit 1
fi
command -v jq >/dev/null || { echo "jq is required for HTTP assertions." >&2; exit 1; }

case "$(uname -s)-$(uname -m)" in
  Linux-x86_64) rid=linux-x64 ;;
  Linux-aarch64 | Linux-arm64) rid=linux-arm64 ;;
  Darwin-arm64) rid=osx-arm64 ;;
  Darwin-x86_64) rid=osx-x64 ;;
  *) echo "Unsupported platform for native certification: $(uname -s)-$(uname -m)" >&2; exit 1 ;;
esac

version="${packages[0]#artifacts/MinimalOpenAPI.}"
version="${version%.nupkg}"
project=tests/MinimalOpenAPI.JitCertification/MinimalOpenAPI.JitCertification.csproj
out="$(mktemp -d)"
export NUGET_PACKAGES="$out/nuget"
evidence="${MINIMALOPENAPI_NATIVE_EVIDENCE_DIR:-$out/evidence}"
mkdir -p "$evidence"
port="${1:-5190}"
base="http://127.0.0.1:$port"
pid=""
stop_host() {
  if [[ -n "$pid" ]]; then
    kill "$pid" 2>/dev/null || true
    wait "$pid" 2>/dev/null || true
    pid=""
  fi
}
cleanup() {
  local status=$?
  stop_host
  if (( status == 0 )); then
    rm -rf "$out"
  else
    echo "Native certification failed; evidence: $evidence; work directory: $out" >&2
  fi
}
trap cleanup EXIT

sha256sum "${packages[0]}" > "$evidence/staged.sha256"
dotnet restore "$project" --configfile sample/SmokeTest/nuget.config "-p:PackedMinimalOpenApiVersion=$version" \
  |& tee "$evidence/restore.log"
restored="$NUGET_PACKAGES/minimalopenapi/$version/minimalopenapi.$version.nupkg"
if ! cmp -s "${packages[0]}" "$restored"; then
  echo "The restored package does not match the staged package: $restored" >&2
  exit 1
fi
for tfm in net10.0 net11.0; do
  registrations=(true)
  [[ "$tfm" != net11.0 ]] || registrations+=(false)
  for mode in aot trimmed; do
    if [[ "$mode" == aot ]]; then
      publish_mode=(-p:PublishAot=true)
    else
      publish_mode=(-p:PublishTrimmed=true --self-contained)
    fi
    for registration in "${registrations[@]}"; do
      name="$tfm-$mode-registration-$registration"
      variant="$out/$name"
      logs="$evidence/$name"
      mkdir -p "$logs"
      # Publishing natively or trimmed implies the Request Delegate Generator; an endpoint it does not
      # intercept falls back to RequestDelegateFactory and reports IL2026/IL3050, which --warnaserror rejects.
      dotnet publish "$project" -c Release -f "$tfm" -r "$rid" -o "$variant" --warnaserror \
        --configfile sample/SmokeTest/nuget.config "${publish_mode[@]}" \
        "-p:PackedMinimalOpenApiVersion=$version" \
        "-p:MinimalOpenApiValidationRegistration=$registration" |& tee "$logs/publish.log"
      if grep -qE "warning (IL|MOA|RDG)[0-9]+" "$logs/publish.log"; then
        echo "The $name publish reported trimming, AOT or generator warnings." >&2
        exit 1
      fi
      for validation in false true; do
        validates="$validation"
        [[ "$tfm" != net11.0 || "$registration" != true ]] || validates=true
        run="$logs/validation-$validation"
        mkdir -p "$run"
        echo "Native certification: $tfm, $mode, generated registration=$registration, explicit registration=$validation, validates=$validates" \
          | tee "$run/configuration.txt"
        if curl --silent --connect-timeout 1 --max-time 2 --output /dev/null "$base"; then
          echo "Port $port is already in use." >&2
          exit 1
        fi
        "$variant/MinimalOpenAPI.JitCertification" --urls "$base" --validation "$validation" > "$run/host.log" 2>&1 &
        pid=$!
        ready=false
        for _ in $(seq 1 40); do
          if curl --silent --fail --connect-timeout 1 --max-time 2 --output /dev/null "$base/ping"; then
            ready=true
            break
          fi
          if ! kill -0 "$pid" 2>/dev/null; then break; fi
          sleep 0.5
        done
        if [[ "$ready" != true ]] || ! kill -0 "$pid" 2>/dev/null; then
          cat "$run/host.log" >&2
          exit 1
        fi
        if ! bash scripts/assert-certification-http.sh "$base" "$validates" "$run/http" |& tee "$run/http.log"; then
          cat "$run/host.log" >&2
          exit 1
        fi
        stop_host
      done
    done
  done
done
