#!/usr/bin/env bash
# Smoke-test the actual archive, without a tenant, systemd or a machine-wide SDK.
set -euo pipefail
cd "$(dirname "$0")/.."
bash -n artifacts/syndicator.sh
work=$(mktemp -d)
pid=''
cleanup() {
    if [[ -n $pid ]]; then kill "$pid" || true; wait "$pid" || true; fi
    rm -rf "$work"
}
trap cleanup EXIT
archive=artifacts/syndicator-linux-x64.tar.gz
tar -xzf "$archive" -C "$work"
url=http://127.0.0.1:15080
export ConnectionStrings__Sqlite="Data Source=$work/test.db"
export Authentication__PublicOrigin=https://reader.example.org
export Authentication__Providers__Google__Authority=https://accounts.google.com
export Authentication__Providers__Google__ClientId=fixture
export Authentication__Providers__Google__ClientSecret=fixture-secret
(
    cd "$work"
    ./Syndicator.Backend --migrate
    ./Syndicator.Backend --migrate
) > "$work/migrate.log" || { cat "$work/migrate.log"; exit 1; }
test -s "$work/test.db"
(cd "$work" && exec ./Syndicator.Backend --urls "$url") > "$work/server.log" 2>&1 &
pid=$!
for ((i=0; i<30; i++)); do
    if [[ $(curl -fs --max-time 2 "$url/healthz") == ready ]]; then break; fi
    sleep 1
done
curl -fsS "$url/healthz" >/dev/null || { cat "$work/server.log"; exit 1; }
curl -fsS "$url/feed/edit" | cmp - "$work/wwwroot/index.html"
session=$(curl -fsS "$url/api/auth/session")
[[ $session == *Google* && $session != *fixture* ]]
[[ $(curl -s -o /dev/null -w '%{http_code}' "$url/api/feeds") == 401 ]]
[[ $(curl -s -o /dev/null -w '%{http_code}' "$url/api/missing") == 404 ]]
