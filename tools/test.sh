#!/bin/zsh
# Runs every automated check: build with warnings as errors, unit tests and
# the performance budgets of the simulation. Run it before every commit.
set -e
source "${0:A:h}/env.sh"
cd "$ROOT"

echo "== Build =="
dotnet build Emberfold.sln -c Release --nologo -v quiet

echo "== Tests =="
dotnet test src/Sim.Tests -c Release --no-build --nologo -v quiet

echo "== Performance budgets =="
dotnet run -c Release --no-build --project src/Sim.Bench -- --check
