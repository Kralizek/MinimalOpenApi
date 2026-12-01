#!/usr/bin/env bash
# Runs once inside the dev container after it is created (postCreateCommand in devcontainer.json).
# Safe to run again by hand: every step is idempotent.
set -euo pipefail

devcontainer_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
workspace="$(dirname "$devcontainer_dir")"
cd "$workspace"

# The workspace is a bind mount owned by another uid; without this git refuses to run, and MinVer
# (which reads tags for the package version) fails the build.
git config --global --get-all safe.directory | grep -qxF "$workspace" \
  || git config --global --add safe.directory "$workspace"

# A Windows checkout has CRLF text files; "input" stops git in the container from reporting every
# file as modified. A host .gitconfig copied in by VS Code takes precedence.
git config --global --get core.autocrlf >/dev/null \
  || git config --global core.autocrlf input

# Export the host's GitHub token (written by initializeCommand) in every shell.
grep -qsF github-token.sh ~/.bashrc \
  || echo ". $devcontainer_dir/github-token.sh" >> ~/.bashrc

# Lets the https launch profiles start.
dotnet dev-certs https

dotnet restore
