#!/bin/zsh
# The full difficulty matrix of the campaign (section A of docs/08), from a private
# copy of the build so that the sources can be rebuilt while it runs.
# Writes core.csv, sizes.csv, noperish.csv and competent.csv to out/campaign.
set -e
source "${0:A:h}/env.sh"
cd "$ROOT"
dotnet build src/Sim.Tests -c Release -o out/campaign-bin --nologo -v quiet

# B2_PARTS=rest skips the two main files (they take about half an hour).
run() {
  env B2_CAMPAIGN=matrix B2_SEEDS=101-140 B2_YEARS=10 B2_DIFF=easy,medium,hard B2_SKILL=Expert,Average \
    B2_CLIMATE=mild,fair,harsh B2_STYLE=Valleys,Mountains B2_DIS=0,1 "$@" \
    dotnet vstest out/campaign-bin/Banished2.Sim.Tests.dll --TestCaseFilter:"FullyQualifiedName~BotSweepTests.BotSweep" >/dev/null
}

if [[ "$B2_PARTS" != rest ]]; then
  run B2_NAME=core B2_SIZE=256 B2_PER=1
  echo core done
  run B2_NAME=competent B2_SIZE=256 B2_PER=1 B2_STRATEGY=competent
  echo competent done
fi
# One factor at a time for the rest, with half the seeds (the large maps are slow).
run B2_NAME=sizes B2_SIZE=384,512 B2_PER=1 B2_STYLE=Valleys B2_SEEDS=101-120
echo sizes done
run B2_NAME=noperish B2_SIZE=256 B2_PER=0 B2_STYLE=Valleys B2_SEEDS=101-120
echo noperish done
