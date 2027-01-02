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
state=/var/lib/syndicator-deploy
poll_file=/run/syndicator-next-poll
scheduled=0
automatic=0
retry=0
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
  syndicator.sh auto-update enable [60s|5m|10m|15m|30m|45m|60m]
  syndicator.sh auto-update disable|status|check|retry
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
    if (( automatic )); then
        GH_TOKEN=$(<"$etc/github-token") GH_PROMPT_DISABLED=1 gh api "$@"
    elif [[ -n ${SUDO_USER:-} && $SUDO_USER != root ]]; then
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

# Only the updater reads this credential. Never export it to migrations or the app.
check_token() {
    [[ -s $etc/github-token && $(stat -c %u:%a "$etc/github-token") == 0:600 ]] ||
        fail "Expected root-owned $etc/github-token with mode 0600."
}

snapshot_interval() {
    interval=60s
    if [[ -f $etc/snapshot-interval ]]; then interval=$(<"$etc/snapshot-interval"); fi
    if (( $# )); then interval=$1; fi
    case $interval in
        60s) delay=60 ;;
        5m|10m|15m|30m|45m|60m) delay=$(( ${interval%m} * 60 )) ;;
        *) fail 'Expected snapshot interval: 60s, 5m, 10m, 15m, 30m, 45m or 60m.' ;;
    esac
}

# UTC epoch seconds. Anchor the day to the workflow's 03:17 start, not
# midnight: a late release can still arrive early the following morning.
nightly_schedule() {
    local elapsed start=$((3 * 3600 + 17 * 60))
    cycle=$(( (now - start) / 86400 * 86400 + start ))
    elapsed=$((now - cycle))
    window_end=$((cycle + 86400 + 300))
    if (( elapsed < 300 )); then             # Before 03:22, catch-up only
        due=$((cycle + 300))
    elif (( elapsed < 43 * 60 )); then      # Until 04:00
        due=$((now + 120))
    elif (( elapsed < 163 * 60 )); then     # Until 06:00
        due=$((now + 900))
    else
        due=$((now + 21600))
        if (( due > window_end )); then due=$window_end; fi
    fi
}

# /run resets on boot. Bind the deadline to the installation so a manual
# channel switch gets an immediate check. Reserve a retry even on API errors.
schedule_poll() {
    local active= deadline=
    now=$(date -u +%s)
    if [[ -s $poll_file ]]; then
        read -r active deadline < "$poll_file" || deadline=
        if [[ $active == "$previous" && $deadline =~ ^[1-9][0-9]{0,10}$ ]] &&
            (( now < deadline && deadline <= now + 86400 + 300 )); then exit 0; fi
    fi
    if [[ $channel == nightly ]]; then
        nightly_schedule
    else
        snapshot_interval
        due=$((now + delay))
    fi
    printf '%s %s\n' "$previous" "$due" > "$poll_file"
}

auto_update() {
    local timer=syndicator-update.timer units=/etc/systemd/system
    case $1 in
        enable)
            [[ -L $base/current && -f $etc/environment ]] || fail 'Run setup first.'
            [[ $(readlink -f "$0") == /usr/local/sbin/syndicator && -x $0 ]] ||
                fail 'Install this executable at /usr/local/sbin/syndicator first.'
            check_token
            snapshot_interval "${@:2}"
            if (( $# == 2 )); then printf '%s\n' "$interval" > "$etc/snapshot-interval"; fi
            rm -f "$poll_file"
            cat > "$units/syndicator-update.service" <<UNIT
[Unit]
Description=Check for a tested Syndicator release
After=network-online.target

[Service]
Type=oneshot
ExecStart=/usr/local/sbin/syndicator auto-update tick
UMask=0077
UNIT
            cat > "$units/$timer" <<UNIT
[Unit]
Description=Check for Syndicator updates every minute

[Timer]
OnActiveSec=60s
OnUnitInactiveSec=60s
AccuracySec=1s

[Install]
WantedBy=timers.target
UNIT
            systemctl daemon-reload
            systemctl enable --now "$timer" ;;
        disable) systemctl disable --now "$timer" ;;
        status)
            systemctl is-enabled "$timer" || true
            systemctl list-timers --all "$timer"
            snapshot_interval
            echo "Snapshot interval: $interval"
            echo "Current: $(readlink "$base/current")"
            if [[ -f $state/failed ]]; then echo "Suppressed: $(cat "$state/failed")"; fi
            ;;
        *) fail 'Expected enable, disable, status, check or retry.' ;;
    esac
}

# Ask for the newest push, NOT the newest success. If a later merge is still
# building (or failed), leave the working installation alone. Include reruns.
latest_push() {
    github "repos/$repository/actions/workflows/ci-cd.yml/runs?branch=$branch&event=push&exclude_pull_requests=true&per_page=1" \
        --jq '.workflow_runs[0] | [.id, .run_attempt, .head_sha, (.conclusion // "pending")] | @tsv' "$@"
}

poll_push() {
    local cached= active= validator= response result=0
    local -a headers=(-i)
    if (( !retry )) && [[ -f $state/current ]]; then
        { read -r cached; read -r active; read -r validator; } < "$state/current" || validator=
        if [[ $active == "$previous" && -n $validator ]]; then
            headers+=(-H "If-None-Match: $validator")
        fi
    fi
    # Some gh versions return nonzero for 304 (or try to parse the empty body).
    # Only accept an explicit HTTP 304 in response to a conditional request.
    response=$(latest_push "${headers[@]}" 2>&1) || result=$?
    if [[ ${#headers[@]} == 3 && ${response%%$'\n'*} =~ ^HTTP/[^[:space:]]+\ 304[[:space:]] ]]; then exit 0; fi
    (( result == 0 )) || fail "Workflow check failed: ${response%%$'\n'*}"
    push=${response##*$'\n'}
    etag=$(sed -n 's/^etag: \([^\r]*\)\r*$/\1/ip' <<< "$response")
    if [[ $active == "$previous" && $push == "$cached" ]]; then exit 0; fi
}

# Only cache a resolved run, never an in-progress build or a transient failure.
remember_current() {
    if [[ $channel == snapshot ]]; then
        printf '%s\n' "$push" "$1" "$etag" > "$state/current.tmp"
        mv -f "$state/current.tmp" "$state/current"
    elif (( scheduled )) && [[ $published =~ ^[0-9]+$ ]] && (( published >= cycle )); then
        due=$window_end
    fi
    if (( scheduled )); then printf '%s %s\n' "$1" "$due" > "$poll_file"; fi
}

check_space() {
    local available
    available=$(df -B1 --output=avail "$1" | tail -1)
    (( available >= $2 + 104857600 )) || fail "Not enough space on $1 for SQLite and 100 MiB headroom."
}

# Only delete automatically created snapshots and releases. Preserve every
# remaining backup's release, including manual and pre-automation backups.
prune_updates() {
    local path count=0 keep_backups=10 keep_releases=5
    if [[ -f $etc/retention ]]; then
        read -r keep_backups keep_releases < "$etc/retention"
        [[ $keep_backups =~ ^[1-9][0-9]{0,3}$ && $keep_releases =~ ^[1-9][0-9]{0,3}$ ]] || fail 'Invalid retention counts.'
    fi
    local -a snapshots=("$backups"/*/automatic)
    local i
    for ((i=0; i<${#snapshots[@]}-keep_backups; i++)); do
        rm -rf -- "${snapshots[i]%/automatic}"
    done
    local -A protected=()
    for path in "$backups"/*/release; do
        [[ -f $path ]] || continue
        path=$(cat "$path")
        if [[ -n $path ]]; then protected["$path"]=1; fi
    done
    # Marker names are the release directory basenames; timestamps are install times.
    while read -r _ path; do
        [[ $path =~ ^(nightly|[0-9]+)-[0-9]+(\.[[:alnum:]]+)?$ ]] || continue
        count=$((count+1))
        if (( count > keep_releases )) && [[ $base/releases/$path != "$release" && ! ${protected[$base/releases/$path]+yes} ]]; then
            rm -rf -- "$base/releases/$path"
            rm -f -- "$state/releases/$path"
        fi
    done < <(find "$state/releases" -type f -printf '%T@ %f\n' | sort -rn)
}

select_snapshot() {
    local run metadata artifact
    if (( automatic )); then
        local attempt conclusion
        poll_push
        read -r run attempt commit conclusion <<< "$push"
        [[ $run =~ ^[0-9]+$ && $attempt =~ ^[0-9]+$ && $commit =~ ^[0-9a-f]{40}$ ]] || fail 'No valid push found.'
        [[ $conclusion == success ]] || exit 0
    else
        run=$(github "repos/$repository/actions/workflows/ci-cd.yml/runs?branch=$branch&event=push&status=success&per_page=1" --jq '.workflow_runs[0].id // empty')
        [[ $run =~ ^[0-9]+$ ]] || fail "No successful $branch push found in $repository."
    fi
    metadata=$(github "repos/$repository/actions/runs/$run/artifacts?name=$package" \
        --jq '.artifacts[] | select(.name == "syndicator-linux-x64" and .expired == false) | [.id, .digest] | @tsv')
    read -r artifact digest <<< "$metadata"
    [[ $artifact =~ ^[0-9]+$ && $digest =~ ^sha256:[0-9a-f]{64}$ ]] || fail "Run $run has no usable artifact. Re-run CD on $branch."
    release="$base/releases/$run-$artifact"
    download=("repos/$repository/actions/artifacts/$artifact/zip")
    if (( !automatic )); then echo "Selected $repository ($branch) run $run, artifact $artifact."; fi
}

select_nightly() {
    local metadata tag asset page=1 size=100
    # Normally the first release is a nightly. Only page further if unrelated.
    if (( automatic )); then size=1; fi
    while :; do
        metadata=$(github "repos/$repository/releases?per_page=$size&page=$page" --jq '
        if length == 0 then "end" else
        .[] | select(.prerelease and (.draft | not) and (.tag_name | test("^nightly-[0-9a-f]{40}$")))
        | (.assets | map(select(.name == "syndicator-linux-x64.tar.gz" and .state == "uploaded")) | first) as $asset
        | [.tag_name, $asset.id, $asset.digest, .published_at] | @tsv end' | sed -n '1p')
        [[ $metadata != end ]] || fail "No nightly release in $repository."
        [[ -z $metadata ]] || break
        page=$((page+1))
    done
    read -r tag asset digest published <<< "$metadata"
    [[ $asset =~ ^[0-9]+$ && $digest =~ ^sha256:[0-9a-f]{64}$ ]] || fail "No usable nightly release in $repository."
    if (( scheduled )) && [[ -n $published ]]; then published=$(date -u -d "$published" +%s); fi
    release="$base/releases/nightly-$asset"
    download=("repos/$repository/releases/assets/$asset" -H 'Accept: application/octet-stream')
    if (( !automatic )); then echo "Selected $repository $tag, asset $asset."; fi
}

fetch_release() {
    local digest
    local -a download
    if [[ $channel == nightly ]]; then select_nightly; else select_snapshot; fi
    candidate=$release
    if [[ -n $previous && ! -s $data/syndicator.db ]]; then
        fail 'Existing installation has no SQLite file. Check the data mount or restore a backup first.'
    fi
    if [[ $previous == "$release" || $previous == "$release".* ]]; then
        if [[ -f $state/failed && $(<"$state/failed") == "$candidate" ]]; then rm -f "$state/failed"; fi
        if (( automatic )); then
            remember_current "$previous"
            exit 0
        fi
        if ! healthy; then systemctl restart "$unit"; wait_ready; fi
        echo 'Already running this release.'
        exit 0
    fi
    if (( automatic && !retry )) && [[ -f $state/failed && $(<"$state/failed") == "$candidate" ]]; then
        remember_current "$previous"
        exit 0
    fi
    if (( automatic )); then
        # A skipped workflow or a push not yet indexed by Actions may leave an
        # older successful run first in the list. Don't keep downloading it.
        if [[ $channel == snapshot ]]; then
            local head
            head=$(github "repos/$repository/git/ref/heads/$branch" --jq '.object.sha')
            [[ $commit == "$head" ]] || exit 0
        fi
        healthy || exit 0
    fi
    tmp=$(mktemp -d "$base/.deploy.XXXXXXXX")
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
    if [[ -n $tmp ]]; then rm -rf -- "$tmp"; fi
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
    auto-update)
        [[ $# == 2 || ( $# == 3 && $2 == enable ) ]] || fail 'Expected enable, disable, status, check or retry.'
        if [[ $2 == tick || $2 == check || $2 == retry ]]; then automatic=1; fi
        if [[ $2 == tick ]]; then scheduled=1; fi
        if [[ $2 == retry ]]; then retry=1; fi ;;
    self-update|backup|restart) ;;
    *) usage; exit 2 ;;
esac
case $channel in
    snapshot|nightly) ;;
    *) fail 'Expected snapshot or nightly.' ;;
esac
(( EUID == 0 )) || fail 'Run with sudo.'
[[ $(uname -sm) == 'Linux x86_64' ]] || fail 'Requires Linux x86-64 (glibc).'
if [[ $1 == auto-update && $automatic == 0 ]]; then auto_update "${@:2}"; exit 0; fi
exec 9>/run/syndicator-deploy.lock
if ! flock -n 9; then
    if (( automatic && !retry )); then exit 0; fi
    fail 'Another maintenance operation is in progress.'
fi
if [[ $1 == self-update ]]; then self_update "$@"; exit 0; fi
if [[ $1 == update && ${SYNDICATOR_REFRESHED:-} != 1 ]]; then self_update "$@"; fi
if [[ $1 == restart ]]; then systemctl restart "$unit"; wait_ready; exit 0; fi
if [[ $1 != backup ]]; then
    for tool in gh dd curl runuser tar unzip sha256sum; do command -v "$tool" >/dev/null || fail "Install $tool first."; done
fi
if [[ $1 == setup ]]; then setup "$2"; fi
[[ -f $etc/environment && -d $data ]] || fail 'Run setup first.'
previous=$(readlink "$base/current" || true)
if (( automatic )); then
    systemctl is-active --quiet "$unit" || exit 0
    [[ -d $previous ]] || fail 'No active installation.'
    check_token
    if [[ ! -d $state/releases ]]; then install -d -m 0700 "$state" "$state/releases"; fi
fi
tmp=
if [[ ( $automatic == 1 || ( $1 == update && $# == 1 ) ) && $previous == "$base/releases/nightly-"* ]]; then channel=nightly; fi
if (( scheduled )); then schedule_poll; fi
release=''
running=0 stopped=0 migrating=0 staged=0
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM
if [[ $1 != backup ]]; then fetch_release; fi
if (( automatic )); then
    needed=$(du -sB1 "$data" | cut -f1)
    check_space "$backups" "$needed"
    if [[ $(stat -c %d "$data") == "$(stat -c %d "$backups")" ]]; then needed=$((needed*2)); fi
    check_space "$data" "$needed"
    # A merge during download must not take the service down for a stale build.
    if [[ $channel == snapshot ]]; then
        latest=$(latest_push)
        head=$(github "repos/$repository/git/ref/heads/$branch" --jq '.object.sha')
        if [[ $push != "$latest" || $commit != "$head" ]]; then
            echo 'Newer push detected; deferring deployment.'
            rm -rf -- "$release"
            exit 0
        fi
    fi
    if ! healthy; then rm -rf -- "$release"; exit 0; fi
    running=1
elif systemctl is-active --quiet "$unit"; then
    running=1
fi
echo "Stopping $unit..."
systemctl stop "$unit"
stopped=1
snapshot=$(mktemp -d "$backups/$(date -u +%Y%m%dT%H%M%S.%NZ)-XXXXXXXX")
# Capture WAL and journal files too; no process writes during this snapshot.
echo "Backing up $data..."
cp -a "$data" "$snapshot/state"
printf '%s\n' "$previous" > "$snapshot/release"
echo "Backup: $snapshot"
if [[ $1 == backup ]]; then
    if (( running )); then systemctl start "$unit"; fi
    exit 0
fi
if (( automatic )); then
    # Suppress only attempts that reach migration. Download and backup errors can retry.
    printf '%s\n' "$candidate" > "$state/failed"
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
if (( automatic )); then
    # A bookkeeping error must never roll back a healthy deployment.
    stopped=0 staged=0
    rm -f "$state/failed"
    touch "$snapshot/automatic" "$state/releases/${release##*/}"
    remember_current "$release"
    prune_updates
else
    if [[ -f $state/failed && $(<"$state/failed") == "$candidate" ]]; then rm -f "$state/failed"; fi
    echo "Enabling $unit at boot..."
    systemctl enable "$unit"
fi
echo "Ready: $release on $url"
