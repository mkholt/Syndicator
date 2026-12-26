# Deploy Syndicator with systemd

This is a **pull deployment** for one always-on Linux x86-64 host. Merging into `main` (or `master`) builds the release automatically. The server only changes when an administrator runs `setup` or `update`. GitHub does not need access to your host, database or OIDC credentials.

## What GitHub builds

[CI and CD](../.github/workflows/ci-cd.yml) checks pushes and pull requests. It runs the build, tests, lint, generated-model comparison and dependency audit. It packages the tested Vite client, API, worker, .NET runtime and EF migrations together and smoke-tests the package. On a disposable GitHub runner it also tests installation, upgrade and rollback with a local stand-in for the GitHub download API.

Only a successful push to **`main` or `master`** (including a merged pull request) delivers the two Actions artifacts:

- **`syndicator.sh`** — standalone maintenance script, also [available in the repository](../scripts/syndicator.sh).
- **`syndicator-linux-x64`** — application archive downloaded by the script. No source checkout, Node, .NET SDK or EF command-line tool is required on the host.

Protect your delivery branch and review changes before merging: this is the code and installer you will trust. The standalone script defaults to `mkholt/Syndicator` on `main`. Actions embeds the repository and branch that built each downloadable installer, including for forks. Check them with `bash syndicator.sh --help`. The installer selects the newest successful push of `ci-cd.yml` on that branch, not a PR or a failed or in-progress run. It verifies the downloaded ZIP against the SHA-256 digest returned by GitHub before stopping the service. Artifacts follow the repository retention policy. If expired, re-run the workflow on the latest push on the same branch. The installer will not silently select a different release.

## First installation

1. Use a glibc-based Linux x86-64 server with systemd, Bash, sudo, standard GNU utilities, `useradd`, `runuser`, `flock`, `curl`, `tar`, `gzip`, `unzip`, `sha256sum`, GitHub CLI (`gh`) and .NET native dependencies (notably ICU, OpenSSL and zlib). For example on Ubuntu 24.04:

   ```bash
   sudo apt-get update
   sudo apt-get install -y ca-certificates curl gh gzip tar unzip util-linux passwd libicu74 libssl3t64 zlib1g
   ```

2. The administrator's GitHub CLI must already have read access to Actions artifacts for the repository on GitHub.com. Verify with `gh api repos/mkholt/Syndicator/actions/workflows/ci-cd.yml`. Run the installer through `sudo` as that user; it runs `gh` as the invoking administrator. The `syndicator` service account needs no GitHub credentials.
3. Choose a stable public HTTPS origin and register [one or more OIDC providers](authentication.md). No credentials are passed to the installer.
4. Download **`syndicator.sh`** from the successful run under **Actions → Syndicator CI and CD → Artifacts**. Review it, then run from the download directory:

   ```bash
   sudo install -m 0755 syndicator.sh /usr/local/sbin/syndicator
   sudo /usr/local/sbin/syndicator setup https://reader.example.org
   curl -fsS http://127.0.0.1:5080/healthz
   ```

   `setup` creates the service account, configuration and systemd unit, installs the latest build, creates and migrates SQLite, checks readiness and enables startup at boot. If the download fails after setup has written the configuration, correct the issue and run `update` instead of repeating setup.
5. Run `sudoedit /etc/syndicator/environment` and add the [provider settings and random setup code](authentication.md). Leave `Authentication__PublicOrigin` and `Authentication__KeyDirectory` in place. Run `sudo /usr/local/sbin/syndicator restart`. Without providers the service is ready but sign-in is disabled. Protect the key directory and backups like credentials; key files are not encrypted at rest by the installer.
6. Terminate HTTPS on a reverse proxy on the same host. Proxy **all** paths at the site root to `127.0.0.1:5080`; the API serves the client, its deep links, and `/api/auth/*`. Do not expose the HTTP listener directly. Example Caddy site:

   ```caddyfile
   reader.example.org {
       reverse_proxy 127.0.0.1:5080
   }
   ```

7. Sign in with the setup code, confirm **Settings → Manage access** is available, then remove `Authentication__SetupCode` and restart.

## Update and maintain

```bash
sudo /usr/local/sbin/syndicator update    # pull latest successful build on this installer’s branch
sudo /usr/local/sbin/syndicator status    # active release and systemd status
sudo /usr/local/sbin/syndicator logs      # recent journal entries
sudo /usr/local/sbin/syndicator backup    # consistent snapshot; briefly stops a running service
sudo /usr/local/sbin/syndicator restart   # after editing /etc/syndicator/environment
```

`update` preserves host configuration. An already-current, healthy install is a no-op. For a new release, allow a short outage: the script stops the service, snapshots the data directory including any SQLite sidecar files, then runs the **new** executable with `--migrate` as the service account. That command applies only pending EF migrations and exits without starting the API or worker. The installer switches `/opt/syndicator/current`, starts the new service and probes `/healthz`. On migration or startup failure it restores the SQLite files and previous release, and restarts the old service if previously running. Keep traffic off the instance during updates; rollback discards writes since the snapshot. Inspect the journal after any failure.

| Path | Purpose |
| --- | --- |
| `/etc/syndicator/environment` | Root-only OIDC settings and `FeedSync__Enabled`. Keep the database path and listener fixed in the unit, not here. |
| `/etc/systemd/system/syndicator.service` | Unit running the API and background worker as `syndicator`. |
| `/var/lib/syndicator/syndicator.db` | Persistent SQLite database, outside releases. |
| `/var/backups/syndicator/` | Root-only snapshots with `state/` and the previous release path in `release`. |
| `/opt/syndicator/releases/` | Installed application versions, keyed by workflow run ID and artifact ID. |

Keep off-host backups. Snapshots and old releases are retained; monitor disk space and prune only versions you no longer need. Do not remove the target of `current`. A power loss cannot run the script's rollback handler. For manual recovery, stop `syndicator.service`, preserve the damaged data directory separately, restore a matching snapshot's `state/` as `/var/lib/syndicator` with its ownership, point `current` at the release recorded in that snapshot, then start the unit and verify `/healthz`. An empty `release` denotes the pre-install snapshot.

The installer does not replace itself. To refresh it, review the new standalone artifact and repeat the `sudo install` command. No automatic polling or remote shell access is required.
