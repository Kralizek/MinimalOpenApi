# Contributing

Contributions are welcome — thanks for taking the time!

## Prerequisites

- [.NET SDK](https://dotnet.microsoft.com/download) (see `global.json` for the required version)
- A C# IDE or editor (Visual Studio, Rider, VS Code with C# Dev Kit)

### Dev container

Alternatively, open the repository in the dev container defined in `.devcontainer/` (VS Code Dev Containers, GitHub Codespaces or the `devcontainer` CLI). It provides the .NET 11 SDK, the .NET 10 runtime, the tools used by the `scripts/` smoke tests, `clang` for Native AOT publishing, the GitHub CLI and Claude Code. Sample apps started with `dotnet run` listen on port 8080.

Claude Code in the container does not use the host's login: run `claude` and log in with whichever account you want. The login is kept in a Docker volume across rebuilds. To keep several accounts side by side, set `DEVCONTAINER_CLAUDE_PROFILE` (for example `personal` or `work`) on the host before opening the container. Each profile gets its own volume, and changing it requires rebuilding the container.

The GitHub CLI in the container does use the host's login: each start signs it in with the token from `gh auth token` on the host, and shells and VS Code get the same token as `GITHUB_TOKEN` and `GITHUB_PERSONAL_ACCESS_TOKEN` (used by the GitHub MCP server). If the host has no GitHub CLI login, or the repository was cloned into a container volume, the container starts without one: sign in inside it with `env -u GITHUB_TOKEN gh auth login`. The container shares the host's token, so sign out inside it only with `gh auth logout --no-revoke`: a plain `gh auth logout` revokes the token and signs the host out too.

On Windows, prefer **Dev Containers: Clone Repository in Container Volume**: file I/O in a bind-mounted Windows checkout is much slower. C# files are checked out with LF line endings on every platform (`.gitattributes`), which `dotnet format --verify-no-changes` requires; a clone made before that rule keeps CRLF files until you run `git rm --cached -r . && git reset --hard`.

## Building locally

```bash
dotnet build
```

The build enforces `--warnaserror`, so zero warnings are expected. Fix any warnings before opening a PR.

## Running the tests

```bash
dotnet test
```

This runs all unit and integration tests. Make sure everything passes before submitting.

## Running the sample app

```bash
cd sample/BasicTodo
dotnet run
```

The sample exposes a simple Todo API. It is a good way to verify end-to-end behaviour after source-generator changes.

## Pull request expectations

- **Open an issue first** for anything non-trivial so we can agree on the approach before you invest time coding.
- Keep changes **small and focused** — one logical change per PR.
- Update or add tests for any changed behaviour.
- Update documentation (README, XML docs, `docs/`) if relevant.
- The CI pipeline must be green before a PR can be merged.

## Code style

The repository includes an `.editorconfig`. Your IDE should pick it up automatically.

## Automation and coding agents

If you are an automated coding agent, also read [`AGENTS.md`](AGENTS.md) for the operational guide specific to this repository.

If you are using a coding agent to **consume** this library in another project, refer to [`docs/consumer-agents.md`](docs/consumer-agents.md) for the consumer-facing agent guide.

## Reporting issues

Please use the issue templates in `.github/ISSUE_TEMPLATE/` when opening bugs or feature requests.
