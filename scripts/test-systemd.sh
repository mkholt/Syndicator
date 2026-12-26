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
case "$2" in
    "repos/$ORIGIN/contents/scripts/syndicator.sh?ref=$BRANCH")
        [[ $3 == -H && $4 == 'Accept: application/vnd.github.raw+json' ]] || exit 1
        cat scripts/syndicator.sh
        if [[ $RUN == invalid ]]; then echo 'if'; fi
        if [[ $RUN == interrupted ]]; then exit 1; fi ;;
    "repos/$ORIGIN/actions/workflows/ci-cd.yml/runs?branch=$BRANCH&event=push&status=success&per_page=1") echo "$RUN" ;;
    "repos/$ORIGIN/actions/runs/$RUN/artifacts?name=syndicator-linux-x64")
        hash=$(sha256sum "$ARCHIVE")
        printf '123\tsha256:%s\n' "${hash%% *}" ;;
    "repos/$ORIGIN/actions/artifacts/123/zip") cat "$ARCHIVE" ;;
    "repos/$ORIGIN/releases?per_page=100")
        hash=$(sha256sum "$NIGHTLY")
        jq -nr --arg digest "sha256:${hash%% *}" '
            [{tag_name: "v1", prerelease: true},
             {tag_name: ("nightly-" + ("a" * 40)), prerelease: true, draft: true},
             {tag_name: ("nightly-" + ("b" * 40)), prerelease: true, draft: false,
              assets: [{name: "syndicator-linux-x64.tar.gz", state: "uploaded", id: 456, digest: $digest}]}]
        ' | jq -r "$5" ;;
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
    sudo env -u SUDO_USER PATH="$mock:$PATH" RUN="$run" ARCHIVE="$mock/test.zip" \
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
installer 1 update snapshot
[[ $(readlink /opt/syndicator/current) == /opt/syndicator/releases/1-123.* ]]
installer 2 update snapshot
[[ $(readlink /opt/syndicator/current) == /opt/syndicator/releases/2-123 ]]
installer 2 backup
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
installer 3 update || result=$?
[[ $result == 42 && $(readlink /opt/syndicator/current) == /opt/syndicator/releases/2-123 ]]
installer 2 update
curl -fsS http://127.0.0.1:5080/healthz | grep -q ready
