# Deploy Syndicator with systemd

This is a **pull deployment** for one always-on Linux x86-64 host. Merging into `main` (or `master`) builds the release automatically. By default the server only changes when an administrator runs `setup` or `update`. [Automatic updates](#optional-automatic-updates) are opt-in. GitHub does not need access to your host, database or provider credentials.

## What GitHub builds

[CI and CD](../.github/workflows/ci-cd.yml) checks pull requests and pushes to `main` or `master`. It runs the build, tests, lint, generated-model comparison and dependency audit. It packages the tested Vite client, API, worker, .NET runtime and EF migrations together and smoke-tests the package. On a disposable GitHub runner it also tests installation, upgrade and rollback with a local stand-in for the GitHub download API.

For the **snapshot** channel, a successful push to **`main` or `master`** (including a merged pull request) delivers the two Actions artifacts:

- **`syndicator.sh`** — standalone maintenance script, also [available in the repository](../scripts/syndicator.sh).
- **`syndicator-linux-x64`** — application archive downloaded by the script. No source checkout, Node, .NET SDK or EF command-line tool is required on the host.

The **nightly** channel checks the default branch daily at 03:17 UTC. If there is no published nightly or the commit differs from the last one, the workflow runs the same checks and uses `gh release create` to publish a `nightly-<commit SHA>` prerelease with `syndicator.sh` and `syndicator-linux-x64.tar.gz`. A failed build does not advance the published commit, so the next schedule retries it.

Protect your delivery branch and restrict who can publish releases: you trust both the installer and the code it installs. The source script defaults to `mkholt/Syndicator` on `main`. Actions embeds the repository and branch in installers built on `main` or `master`, including for forks. Check them with `bash syndicator.sh --help`.

- `snapshot` selects the newest successful push of `ci-cd.yml` on the installer's branch. If the artifact has expired, re-run the latest push workflow.
- `nightly` selects the repository's newest published nightly prerelease, excluding drafts and unrelated releases.

Both channels verify the download against GitHub's SHA-256 digest before stopping the service. Neither falls back to another build if the download is missing or invalid.

## First installation

1. Use a glibc-based Linux x86-64 server with systemd, Bash, sudo, standard GNU utilities, `useradd`, `runuser`, `flock`, `curl`, `tar`, `gzip`, `unzip`, `sha256sum`, GitHub CLI (`gh`) and .NET native dependencies (notably ICU, OpenSSL and zlib). For example on Ubuntu 24.04:

   ```bash
   sudo apt-get update
   sudo apt-get install -y ca-certificates curl gh gzip tar unzip util-linux passwd libicu74 libssl3t64 zlib1g
   ```

2. The administrator's GitHub CLI must already have read access to repository contents and to Actions artifacts (`snapshot`) or release assets (`nightly`) for the repository on GitHub.com. Run the installer through `sudo` as that user; it runs `gh` as the invoking administrator. The `syndicator` service account needs no GitHub credentials.
3. Choose a stable public HTTPS origin and register [Google or Microsoft](authentication.md). No credentials are passed to the installer.
4. Download **`syndicator.sh`** directly from the repository, without downloading any build artifacts:

   ```bash
   gh api 'repos/mkholt/Syndicator/contents/scripts/syndicator.sh?ref=main' \
     -H 'Accept: application/vnd.github.raw+json' > syndicator.sh
   ```

   Review the script, then run from the download directory:

   ```bash
   sudo install -m 0755 syndicator.sh /usr/local/sbin/syndicator
   sudo /usr/local/sbin/syndicator setup https://reader.example.org
   curl -fsS http://127.0.0.1:5080/healthz
   ```

   Choose the channel independently of where you downloaded the script. For nightly, append `nightly` to the setup command: `sudo /usr/local/sbin/syndicator setup https://reader.example.org nightly`. Omitting the channel defaults to `snapshot`.

   `setup` creates the service account, configuration and systemd unit, installs the latest build, creates and migrates SQLite, checks readiness and enables startup at boot. If the download fails after setup has written the configuration, correct the issue and run `update` with the desired channel instead of repeating setup.
5. Run `sudoedit /etc/syndicator/environment` and add the [provider settings and random setup code](authentication.md). Leave `Authentication__PublicOrigin` and `Authentication__KeyDirectory` in place. Run `sudo /usr/local/sbin/syndicator restart`. Without providers the service is ready but sign-in is disabled. Protect the key directory and backups like credentials; key files are not encrypted at rest by the installer.
6. Terminate HTTPS on a reverse proxy on the same host. Proxy **all** paths at the site root to `127.0.0.1:5080`; the API serves the client, its deep links, and `/api/auth/*`. Do not expose the HTTP listener directly. Example Caddy site:

   ```caddyfile
   reader.example.org {
       log_skip /api/webhooks/*
       reverse_proxy 127.0.0.1:5080
   }
   ```

   Secret webhook URLs contain write credentials. Exclude `/api/webhooks/*` from access logs on **every** proxy, CDN and monitoring service. Check error logs and tracing too. The application strips the secret before routing, but cannot redact upstream logs. Use header authentication if you cannot prevent URL logging. Never log authorization headers or key issuance responses.

   Allow long-lived streaming responses on `/api/events`. Disable proxy buffering and caching for this path and set the idle timeout above the 20-second heartbeat (for example, 60 seconds). Keep the reader and the feed worker in one API process: event subscriptions are in memory. A reconnect refreshes current data from SQLite.

7. Sign in with the setup code, confirm **Settings → Manage access** is available, then remove `Authentication__SetupCode` and restart.

## Optional automatic updates

Leave this off for manual deployments. On an existing installation, first install the reviewed, updated script at `/usr/local/sbin/syndicator` as above, **without repeating setup**. `auto-update` follows the installed channel. To deploy merges, use `snapshot` (switch once with `sudo /usr/local/sbin/syndicator update snapshot` if needed). `nightly` tracks published nightlies instead.

Before enabling, protect the delivery branch: require reviewed pull requests and passing CI, restrict direct pushes and protect workflow changes. Every push counts, not just merges. Only enable this for a repository and release publishers you trust. The timer runs the **local** installer as root; unlike manual `update`, it never downloads or executes a replacement installer. Keep the installer up to date separately. Accept a brief interruption and the rollback limitations below; if you need to drain traffic manually before upgrades, leave the timer off.

1. Create a dedicated fine-grained GitHub token scoped to the delivery repository with **Contents: read** and **Actions: read** for snapshots (only Contents for nightlies). No write permissions or inbound VPS access are needed. Store the token alone on one line, not `GH_TOKEN=...`, in a root-only file. The updater passes it only to `gh`, not to the application. Rotate it before expiry.

   ```bash
   sudo touch /etc/syndicator/github-token
   sudo chown root:root /etc/syndicator/github-token
   sudo chmod 0600 /etc/syndicator/github-token
   sudoedit /etc/syndicator/github-token
   ```

2. Run a check while the service is running (**this can deploy**), then enable the timer:

   ```bash
   sudo /usr/local/sbin/syndicator auto-update check
   sudo /usr/local/sbin/syndicator auto-update enable
   sudo /usr/local/sbin/syndicator auto-update status
   sudo journalctl -u syndicator-update.service -n 50 --no-pager
   ```

**Upgrading an existing timer:** run `auto-update enable` again after installing the new script. This replaces the old unconditional `check` service with a schedule-aware `tick`. Manual `auto-update check` and `auto-update retry` always bypass the schedule.

**Snapshot interval:** `sudo /usr/local/sbin/syndicator auto-update enable 10m` sets a ten-minute interval. Choose `60s` (initial default), `5m`, `10m`, `15m`, `30m`, `45m` or `60m`. The setting persists in `/etc/syndicator/snapshot-interval` across re-enables and channel switches. Omit the interval to keep the existing value. `auto-update status` shows the setting.

**Nightly schedule (UTC):** the pipeline starts at 03:17. Poll every two minutes from 03:22 until 04:00, then every 15 minutes until 06:00. If no new nightly appears, check every six hours for delayed builds, never skipping the next 03:22 window. Once the release published in this cycle is installed or suppressed after rollback, wait until the next 03:22. A reboot, re-enable or channel switch triggers a catch-up on the first tick, even outside the window.

The timer wakes locally every minute; a tick before the next poll deadline exits without contacting GitHub. The first scheduled check is approximately 60 seconds after enable or boot. Subsequent checks run 60 seconds after the previous check finishes. A stopped service or busy maintenance lock skips the check without contacting GitHub. Disable the timer before maintenance with `sudo /usr/local/sbin/syndicator auto-update disable`. This prevents future runs, not an in-progress deployment; wait for `syndicator-update.service` to finish before changing files. Use `enable` to resume.

### What gets deployed

- **Snapshot:** one conditional request for the newest push run during steady state. GitHub can reply with headers only (304). The local cache ties the run and attempt to the installed release; unchanged checks do not download artifacts, refresh the installer, back up SQLite or restart the service. If A and B merge close together, the updater waits for B, even if A finishes later. A pending or failed B leaves production unchanged. The updater checks the branch tip before downloading and rechecks both the workflow and tip after staging. A superseded build is discarded before downtime. A merge after that final check is handled on a later tick, never by interrupting a migration.
- **Nightly:** check release metadata, paging past unrelated releases as needed. Only download a new nightly asset. Both channels verify the digest, require a healthy running service and check free space for backup and migration before stopping.
- **Failure:** network, download and checksum errors can retry on the next scheduled poll. A migration or startup failure triggers rollback and suppresses that artifact, not future builds. Inspect `auto-update status` and the journal. After fixing the cause, use `sudo /usr/local/sbin/syndicator auto-update retry` to reconsider the latest eligible artifact without self-updating. State lives in `/var/lib/syndicator-deploy`, outside database backups. Monitor the journal for failures; no external alerts are sent.
- **Retention:** after a successful automatic upgrade, keep the newest 10 automatic upgrade backups and 5 automatic releases, plus all releases referenced by remaining backups and the active release. Manual, pre-existing and failed-upgrade backups are not pruned. To override, put two positive integers (backups then releases, each 1–9999) on one line in `/etc/syndicator/retention`, e.g. `14 7`. Keep monitoring disk usage and taking independent off-host backups.

## Update and maintain

`update` first fetches `scripts/syndicator.sh` from the configured repository branch, even for nightly installs. If it changed, the installer checks Bash syntax, preserves its repository and branch settings, atomically replaces itself and runs the new script with the original arguments. A failed download or validation stops the update before touching the service. Protect the branch: the new script runs as root and replaces local edits. If upgrading from an installer without self-update support, repeat the download and `sudo install` steps above once, without repeating `setup`.

`update` stays on the currently installed channel. To switch, run `sudo /usr/local/sbin/syndicator update nightly` or `sudo /usr/local/sbin/syndicator update snapshot`. Check the target commit before switching: a nightly may be older than the current snapshot, and the installer does not downgrade the database schema.

```bash
sudo /usr/local/sbin/syndicator self-update  # refresh only the installed script
sudo /usr/local/sbin/syndicator update    # pull latest build on the installed channel
sudo /usr/local/sbin/syndicator status    # active release and systemd status
sudo /usr/local/sbin/syndicator logs      # recent journal entries
sudo /usr/local/sbin/syndicator backup    # consistent snapshot; briefly stops a running service
sudo /usr/local/sbin/syndicator restart   # after editing /etc/syndicator/environment
```

`update` preserves host configuration. An already-current, healthy install is a no-op. For a new release, allow a short outage: the script stops the service, snapshots the data directory including any SQLite sidecar files, then runs the **new** executable with `--migrate` as the service account. That command applies only pending EF migrations and exits without starting the API or worker. The installer switches `/opt/syndicator/current`, starts the new service and probes `/healthz`. On migration or startup failure it restores the SQLite files and previous release, and restarts the old service if previously running. Keep traffic off the instance during updates; rollback discards writes since the snapshot. Inspect the journal after any failure.

| Path | Purpose |
| --- | --- |
| `/etc/syndicator/environment` | Root-only sign-in settings and `FeedSync__Enabled`. Keep the database path and listener fixed in the unit, not here. |
| `/etc/systemd/system/syndicator.service` | Unit running the API and background worker as `syndicator`. |
| `/var/lib/syndicator/syndicator.db` | Persistent SQLite database, outside releases. |
| `/var/backups/syndicator/` | Root-only snapshots with `state/` and the previous release path in `release`. |
| `/opt/syndicator/releases/` | Installed application versions, keyed by workflow run and artifact IDs or nightly release asset ID. |

Keep off-host backups. Outside the automatic retention policy above, snapshots and old releases are retained; monitor disk space and prune only versions you no longer need. Do not remove the target of `current`. A power loss cannot run the script's rollback handler. For manual recovery, stop `syndicator.service`, preserve the damaged data directory separately, restore a matching snapshot's `state/` as `/var/lib/syndicator` with its ownership, point `current` at the release recorded in that snapshot, then start the unit and verify `/healthz`. An empty `release` denotes the pre-install snapshot.
