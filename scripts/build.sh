#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
# Tests reference the API, which references services, data and models.
dotnet restore Syndicator.Tests -warnaserror
dotnet build Syndicator.Tests --no-restore
cd syndicator-frontend
yarn install --frozen-lockfile
yarn build
