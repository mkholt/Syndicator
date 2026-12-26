#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
dotnet tool restore
dotnet build Syndicator.Models
out=$(mktemp -d)
trap 'rm -rf "$out"' EXIT
(cd Syndicator.Models && dotnet tool run dotnet-typegen generate --config-path tgconfig.json --output-folder "$out")
# TypeGen enumerates barrel exports in filesystem order.
for barrel in "$out/index.ts" "$out/enums/index.ts"; do
    { grep -v '^export ' "$barrel"; grep '^export ' "$barrel" | LC_ALL=C sort; } > "$barrel.sorted"
    mv "$barrel.sorted" "$barrel"
done
models=syndicator-frontend/src/models
if [[ ${1:-} == --check ]]; then
    # Compare whole trees, including additions and obsolete files, without editing the checkout.
    diff -ru "$models" "$out"
else
    # This directory contains generated sources only.
    rm -rf "$models"
    cp -R "$out" "$models"
fi
