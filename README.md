# Syndicator

A small, per-user RSS/Atom reader. The ASP.NET Core API hosts the feed refresh worker. React/Vite builds a separate browser client. Data lives in a **SQLite** file on the API host. No database server is required.

## Deploy on Linux

Merges to `main` or `master` automatically build and test a self-contained Linux x86-64 release. Download **`syndicator.sh`** from the successful GitHub Actions run, use `setup` once, then `update` to pull subsequent releases. The script backs up SQLite, applies migrations and checks the systemd service. See the [deployment guide](docs/systemd.md) and [standalone script](scripts/syndicator.sh).

## Build and verify

Use Bash (Linux, macOS or WSL), Git, .NET SDK **10.0.401** (`global.json`), Node **26.13.1** (`syndicator-frontend/.nvmrc`) and Yarn Classic **1.22.22**. With that Node version installed, use `npm install --global yarn@1.22.22` if Yarn is missing or enable your existing Corepack shim. Use Yarn only in the frontend. Package restores need registry access, not cloud credentials.

From the repository root:

```bash
./scripts/build.sh            # restore/build .NET projects, frozen Yarn install, tsc and Vite
./scripts/check.sh            # includes build, xUnit, ESLint, Vitest and model comparison
(cd syndicator-frontend && yarn audit)
git status --short            # empty after a clean checkout
```

CI runs these checks and tests the deployment on a disposable runner. After the checks, Linux x86-64 contributors can reproduce packaging and the application smoke test with `./scripts/package.sh && ./scripts/test-deployment.sh`. The systemd installation test is for disposable GitHub runners only. The SQLite test uses a real in-memory relational database, migrations, two owners, the background worker and a local RSS fixture. No tenant, external feeds, global EF CLI or TypeGen installation is needed. The Visual Studio solution retains the JavaScript `.esproj`; building the full `.sln` is **not supported on Linux**. Use the scripts or these commands:

```bash
dotnet restore Syndicator.Tests -warnaserror
dotnet build Syndicator.Tests --no-restore  # builds the API and all references
dotnet test Syndicator.Tests --no-build
(cd syndicator-frontend && yarn install --frozen-lockfile && yarn build && yarn lint && yarn test)
./scripts/models.sh --check
```

### DTO changes

Run **`./scripts/models.sh`** to restore the pinned local tools, build `Syndicator.Models` and regenerate from `Syndicator.Models/tgconfig.json`. Commit the entire generated `syndicator-frontend/src/models/` tree with the DTOs. Keep handwritten files elsewhere: regeneration replaces that directory. `--check` generates in a temporary directory and compares both trees, including new and deleted files. Ordinary builds neither generate models nor fix lint. TypeGen remains the contract generator; no OpenAPI client migration is implied.

## Start locally

Build first. From the root, create the SQLite database and start the API:

```bash
dotnet tool restore
dotnet dev-certs https --trust
dotnet ef database update --project Syndicator.Data --startup-project syndicator-backend
dotnet run --project syndicator-backend
```

The launch profile uses `https://localhost:5001` (`/swagger` in Development). The default file is `syndicator-backend/syndicator.db`. To override it, set `ConnectionStrings__Sqlite='Data Source=/absolute/path/reader.db'` for **both** EF and the API. Use a writable persistent directory. SQLite migrations live in `Syndicator.Data/Migrations`. For future changes, scaffold with `dotnet ef migrations add ChangeName --project Syndicator.Data --startup-project syndicator-backend` and review the generated migration, including any impact on the `FeedStatuses` view, before updating.

In another terminal:

```bash
cd syndicator-frontend
yarn start
```

Open `http://localhost:3000`. Vite proxies `/api` to the HTTPS API. The sign-in page can load without credentials; protected operations require Entra. To run the client over **HTTPS** as well, export the trusted development certificate outside the checkout and set both paths before `yarn start`:

```bash
mkdir -p "$HOME/.aspnet/https"
dotnet dev-certs https --export-path "$HOME/.aspnet/https/syndicator.pem" --format PEM --no-password
export SSL_CRT_FILE="$HOME/.aspnet/https/syndicator.pem"
export SSL_KEY_FILE="$HOME/.aspnet/https/syndicator.key"
yarn start
```

Keep the unencrypted development key private. If your browser uses its own trust store, trust the local development certificate there too.

### Live Entra smoke test (not CI)

Use two single-tenant registrations. Expose the delegated `access_as_user` scope on the API, define and assign its `User` app role, and grant the SPA permission to that scope. Register `https://localhost:3000/redirect.html` as a SPA redirect URI (or the matching HTTP localhost URI). Serve the built `redirect.html` directly, not via an SPA fallback. No client secret belongs in the SPA or is needed to validate API tokens.

Set API environment variables before starting `dotnet run` (or equivalent user secrets with `:` instead of `__`). Replace these example IDs:

```bash
export AzureAd__Instance=https://login.microsoftonline.com/
export AzureAd__TenantId=11111111-1111-1111-1111-111111111111
export AzureAd__ClientId=22222222-2222-2222-2222-222222222222
export AzureAd__Scopes=access_as_user
```

In `syndicator-frontend/.env.local` (public values for the Vite development server; packaged releases use the host configuration), then restart Vite:

```dotenv
VITE_TENANT_ID=11111111-1111-1111-1111-111111111111
VITE_CLIENT_ID=33333333-3333-3333-3333-333333333333
VITE_API_SCOPE=api://22222222-2222-2222-2222-222222222222/access_as_user
```

1. Serve the example from the repository root with `python3 -m http.server 8080 --bind 127.0.0.1 --directory fixtures` (optional Python 3).
2. Sign in, verify `/` routes to `/unread`, and open `/feed/edit`. Add `http://127.0.0.1:8080/article.xml` as a feed and click Sync. The URL must be reachable **from the API**.
3. Open the feed and check that “Sample article” has bold text and a link, without script or event attributes. Check tag editing at `/tag/edit`. Remove the fixture subscription before stopping the fixture server.

### Scheduling

`FeedSyncWorker` runs on API startup and waits ten minutes between completed passes. It discovers owner/feed IDs, then opens a fresh owner-filtered scope per feed. Manual and scheduled sync share an in-process lock. Run **one always-on API instance**; scale-to-zero pauses refresh and there is no distributed lease. `FeedSync__Enabled=false` disables the worker for maintenance.

## Troubleshooting

- **Missing SDK or tool:** check `dotnet --list-sdks`, run `dotnet tool restore` at the root and use `dotnet ef`, not a global executable.
- **No such table/view:** verify the SQLite path and working directory, then apply its migrations. Startup does not modify schema.
- **401/403 or popup failure:** check API audience, tenant, role assignment, scope consent and exact redirect URI including protocol, port and `/redirect.html`. The Vite proxy expects port 5001.
- **Install/build drift:** check `node -v` and `yarn -v`, keep only `yarn.lock`, and reinstall with `yarn install --frozen-lockfile`. Yarn Classic may report Node deprecation and third-party pnpm/workspace metadata notices. Vite reports a large main chunk; these do not indicate failed builds. Do not replace the pinned local generator with a newer major.

See the [roadmap](docs/roadmap/README.md) for outstanding synchronization and reader work.
