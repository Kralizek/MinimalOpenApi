#!/usr/bin/env bash
# Exercise the exact package staged in artifacts/ with reflection-free JSON under CoreCLR.
set -euo pipefail

cd "$(dirname "$0")/.."
shopt -s nullglob
packages=(artifacts/MinimalOpenAPI.*.nupkg)
if (( ${#packages[@]} != 1 )); then
  echo "Expected exactly one packed MinimalOpenAPI package in artifacts/." >&2
  exit 1
fi
command -v jq >/dev/null || { echo "jq is required for HTTP assertions." >&2; exit 1; }

version="${packages[0]#artifacts/MinimalOpenAPI.}"
version="${version%.nupkg}"
project=tests/MinimalOpenAPI.JitCertification/MinimalOpenAPI.JitCertification.csproj
out="$(mktemp -d)"
export NUGET_PACKAGES="$out/nuget"
port="${1:-5189}"
base="http://127.0.0.1:$port"
pid=""
stop_host() {
  if [[ -n "$pid" ]]; then
    kill "$pid" 2>/dev/null || true
    wait "$pid" 2>/dev/null || true
    pid=""
  fi
}
trap 'stop_host; rm -rf "$out"' EXIT

dotnet restore "$project" --configfile sample/SmokeTest/nuget.config "-p:PackedMinimalOpenApiVersion=$version"
for tfm in net10.0 net11.0; do
  registrations=(true)
  [[ "$tfm" != net11.0 ]] || registrations+=(false)
  for rdg in false true; do
    for registration in "${registrations[@]}"; do
      variant="$out/$tfm-$rdg-$registration"
      dotnet publish "$project" --no-restore -c Release -f "$tfm" -o "$variant" --warnaserror \
        "-p:PackedMinimalOpenApiVersion=$version" "-p:EnableRequestDelegateGenerator=$rdg" \
        "-p:MinimalOpenApiValidationRegistration=$registration"
      for validation in false true; do
        validates="$validation"
        [[ "$tfm" != net11.0 || "$registration" != true ]] || validates=true
        echo "JIT certification: $tfm, RDG=$rdg, generated registration=$registration, explicit registration=$validation"
        if curl --silent --connect-timeout 1 --max-time 2 --output /dev/null "$base"; then
          echo "Port $port is already in use." >&2
          exit 1
        fi
        dotnet "$variant/MinimalOpenAPI.JitCertification.dll" --urls "$base" --validation "$validation" > "$variant/host.log" 2>&1 &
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
          cat "$variant/host.log" >&2
          exit 1
        fi
        if ! bash scripts/assert-certification-http.sh "$base" "$validates" "$variant/http"; then
          cat "$variant/host.log" >&2
          exit 1
        fi
        stop_host
      done
    done
  done
done
