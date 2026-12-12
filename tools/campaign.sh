#!/bin/zsh
# Runs one part of the test campaign (docs/08-caderno-de-testes.md).
#   tools/campaign.sh matrix|invariants|saves|limits|perf|trace|stuck|savewatch
#   savewatch: plays a real save forward (B2_SAVE=path B2_DAYS=n) and lists who stands still in the cold and who dies.
# Settings go in B2_* environment variables; results go to out/campaign (B2_OUT).
#   B2_DIFF=hard B2_SEEDS=101-140 B2_NAME=hard tools/campaign.sh matrix
# Set B2_NO_BUILD=1 when the tests are already built (several runs in a row).
set -e
source "${0:A:h}/env.sh"
cd "$ROOT"

[[ -n "$1" ]] || { echo "usage: tools/campaign.sh matrix|invariants|saves|limits|perf|trace|stuck" >&2; exit 2; }
[[ -n "$B2_NO_BUILD" ]] || dotnet build src/Sim.Tests -c Release --nologo -v quiet
B2_CAMPAIGN="$1" dotnet test src/Sim.Tests -c Release --no-build --nologo \
  --filter "FullyQualifiedName~BotSweepTests.BotSweep" --logger "console;verbosity=detailed"
