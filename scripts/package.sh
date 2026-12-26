#!/usr/bin/env bash
# Run after scripts/check.sh; bundle the exact tested client with the API and worker.
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p artifacts
stage=$(mktemp -d)
trap 'rm -rf "$stage"' EXIT
dotnet publish syndicator-backend -c Release -r linux-x64 --self-contained true -o "$stage"
cp -R syndicator-frontend/dist "$stage/wwwroot"
test -s "$stage/wwwroot/index.html"
test -s "$stage/wwwroot/redirect.html"
chmod 0755 "$stage"
tar -C "$stage" -czf artifacts/syndicator-linux-x64.tar.gz .

# Stamp only trusted delivery refs. Never substitute arbitrary PR branch names.
if [[ ${GITHUB_REF:-} == refs/heads/main || ${GITHUB_REF:-} == refs/heads/master ]]; then
    [[ $GITHUB_REPOSITORY =~ ^[a-zA-Z0-9_.-]+/[a-zA-Z0-9_.-]+$ ]]
    sed -e "s|^repository=.*|repository=$GITHUB_REPOSITORY|" \
        -e "s|^branch=.*|branch=${GITHUB_REF#refs/heads/}|" scripts/syndicator.sh > artifacts/syndicator.sh
else
    cp scripts/syndicator.sh artifacts/syndicator.sh
fi
chmod 0755 artifacts/syndicator.sh
