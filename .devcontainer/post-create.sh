#!/usr/bin/env bash
# Runs once inside the dev container after it is created (postCreateCommand in devcontainer.json).
# Safe to run again by hand: every step is idempotent.
set -euo pipefail

devcontainer_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
workspace="$(dirname "$devcontainer_dir")"
cd "$workspace"

# Git settings go in the system config (/etc/gitconfig), never in ~/.gitconfig: VS Code copies the
# host's ~/.gitconfig (user.name, user.email, aliases, ...) into the container only when the
# container has none yet, and this script runs before that copy.

# The workspace is a bind mount owned by another uid; without this git refuses to run, and MinVer
# (which reads tags for the package version) fails the build.
git config --system --get-all safe.directory | grep -qxF "$workspace" \
  || sudo git config --system --add safe.directory "$workspace"

# A Windows checkout has CRLF text files; "input" stops git in the container from reporting every
# file as modified. A core.autocrlf in the host .gitconfig copied in by VS Code takes precedence.
git config --system --get core.autocrlf >/dev/null \
  || sudo git config --system core.autocrlf input

# Export the host's GitHub token (written by initializeCommand) in every shell.
grep -qsF github-token.sh ~/.bashrc \
  || echo ". $devcontainer_dir/github-token.sh" >> ~/.bashrc

# Lets the https launch profiles start.
dotnet dev-certs https

dotnet restore
