#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
./scripts/build.sh
dotnet test Syndicator.Tests --no-build
(cd syndicator-frontend && yarn lint && yarn test)
./scripts/models.sh --check
