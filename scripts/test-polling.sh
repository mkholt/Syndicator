#!/usr/bin/env bash
# Exercise the standalone installer's scheduling functions without root or systemd.
set -euo pipefail
cd "$(dirname "$0")/.."
source <(sed '/^channel=snapshot$/,$d' scripts/syndicator.sh)
etc=$(mktemp -d)
trap 'rm -rf "$etc"' EXIT
poll_file=$etc/next
scheduled=1
previous=/opt/syndicator/releases/nightly-456
channel=nightly
published=0
# Only the scheduler's clock is simulated.
date() { command date -u -d "$clock" +%s; }
tick() {
    clock="2025-01-$1 UTC"
    ( schedule_poll; remember_current "$previous"; echo polled ) > "$etc/result"
    [[ $(cat "$etc/result") == "$2" ]] || fail "Unexpected polling at $clock"
}
# Catch up before the build, then back off on a day without a release.
tick '01 03:19' polled
tick '01 03:21' ''
tick '01 03:22' polled
tick '01 03:23' ''
tick '01 03:24' polled
tick '01 04:00' polled
tick '01 04:14' ''
tick '01 04:15' polled
tick '01 06:00' polled
tick '01 11:59' ''
tick '01 12:00' polled
tick '02 01:00' polled
tick '02 03:21' ''
published=$(command date -u -d '2025-01-02 03:21' +%s)
tick '02 03:22' polled
tick '02 03:24' ''
tick '03 03:21' ''
tick '03 03:22' polled
tick '03 03:24' polled

channel=snapshot
previous=/opt/syndicator/releases/1-123
state=$etc push=fixture etag=fixture
snapshot_interval
[[ $delay == 60 ]]
for minutes in 5 10 15 30 45 60; do
    snapshot_interval "${minutes}m"
    [[ $delay == $((minutes * 60)) ]]
done
if (snapshot_interval 0m 2>/dev/null); then exit 1; fi
echo 10m > "$etc/snapshot-interval"
tick '03 03:25' polled
tick '03 03:34' ''
tick '03 03:35' polled
