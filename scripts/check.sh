#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
bash scripts/test-polling.sh
./scripts/build.sh
dotnet test Syndicator.Tests --no-build
(cd syndicator-frontend && yarn lint && yarn test)
./scripts/models.sh --check
