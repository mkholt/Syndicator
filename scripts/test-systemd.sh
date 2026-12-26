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
    "repos/$ORIGIN/actions/workflows/ci-cd.yml/runs?branch=$BRANCH&event=push&status=success&per_page=1") echo "$RUN" ;;
    "repos/$ORIGIN/actions/runs/$RUN/artifacts?name=syndicator-linux-x64")
        hash=$(sha256sum "$ARCHIVE")
        printf '123\tsha256:%s\n' "${hash%% *}" ;;
    "repos/$ORIGIN/actions/artifacts/123/zip") cat "$ARCHIVE" ;;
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
installer() {
    local run=$1
    shift
    sudo env -u SUDO_USER PATH="$mock:$PATH" RUN="$run" ARCHIVE="$mock/test.zip" \
        ORIGIN="$origin" BRANCH="$branch" bash artifacts/syndicator.sh "$@"
}
installer 1 setup 11111111-1111-1111-1111-111111111111 \
    22222222-2222-2222-2222-222222222222 33333333-3333-3333-3333-333333333333
installer 1 update
installer 2 update
[[ $(readlink /opt/syndicator/current) == /opt/syndicator/releases/2-123 ]]
installer 2 backup
# Simulate a migration that writes data and then fails. The installer must restore
# the snapshot and the prior service, rather than just changing the symlink.
mkdir -p "$mock/bad/wwwroot"
echo test > "$mock/bad/wwwroot/index.html"
echo test > "$mock/bad/wwwroot/redirect.html"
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
