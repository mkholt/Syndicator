#!/usr/bin/env bash
# Standalone installer for a single systemd host. No checkout or SDK required.
set -Eeuo pipefail
umask 022
# The source copy targets this repository; CD stamps each download with its origin.
repository=mkholt/Syndicator
branch=main
base=/opt/syndicator
etc=/etc/syndicator
data=/var/lib/syndicator
backups=/var/backups/syndicator
unit=syndicator.service
package=syndicator-linux-x64
app=Syndicator.Backend
url=http://127.0.0.1:5080

fail() { echo "syndicator: $*" >&2; exit 1; }
usage() {
    echo "Source: $repository ($branch)"
    cat <<'HELP'
Usage (as root):
  syndicator.sh setup HTTPS_ORIGIN [snapshot|nightly]
  syndicator.sh update [snapshot|nightly]
  syndicator.sh self-update  Refresh only this script from the repository
  syndicator.sh backup     Stop briefly and snapshot the SQLite directory
  syndicator.sh status     Show the active release and service status
  syndicator.sh restart    Reload settings and restart the service
  syndicator.sh logs       Show recent journal entries
Setup defaults to snapshot. Update stays on the installed channel unless specified.
Update refreshes this script first. GitHub CLI needs repository contents access
and access to Actions artifacts (snapshot) or releases (nightly).
HELP
}

# Prefer the invoking administrator's GitHub CLI configuration. The service never
# needs GitHub access. Use the REST filters to exclude PRs and unsuccessful jobs.
github() {
    if [[ -n ${SUDO_USER:-} && $SUDO_USER != root ]]; then
        sudo -H -u "$SUDO_USER" -- gh api "$@"
    else
        gh api "$@"
    fi
}

# Stage beside the running file so the rename is atomic, even on a separate /usr.
self_update() {
    local target candidate cleanup_candidate
    target=$(readlink -f -- "$0")
    candidate=$(mktemp "${target}.XXXXXXXX")
    printf -v cleanup_candidate 'rm -f -- %q' "$candidate"
    trap "$cleanup_candidate" EXIT
    github "repos/$repository/contents/scripts/syndicator.sh?ref=$branch" \
        -H 'Accept: application/vnd.github.raw+json' |
        sed -e "s|^repository=.*|repository=$repository|" \
            -e "s|^branch=.*|branch=$branch|" > "$candidate"
    [[ $(head -n 1 "$candidate") == '#!/usr/bin/env bash' ]] &&
        grep -Fxq "repository=$repository" "$candidate" &&
        grep -Fxq "branch=$branch" "$candidate" &&
        bash -n "$candidate" || fail 'Invalid installer download.'
    if cmp -s "$candidate" "$target"; then
        rm -f -- "$candidate"
        trap - EXIT
        return
    fi
    chmod 0755 "$candidate"
    mv -Tf "$candidate" "$target"
    trap - EXIT
    echo "Updated installer: $target"
    if [[ $1 == update ]]; then
        # Re-enter once with the original arguments and reacquire the deployment lock.
        export SYNDICATOR_REFRESHED=1
        exec bash "$target" "$@" 9>&-
    fi
}

setup() {
    [[ $# == 1 && $1 =~ ^https://[a-zA-Z0-9.-]+(:[0-9]+)?$ ]] || fail "Expected HTTPS origin, e.g. https://reader.example.org"
    [[ ! -e $etc/environment && ! -e $base/current ]] || fail 'Already configured. Use update, or edit /etc/syndicator/environment and restart.'
    [[ ! -e /etc/systemd/system/$unit ]] || fail "Refusing to overwrite an existing $unit."
    if ! id syndicator >/dev/null 2>&1; then
        useradd --system --user-group --home-dir "$data" --no-create-home --shell /usr/sbin/nologin syndicator
    fi
    install -d -m 0755 "$base/releases"
    install -d -m 0700 "$etc" "$backups"
    install -d -m 0750 -o syndicator -g syndicator "$data"
    cat > "$etc/environment" <<CONFIG
Authentication__PublicOrigin=$1
Authentication__KeyDirectory=$data/keys
# Configure Google or Microsoft and Authentication__SetupCode before sign-in.
FeedSync__Enabled=true
CONFIG
    chmod 0600 "$etc/environment"
    cat > "/etc/systemd/system/$unit" <<UNIT
[Unit]
Description=Syndicator reader and feed worker
After=network-online.target
Wants=network-online.target

[Service]
User=syndicator
Group=syndicator
WorkingDirectory=$base/current
ExecStart=$base/current/$app
Environment=ASPNETCORE_ENVIRONMENT=Production
Environment=ASPNETCORE_URLS=$url
Environment="ConnectionStrings__Sqlite=Data Source=$data/syndicator.db"
EnvironmentFile=$etc/environment
Restart=on-failure
RestartSec=5
UMask=0077
NoNewPrivileges=true
PrivateTmp=true
ProtectHome=true
ProtectSystem=strict
ReadWritePaths=$data

[Install]
WantedBy=multi-user.target
UNIT
    systemctl daemon-reload
}

select_snapshot() {
    local run metadata artifact
    run=$(github "repos/$repository/actions/workflows/ci-cd.yml/runs?branch=$branch&event=push&status=success&per_page=1" --jq '.workflow_runs[0].id // empty')
    [[ $run =~ ^[0-9]+$ ]] || fail "No successful $branch push found in $repository."
    metadata=$(github "repos/$repository/actions/runs/$run/artifacts?name=$package" \
        --jq '.artifacts[] | select(.name == "syndicator-linux-x64" and .expired == false) | [.id, .digest] | @tsv')
    read -r artifact digest <<< "$metadata"
    [[ $artifact =~ ^[0-9]+$ && $digest =~ ^sha256:[0-9a-f]{64}$ ]] || fail "Run $run has no usable artifact. Re-run CD on $branch."
    release="$base/releases/$run-$artifact"
    download=("repos/$repository/actions/artifacts/$artifact/zip")
    echo "Selected $repository ($branch) run $run, artifact $artifact."
}

select_nightly() {
    local metadata tag asset
    metadata=$(github "repos/$repository/releases?per_page=100" --paginate --jq '
        .[] | select(.prerelease and (.draft | not) and (.tag_name | test("^nightly-[0-9a-f]{40}$")))
        | (.assets | map(select(.name == "syndicator-linux-x64.tar.gz" and .state == "uploaded")) | first) as $asset
        | [.tag_name, $asset.id, $asset.digest] | @tsv' | sed -n '1p')
    read -r tag asset digest <<< "$metadata"
    [[ $asset =~ ^[0-9]+$ && $digest =~ ^sha256:[0-9a-f]{64}$ ]] || fail "No usable nightly release in $repository."
    release="$base/releases/nightly-$asset"
    download=("repos/$repository/releases/assets/$asset" -H 'Accept: application/octet-stream')
    echo "Selected $repository $tag, asset $asset."
}

fetch_release() {
    local digest
    local -a download
    if [[ $channel == nightly ]]; then select_nightly; else select_snapshot; fi
    if [[ -n $previous && ! -s $data/syndicator.db ]]; then
        fail 'Existing installation has no SQLite file. Check the data mount or restore a backup first.'
    fi
    if [[ $previous == "$release" || $previous == "$release".* ]]; then
        if ! healthy; then systemctl restart "$unit"; wait_ready; fi
        echo 'Already running this release.'
        exit 0
    fi
    # Switching back to a channel can select a retained build. Stage a fresh,
    # verified copy without overwriting the directory referenced by old backups.
    if [[ -e $release ]]; then release+=.${tmp##*.}; fi
    echo "Downloading $channel package..."
    github "${download[@]}" | dd of="$tmp/archive" bs=1M status=progress
    echo 'Verifying SHA-256 checksum...'
    echo "${digest#sha256:}  $tmp/archive" | sha256sum --check --status || fail 'Artifact checksum mismatch.'
    echo "Extracting package to stage $release..."
    mkdir "$tmp/app"
    if [[ $channel == snapshot ]]; then
        unzip -p "$tmp/archive" "$package.tar.gz" | tar --no-same-owner -xzf - -C "$tmp/app"
    else
        tar --no-same-owner -xzf "$tmp/archive" -C "$tmp/app"
    fi
    [[ -x $tmp/app/$app && -s $tmp/app/wwwroot/index.html ]] || fail 'Incomplete release.'
    chmod 0755 "$tmp/app"
    mv -T "$tmp/app" "$release"
    staged=1
}

healthy() {
    systemctl is-active --quiet "$unit" && [[ $(curl -fs --max-time 2 "$url/healthz") == ready ]]
}

wait_ready() {
    local i
    for ((i=0; i<30; i++)); do
        if (( i % 5 == 0 )); then
            echo "Waiting for $url/healthz (check $((i+1))/30)..."
        fi
        if healthy; then return 0; fi
        sleep 1
    done
    fail 'Service did not become ready. Inspect journalctl -u syndicator.'
}

activate() {
    ln -s "$1" "$tmp/link"
    mv -Tf "$tmp/link" "$base/current"
}

# Restore both sides of a failed upgrade. Never start old code against a migrated DB.
cleanup() {
    local result=$?
    trap - EXIT INT TERM
    if (( result != 0 && stopped )); then
        if (( migrating )); then
            echo "Deployment failed. Restoring $snapshot ..." >&2
            systemctl stop "$unit"
            rm -f -- "$data/syndicator.db"{,-wal,-shm,-journal}
            cp -a "$snapshot/state/." "$data/"
            if [[ -n $previous ]]; then activate "$previous"; else rm -f "$base/current"; fi
        fi
        if (( running )); then
            # Rapid deployments or a crash-looping upgrade can exhaust the start limit.
            # Give the restored service a fresh start budget without changing its policy.
            systemctl reset-failed "$unit"
            systemctl start "$unit"
        fi
    fi
    if (( result != 0 && staged )); then
        rm -rf -- "$release"
    fi
    rm -rf -- "$tmp"
    exit "$result"
}

channel=snapshot
case ${1:-} in
    -h|--help|'') usage; exit 0 ;;
    status) readlink "$base/current" || true; exec systemctl status "$unit" ;;
    logs) exec journalctl -u "$unit" -n 100 --no-pager ;;
    setup)
        (( $# == 2 || $# == 3 )) || fail 'Expected HTTPS_ORIGIN [snapshot|nightly].'
        channel=${3-snapshot} ;;
    update)
        (( $# <= 2 )) || fail 'Expected [snapshot|nightly].'
        channel=${2-snapshot} ;;
    self-update|backup|restart) ;;
    *) usage; exit 2 ;;
esac
case $channel in
    snapshot|nightly) ;;
    *) fail 'Expected snapshot or nightly.' ;;
esac
(( EUID == 0 )) || fail 'Run with sudo.'
[[ $(uname -sm) == 'Linux x86_64' ]] || fail 'Requires Linux x86-64 (glibc).'
exec 9>/run/syndicator-deploy.lock
flock -n 9 || fail 'Another maintenance operation is in progress.'
if [[ $1 == self-update ]]; then self_update "$@"; exit 0; fi
if [[ $1 == update && ${SYNDICATOR_REFRESHED:-} != 1 ]]; then self_update "$@"; fi
if [[ $1 == restart ]]; then systemctl restart "$unit"; wait_ready; exit 0; fi
if [[ $1 != backup ]]; then
    for tool in gh dd curl runuser tar unzip sha256sum; do command -v "$tool" >/dev/null || fail "Install $tool first."; done
fi
if [[ $1 == setup ]]; then setup "$2"; fi
[[ -f $etc/environment && -d $data ]] || fail 'Run setup first.'
tmp=$(mktemp -d "$base/.deploy.XXXXXXXX")
previous=$(readlink "$base/current" || true)
if [[ $1 == update && $# == 1 && $previous == "$base/releases/nightly-"* ]]; then channel=nightly; fi
release=''
running=0 stopped=0 migrating=0 staged=0
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM
if [[ $1 != backup ]]; then fetch_release; fi
if systemctl is-active --quiet "$unit"; then running=1; fi
echo "Stopping $unit..."
systemctl stop "$unit"
stopped=1
snapshot=$(mktemp -d "$backups/$(date -u +%Y%m%dT%H%M%SZ)-XXXXXXXX")
# Capture WAL and journal files too; no process writes during this snapshot.
echo "Backing up $data..."
cp -a "$data" "$snapshot/state"
printf '%s\n' "$previous" > "$snapshot/release"
echo "Backup: $snapshot"
if [[ $1 == backup ]]; then
    if (( running )); then systemctl start "$unit"; fi
    exit 0
fi
echo "Applying SQLite migrations..."
migrating=1
(
    cd "$release"
    runuser -u syndicator -- env -i HOME="$data" "ConnectionStrings__Sqlite=Data Source=$data/syndicator.db" "./$app" --migrate
)
echo "Activating $release and starting $unit..."
activate "$release"
systemctl start "$unit"
wait_ready
echo "Enabling $unit at boot..."
systemctl enable "$unit"
echo "Ready: $release on $url"
