# Development container for MinimalOpenAPI.
#
# - .NET 11 SDK (matches global.json) from the devcontainers .NET image, which also provides
#   git, node, jq, unzip, python3 and zlib1g-dev, used by the CI scripts in scripts/ and
#   .github/workflows/scripts/.
# - .NET 10 shared runtimes (Microsoft.NETCore.App + Microsoft.AspNetCore.App): the test, sample
#   and benchmark projects target net10.0, and the multi-targeted ones also run on net11.0.
# - clang: the native toolchain prerequisite for Native AOT publishing (PublishAot=true).
FROM mcr.microsoft.com/devcontainers/dotnet:11.0

COPY --from=mcr.microsoft.com/dotnet/aspnet:10.0 /usr/share/dotnet/shared/ /usr/share/dotnet/shared/

RUN apt-get update \
    && export DEBIAN_FRONTEND=noninteractive \
    && apt-get install -y --no-install-recommends clang zlib1g-dev jq unzip python3 \
    && apt-get clean \
    && rm -rf /var/lib/apt/lists/*

# Pre-create the directories that named volumes are mounted on, so the volumes are owned by the
# vscode user: the NuGet package cache and the Claude Code configuration.
RUN mkdir -p /home/vscode/.nuget/packages /home/vscode/.claude \
    && chown -R vscode:vscode /home/vscode/.nuget /home/vscode/.claude
