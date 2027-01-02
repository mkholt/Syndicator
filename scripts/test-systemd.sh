#!/usr/bin/env bash
# Disposable GitHub-hosted runners only: exercise real systemd with a fixture GitHub CLI.
set -euo pipefail
cd "$(dirname "$0")/.."
[[ ${GITHUB_ACTIONS:-} == true && ! -e /etc/syndicator && ! -e /opt/syndicator && ! -e /var/lib/syndicator ]] || exit 1
mock=$(mktemp -d)
trap 'sudo systemctl stop syndicator.service || true; rm -rf "$mock"' EXIT
cat > "$mock/gh" <<'MOCK'
#!/usr/bin/env bash
set -eu
if [[ ${GH_TOKEN:-} == fixture ]]; then
    echo "$2" >> "$ARCHIVE.calls"
    [[ $2 != */contents/* ]] || exit 99
fi
sha=aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa
case "$2" in
    "repos/$ORIGIN/contents/scripts/syndicator.sh?ref=$BRANCH")
        [[ $3 == -H && $4 == 'Accept: application/vnd.github.raw+json' ]] || exit 1
        cat scripts/syndicator.sh
        if [[ $RUN == invalid ]]; then echo 'if'; fi
        if [[ $RUN == interrupted ]]; then exit 1; fi ;;
    "repos/$ORIGIN/actions/workflows/ci-cd.yml/runs?branch=$BRANCH&event=push&status=success&per_page=1") echo "$RUN" ;;
    "repos/$ORIGIN/actions/workflows/ci-cd.yml/runs?branch=$BRANCH&event=push&exclude_pull_requests=true&per_page=1")
        [[ $GH_TOKEN == fixture ]]
        if [[ ${5:-} == -i ]]; then
            if [[ ${7:-} == "If-None-Match: $RUN" ]]; then
                printf 'HTTP/2.0 304 Not Modified\r\n\r\n'
                exit 1
            fi
            [[ $RUN != 2 || -z ${REQUIRE_CACHE:-} ]] || exit 1
            printf 'HTTP/2.0 200 OK\r\nETag: %s\r\n\r\n' "$RUN"
        fi
        jq -nr --arg run "$RUN" --arg sha "$sha" --arg outcome "${OUTCOME:-success}" '
            {workflow_runs:[{id:$run,run_attempt:1,head_sha:$sha,conclusion:$outcome}]}' | jq -r "$4" ;;
    "repos/$ORIGIN/git/ref/heads/$BRANCH")
        if [[ $RUN == 4 ]] && grep -q '/zip$' "$ARCHIVE.calls"; then echo bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb; else echo "$sha"; fi ;;
    "repos/$ORIGIN/actions/runs/$RUN/artifacts?name=syndicator-linux-x64")
        hash=$(sha256sum "$ARCHIVE")
        printf '123\tsha256:%s\n' "${hash%% *}" ;;
    "repos/$ORIGIN/actions/artifacts/123/zip") cat "$ARCHIVE" ;;
    "repos/$ORIGIN/releases?per_page=100&page=1"|"repos/$ORIGIN/releases?per_page=1&page=1")
        hash=$(sha256sum "$NIGHTLY")
        jq -nr --arg published "$(date -u +%FT%TZ)" --arg digest "sha256:${hash%% *}" '
            [{tag_name: "v1", prerelease: true},
             {tag_name: ("nightly-" + ("a" * 40)), prerelease: true, draft: true},
             {tag_name: ("nightly-" + ("b" * 40)), prerelease: true, draft: false, published_at: $published,
              assets: [{name: "syndicator-linux-x64.tar.gz", state: "uploaded", id: 456, digest: $digest}]}]
        ' | jq -r "$4" ;;
    "repos/$ORIGIN/releases/assets/456")
        [[ $3 == -H && $4 == 'Accept: application/octet-stream' ]] || exit 1
        cat "$NIGHTLY"
        if [[ $RUN == corrupt ]]; then echo corrupt; fi ;;
    *) exit 1 ;;
esac
MOCK
chmod +x "$mock/gh"
archive=syndicator-linux-x64.tar.gz
python3 -m zipfile -c "$mock/test.zip" "artifacts/$archive"
origin=mkholt/Syndicator
branch=main
if [[ ${GITHUB_REF:-} == refs/heads/main || ${GITHUB_REF:-} == refs/heads/master ]]; then
    origin=$GITHUB_REPOSITORY
    branch=${GITHUB_REF#refs/heads/}
fi
cp artifacts/syndicator.sh "$mock/installed"
installer() {
    local run=$1
    shift
    sudo env -u SUDO_USER PATH="$mock:$PATH" RUN="$run" REQUIRE_CACHE="${REQUIRE_CACHE:-}" OUTCOME="${OUTCOME:-}" ARCHIVE="$mock/test.zip" \
        NIGHTLY="artifacts/$archive" ORIGIN="$origin" BRANCH="$branch" bash "$mock/installed" "$@"
}
installer 1 setup https://reader.example.org
# Never replace the installed script on partial downloads or syntax errors.
if installer interrupted update; then exit 1; fi
if installer invalid self-update; then exit 1; fi
if compgen -G "$mock/installed.*" >/dev/null; then exit 1; fi
cmp artifacts/syndicator.sh "$mock/installed"
echo '# stale copy' >> "$mock/installed"
installer 1 self-update
cmp artifacts/syndicator.sh "$mock/installed"
# Only a re-exec of the refreshed copy can complete the update.
sudo sed -i '/^select_snapshot() {/a\    exit 99' "$mock/installed"
installer 1 update
cmp artifacts/syndicator.sh "$mock/installed"
[[ -x $mock/installed ]]
if installer corrupt update nightly; then exit 1; fi
[[ $(readlink /opt/syndicator/current) == /opt/syndicator/releases/1-123 ]]
installer 1 update nightly
installer 1 update
[[ $(readlink /opt/syndicator/current) == /opt/syndicator/releases/nightly-456 ]]
# Install the timer, but disable it before exercising checks with the fixture CLI.
if installer 1 auto-update check; then exit 1; fi
sudo install -m 0600 /dev/null /etc/syndicator/github-token
echo fixture | sudo tee /etc/syndicator/github-token >/dev/null
sudo install -m 0755 "$mock/installed" /usr/local/sbin/syndicator
sudo /usr/local/sbin/syndicator auto-update enable 10m
sudo /usr/local/sbin/syndicator auto-update status | grep -Fx 'Snapshot interval: 10m'
grep -Fx 'ExecStart=/usr/local/sbin/syndicator auto-update tick' /etc/systemd/system/syndicator-update.service
sudo systemctl is-active --quiet syndicator-update.timer
sudo /usr/local/sbin/syndicator auto-update disable
: > "$mock/test.zip.calls"
installer 1 auto-update tick
: > "$mock/test.zip.calls"
installer 1 auto-update tick
[[ ! -s $mock/test.zip.calls ]]
installer 1 auto-update check
[[ $(wc -l < "$mock/test.zip.calls") == 1 ]]
[[ $(readlink /opt/syndicator/current) == /opt/syndicator/releases/nightly-456 ]]
installer 1 update snapshot
[[ $(readlink /opt/syndicator/current) == /opt/syndicator/releases/1-123.* ]]
installer 2 update snapshot
[[ $(readlink /opt/syndicator/current) == /opt/syndicator/releases/2-123 ]]
installer 2 backup
# A stopped service and busy lock must not cause network access or restarts.
: > "$mock/test.zip.calls.tmp"
sudo mv "$mock/test.zip.calls.tmp" "$mock/test.zip.calls"
sudo systemctl stop syndicator.service
installer 2 auto-update check
if sudo systemctl is-active --quiet syndicator.service; then exit 1; fi
sudo systemctl start syndicator.service
curl -fsS --retry 10 --retry-delay 1 --retry-all-errors http://127.0.0.1:5080/healthz | grep -q ready
sudo flock /run/syndicator-deploy.lock /usr/local/sbin/syndicator auto-update check
[[ ! -s $mock/test.zip.calls ]]
installer 2 auto-update tick
[[ -s $mock/test.zip.calls ]]
: > "$mock/test.zip.calls"
installer 2 auto-update tick
[[ ! -s $mock/test.zip.calls ]]
REQUIRE_CACHE=1 installer 2 auto-update check
OUTCOME=pending installer 3 auto-update check
OUTCOME=failure installer 3 auto-update check
[[ $(wc -l < "$mock/test.zip.calls") == 3 ]]
# Branch moved while downloading 4; the next successful check installs only 5.
installer 4 auto-update check
grep -q '/zip$' "$mock/test.zip.calls"
[[ ! -e /opt/syndicator/releases/4-123 ]]
[[ $(readlink /opt/syndicator/current) == /opt/syndicator/releases/2-123 ]]
echo '1 1' | sudo tee /etc/syndicator/retention >/dev/null
sudo systemctl reset-failed syndicator.service
installer 5 auto-update check
installer 6 auto-update check
[[ $(readlink /opt/syndicator/current) == /opt/syndicator/releases/6-123 ]]
[[ -d /opt/syndicator/releases/5-123 ]] # protected by retained backup
[[ $(sudo find /var/backups/syndicator -name automatic | wc -l) == 1 ]]
installer 7 auto-update check
[[ ! -e /opt/syndicator/releases/5-123 && -d /opt/syndicator/releases/6-123 ]]
# Simulate a migration that writes data and then fails. The installer must restore
# the snapshot and the prior service, rather than just changing the symlink.
mkdir -p "$mock/bad/wwwroot"
echo test > "$mock/bad/wwwroot/index.html"
cat > "$mock/bad/Syndicator.Backend" <<'BAD'
#!/usr/bin/env bash
echo broken > /var/lib/syndicator/syndicator.db
exit 42
BAD
chmod +x "$mock/bad/Syndicator.Backend"
tar -czf "$mock/$archive" -C "$mock/bad" .
python3 -m zipfile -c "$mock/test.zip" "$mock/$archive"
result=0
installer 8 auto-update check || result=$?
[[ $result == 42 && $(readlink /opt/syndicator/current) == /opt/syndicator/releases/7-123 ]]
: > "$mock/test.zip.calls"
installer 8 auto-update check
if grep -q '/zip$' "$mock/test.zip.calls"; then exit 1; fi
installer 7 update
python3 -m zipfile -c "$mock/test.zip" "artifacts/$archive"
installer 8 auto-update retry
[[ $(readlink /opt/syndicator/current) == /opt/syndicator/releases/8-123 ]]
if sudo test -e /var/lib/syndicator-deploy/failed; then exit 1; fi
curl -fsS http://127.0.0.1:5080/healthz | grep -q ready
