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
  syndicator.sh setup TENANT_ID API_CLIENT_ID SPA_CLIENT_ID
  syndicator.sh update     Install the latest successful build
  syndicator.sh backup     Stop briefly and snapshot the SQLite directory
  syndicator.sh status     Show the active release and service status
  syndicator.sh restart    Reload settings and restart the service
  syndicator.sh logs       Show recent journal entries
Setup and update require GitHub CLI access to the trusted repository's Actions artifacts.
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

setup() {
    [[ $# == 3 ]] || fail 'Expected three registration IDs (see --help).'
    for id in "$@"; do
        [[ $id =~ ^[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}$ ]] || fail 'Expected a GUID for each registration ID.'
    done
    [[ ! -e $etc/environment && ! -e $base/current ]] || fail 'Already configured. Use update, or edit /etc/syndicator/environment and restart.'
    [[ ! -e /etc/systemd/system/$unit ]] || fail "Refusing to overwrite an existing $unit."
    if ! id syndicator >/dev/null 2>&1; then
        useradd --system --user-group --home-dir "$data" --no-create-home --shell /usr/sbin/nologin syndicator
    fi
    install -d -m 0755 "$base/releases"
    install -d -m 0700 "$etc" "$backups"
    install -d -m 0750 -o syndicator -g syndicator "$data"
    cat > "$etc/environment" <<CONFIG
AzureAd__TenantId=$1
AzureAd__ClientId=$2
Spa__ClientId=$3
FeedSync__Enabled=true
CONFIG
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

fetch_release() {
    local run metadata artifact digest
    run=$(github "repos/$repository/actions/workflows/ci-cd.yml/runs?branch=$branch&event=push&status=success&per_page=1" --jq '.workflow_runs[0].id // empty')
    [[ $run =~ ^[0-9]+$ ]] || fail "No successful $branch push found in $repository."
    metadata=$(github "repos/$repository/actions/runs/$run/artifacts?name=$package" \
        --jq '.artifacts[] | select(.name == "syndicator-linux-x64" and .expired == false) | [.id, .digest] | @tsv')
    read -r artifact digest <<< "$metadata"
    [[ $artifact =~ ^[0-9]+$ && $digest =~ ^sha256:[0-9a-f]{64}$ ]] || fail "Run $run has no usable artifact. Re-run CD on $branch."
    release="$base/releases/$run-$artifact"
    echo "Selected $repository ($branch) run $run, artifact $artifact."
    if [[ -n $previous && ! -s $data/syndicator.db ]]; then
        fail 'Existing installation has no SQLite file. Check the data mount or restore a backup first.'
    fi
    if [[ $previous == "$release" ]]; then
        if ! healthy; then systemctl restart "$unit"; wait_ready; fi
        echo 'Already running this release.'
        exit 0
    fi
    [[ ! -e $release ]] || fail "Release directory already exists: $release. Inspect before retrying."
    github "repos/$repository/actions/artifacts/$artifact/zip" > "$tmp/artifact.zip"
    echo "${digest#sha256:}  $tmp/artifact.zip" | sha256sum --check --status || fail 'Artifact checksum mismatch.'
    mkdir "$tmp/app"
    unzip -p "$tmp/artifact.zip" "$package.tar.gz" | tar --no-same-owner -xzf - -C "$tmp/app"
    [[ -x $tmp/app/$app && -s $tmp/app/wwwroot/index.html && -s $tmp/app/wwwroot/redirect.html ]] || fail 'Incomplete release.'
    chmod 0755 "$tmp/app"
    mv "$tmp/app" "$release"
    staged=1
}

healthy() {
    systemctl is-active --quiet "$unit" && [[ $(curl -fs --max-time 2 "$url/healthz") == ready ]]
}

wait_ready() {
    for ((i=0; i<30; i++)); do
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
        if (( running )); then systemctl start "$unit"; fi
    fi
    if (( result != 0 && staged )); then
        rm -rf -- "$release"
    fi
    rm -rf -- "$tmp"
    exit "$result"
}

case ${1:-} in
    -h|--help|'') usage; exit 0 ;;
    status) readlink "$base/current" || true; exec systemctl status "$unit" ;;
    logs) exec journalctl -u "$unit" -n 100 --no-pager ;;
    setup|update|backup|restart) ;;
    *) usage; exit 2 ;;
esac
(( EUID == 0 )) || fail 'Run with sudo.'
[[ $(uname -sm) == 'Linux x86_64' ]] || fail 'Requires Linux x86-64 (glibc).'
exec 9>/run/syndicator-deploy.lock
flock -n 9 || fail 'Another maintenance operation is in progress.'
if [[ $1 == restart ]]; then systemctl restart "$unit"; wait_ready; exit 0; fi
if [[ $1 != backup ]]; then
    for tool in gh curl runuser tar unzip sha256sum; do command -v "$tool" >/dev/null || fail "Install $tool first."; done
fi
if [[ $1 == setup ]]; then setup "${@:2}"; fi
[[ -f $etc/environment && -d $data ]] || fail 'Run setup first.'
tmp=$(mktemp -d "$base/.deploy.XXXXXXXX")
previous=$(readlink "$base/current" || true)
release=''
running=0 stopped=0 migrating=0 staged=0
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM
if [[ $1 != backup ]]; then fetch_release; fi
if systemctl is-active --quiet "$unit"; then running=1; fi
systemctl stop "$unit"
stopped=1
snapshot=$(mktemp -d "$backups/$(date -u +%Y%m%dT%H%M%SZ)-XXXXXXXX")
# Capture WAL and journal files too; no process writes during this snapshot.
cp -a "$data" "$snapshot/state"
printf '%s\n' "$previous" > "$snapshot/release"
echo "Backup: $snapshot"
if [[ $1 == backup ]]; then
    if (( running )); then systemctl start "$unit"; fi
    exit 0
fi
migrating=1
(
    cd "$release"
    runuser -u syndicator -- env -i HOME="$data" "ConnectionStrings__Sqlite=Data Source=$data/syndicator.db" "./$app" --migrate
)
activate "$release"
systemctl start "$unit"
wait_ready
systemctl enable "$unit"
echo "Ready: $release on $url"
