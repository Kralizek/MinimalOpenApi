#!/usr/bin/env bash
# Runs the executable compatibility matrix in every generator mode on .NET 10 and .NET 11.
# Output: spikes/enum-codecs/results/{http,json,behavior}-<Mode>-<tfm>.tsv
set -euo pipefail
cd "$(dirname "$0")/.."
for mode in Baseline BodyFix Generic Specialized; do
  for tfm in net10.0 net11.0; do
    echo "== $mode / $tfm"
    dotnet test EnumSpike.Tests --no-restore -c Release -f "$tfm" -p:EnumCodecMode="$mode" --logger "console;verbosity=minimal" 2>&1 \
      | grep -E "error|Passed!|Failed!|^\s+Failed " || true
  done
done
