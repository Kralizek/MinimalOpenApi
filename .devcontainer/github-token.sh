# Sourced from ~/.bashrc in the dev container (added by postCreateCommand in devcontainer.json).
#
# initializeCommand runs `gh auth token` on the host every time the container starts and writes the
# token to .devcontainer/.gh-token (git-ignored). This exports it for the gh CLI (GH_TOKEN,
# GITHUB_TOKEN) and for the GitHub MCP server used by Claude Code (GITHUB_PERSONAL_ACCESS_TOKEN).
# When the host has no gh login the file is empty and nothing is exported, so a `gh auth login`
# made inside the container keeps working.
_gh_token_file="$(dirname "${BASH_SOURCE[0]}")/.gh-token"
if [ -s "$_gh_token_file" ]; then
  _gh_token="$(tr -d '\r\n' < "$_gh_token_file")"
  if [ -n "$_gh_token" ]; then
    export GH_TOKEN="$_gh_token"
    export GITHUB_TOKEN="$_gh_token"
    export GITHUB_PERSONAL_ACCESS_TOKEN="$_gh_token"
  fi
fi
unset _gh_token_file _gh_token
