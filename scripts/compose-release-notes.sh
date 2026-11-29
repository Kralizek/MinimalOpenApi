#!/usr/bin/env bash
# Composes the GitHub Release body that precedes GitHub's generated notes:
#
#   1. the optional, hand-written intro in .github/release-notes/<version>.md;
#   2. the CHANGELOG.md section extracted by extract-changelog-section.
#
# Usage: compose-release-notes.sh <version> <changelog-notes-file> <output-file>
#
# <changelog-notes-file> may be empty when no changelog section was found.
# When running in GitHub Actions, writes the `file` (empty when there are no notes)
# and `intro` (true/false) outputs and a preview to the job summary.
set -euo pipefail

if [[ $# -ne 3 ]]; then
  echo "Usage: $0 <version> <changelog-notes-file> <output-file>" >&2
  exit 1
fi

version="$1"
changelog_notes="$2"
output_file="$3"
notes_dir="${RELEASE_NOTES_DIR:-.github/release-notes}"
intro_file="$notes_dir/$version.md"

if [[ -z "$version" || "$version" == */* ]]; then
  echo "Invalid version: '$version'" >&2
  exit 1
fi
if [[ -n "$changelog_notes" && ! -f "$changelog_notes" ]]; then
  echo "Changelog notes file does not exist: $changelog_notes" >&2
  exit 1
fi

# Prints a Markdown file without carriage returns or surrounding blank lines.
trimmed() {
  tr -d '\r' < "$1" | awk '
    { lines[NR] = $0 }
    END {
      last = NR
      while (last > 0 && lines[last] ~ /^[ \t]*$/) last--
      first = 1
      while (first <= last && lines[first] ~ /^[ \t]*$/) first++
      for (i = first; i <= last; i++) print lines[i]
    }
  '
}

parts=()
has_intro=false
if [[ -f "$intro_file" ]]; then
  intro=$(trimmed "$intro_file")
  if [[ -z "${intro//[[:space:]]/}" ]]; then
    echo "::error file=$intro_file::Release notes intro is empty; add content or delete the file." >&2
    exit 1
  fi
  parts+=("$intro")
  has_intro=true
  echo "Using release notes intro $intro_file."
else
  echo "No release notes intro at $intro_file."
fi

if [[ -n "$changelog_notes" ]]; then
  parts+=("$(trimmed "$changelog_notes")")
fi

mkdir -p "$(dirname "$output_file")"
: > "$output_file"
for i in "${!parts[@]}"; do
  if [[ "$i" -gt 0 ]]; then echo >> "$output_file"; fi
  printf '%s\n' "${parts[$i]}" >> "$output_file"
done

if [[ -n "${GITHUB_OUTPUT:-}" ]]; then
  {
    if [[ -s "$output_file" ]]; then echo "file=$output_file"; else echo "file="; fi
    echo "intro=$has_intro"
  } >> "$GITHUB_OUTPUT"
fi

if [[ -n "${GITHUB_STEP_SUMMARY:-}" ]]; then
  {
    echo "# Release notes preview"
    echo
    if [[ -s "$output_file" ]]; then
      cat "$output_file"
      echo
    fi
    echo "_GitHub's generated notes (\`## What's Changed\`) follow in the published release._"
  } >> "$GITHUB_STEP_SUMMARY"
fi
