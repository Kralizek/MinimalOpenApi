#!/usr/bin/env bash
# Runs the validation suites with MinimalOpenApiValidationRegistration=false set in the host project, in the
# referenced endpoint library, or in both (#168). The registration is assembly-local: opting out in one project leaves
# the registration of every other endpoint-generating project in place. The default configuration is covered by the
# ordinary test run. Usage: scripts/test-validation-registration.sh [Debug|Release]
set -euo pipefail

cd "$(dirname "$0")/.."
configuration="${1:-Debug}"

run() {
  local project="$1" tfm="$2"
  shift 2
  echo "== $project $tfm $*"
  dotnet test "tests/$project" --configuration "$configuration" -f "$tfm" "$@"
}

for project in MinimalOpenAPI.ValidationTests MinimalOpenAPI.ValidationTests.Rdg; do
  # Host only, library only, and both, on .NET 11 where the registration is generated.
  run "$project" net11.0 -p:ValidationTestsHostRegistration=false
  run "$project" net11.0 -p:ValidationTestsLibraryRegistration=false
  run "$project" net11.0 -p:MinimalOpenApiValidationRegistration=false
  # On .NET 10 the opt-out changes nothing: no registration is generated there.
  run "$project" net10.0 -p:MinimalOpenApiValidationRegistration=false
  # Single-phase orchestration never generates the registration; the opt-out must not change that either.
  run "$project" net11.0 -p:MinimalOpenApiValidationRegistration=false -p:MinimalOpenApiPreCompilation=false
done
