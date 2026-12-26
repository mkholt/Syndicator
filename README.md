# Syndicator

A small, per-user RSS, Atom and JSON Feed reader. The ASP.NET Core API hosts the feed refresh worker. React/Vite builds a separate browser client. Data lives in a **SQLite** file on the API host. No database server is required. Sign in with [Google or Microsoft (no client secrets)](docs/authentication.md). [Local passkeys](docs/roadmap/05-passkeys.md) are planned, not implemented.

## Deploy on Linux

Successful pushes to `main` or `master` deliver Linux x86-64 snapshots through GitHub Actions. A nightly job publishes a GitHub prerelease when the default branch changes. Download the installer directly from the repository with GitHub CLI:

```bash
gh api 'repos/mkholt/Syndicator/contents/scripts/syndicator.sh?ref=main' \
  -H 'Accept: application/vnd.github.raw+json' > syndicator.sh
```

Review the script, then install it and choose a channel (omit `nightly` for a snapshot):

```bash
sudo install -m 0755 syndicator.sh /usr/local/sbin/syndicator
sudo /usr/local/sbin/syndicator setup https://reader.example.org nightly
```

`update` refreshes the installer from the repository before updating the app on its current channel. Use `update snapshot` / `update nightly` to switch channels or `self-update` to refresh only the installer. The script backs up SQLite, applies migrations and checks the systemd service. See the [deployment guide](docs/systemd.md) and [standalone script](scripts/syndicator.sh).

## Build and verify

Use Bash (Linux, macOS or WSL), Git, .NET SDK **10.0.401** (`global.json`), Node **26.13.1** (`syndicator-frontend/.nvmrc`) and Yarn Classic **1.22.22**. With that Node version installed, use `npm install --global yarn@1.22.22` if Yarn is missing or enable your existing Corepack shim. Use Yarn only in the frontend. Package restores need registry access, not cloud credentials.

From the repository root:

```bash
./scripts/build.sh            # restore/build .NET projects, frozen Yarn install, tsc and Vite
./scripts/check.sh            # includes build, xUnit, ESLint, Vitest and model comparison
(cd syndicator-frontend && yarn audit)
git status --short            # empty after a clean checkout
```

CI runs these checks and tests the deployment on a disposable runner. After the checks, Linux x86-64 contributors can reproduce packaging and the application smoke test with `./scripts/package.sh && ./scripts/test-deployment.sh`. The systemd installation test is for disposable GitHub runners only. The SQLite test uses a real in-memory relational database, migrations, two owners, the background worker and a local RSS fixture. No tenant, external feeds, global EF CLI or TypeGen installation is needed.

To build the full solution on Linux, install the frontend dependencies first. The JavaScript project runs `yarn build` as part of the solution build.

```bash
(cd syndicator-frontend && yarn install --frozen-lockfile)
dotnet build syndicator.sln
```

To build and verify each part separately:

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

Build first. For real sign-in, [configure a provider and setup code](docs/authentication.md) in the API environment first. From the root, create the SQLite database and start the API:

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

Vite proxies `/api` to the HTTPS API. Use `https://localhost:3000` for real sign-in. Export the trusted development certificate outside the checkout and set both paths before starting Vite (stop the HTTP server first):

```bash
mkdir -p "$HOME/.aspnet/https"
dotnet dev-certs https --export-path "$HOME/.aspnet/https/syndicator.pem" --format PEM --no-password
export SSL_CRT_FILE="$HOME/.aspnet/https/syndicator.pem"
export SSL_KEY_FILE="$HOME/.aspnet/https/syndicator.key"
yarn start
```

Keep the unencrypted development key private. If your browser uses its own trust store, trust the local development certificate there too.

### Live sign-in smoke test (not CI)

Follow the [sign-in setup and verification guide](docs/authentication.md). Sign in, verify `/` routes to `/unread`, and open `/feed/edit`. Add a public HTTP(S) feed and click Sync. Check tag editing at `/tag/edit`. For offline verification run `dotnet test Syndicator.Tests`: the named client uses a test handler with `fixtures/article.xml` and `fixtures/atom.xml`, not a local web server. The production client blocks loopback and private network destinations, including redirects and icon requests. It does not use system proxies, cookies or URL credentials. Apply network-level egress controls as well.

### Scheduling

Run an always-on API with persistent SQLite storage. The worker checks for due subscriptions at startup and after each polling delay. Each refresh uses its own owner-filtered scope and an expiring database claim. Manual checks bypass the schedule and `Feeds.Disabled`, not an active claim (`alreadyRunning: true`) or publisher retry deadline. Cancellation leaves the lease to expire. Defaults (environment variables, durations as `hh:mm:ss`):

| Setting | Default | Meaning |
| --- | --- | --- |
| `FeedSync__Enabled` | `true` | Set `false` to stop automatic checks only. |
| `FeedSync__Poll` | `00:01:00` | Delay between completed passes. |
| `FeedSync__Concurrency` | `4` | Shared per-process limit for automatic and manual refreshes (1–64). |
| `FeedSync__Lease` | `00:03:00` | Allow time for download, parsing, icons and database work. Expired results are discarded. |
| `FeedSync__Active` | `00:10:00` | Interval after new items. Unchanged checks double the interval. |
| `FeedSync__Maximum` | `06:00:00` | Cap for idle intervals and exponential failure backoff. Failures use jitter; malformed feeds start at 8× active. Publisher `Retry-After` can extend the wait. |

**Troubleshooting HTTP 403:** In **Edit feeds → Failed**, expand a feed and select **Retry sync** to collect a fresh result. Syndicator requests the feed from the API host as `Syndicator/1.0`, without browser cookies. Check the exact feed URL in a private browser window. If it requires sign-in or a browser challenge, look for a public feed link from the publisher. If it opens anonymously but sync still fails, ask the publisher to check the sync time and API host's outbound IP against their access logs. A 403 alone does not identify the blocking rule. The editor reports recognized challenge, authentication, redirect, or HTML response clues without saving the error page or raw headers.

### Feed compatibility

Use the publisher’s feed URL; format detection is automatic. The reader supports RSS 2.0, Atom 1.0, RSS 1.0 (RDF), legacy RSS 0.91–0.94 and UTF-8 JSON Feed 1.0/1.1. This is reader support, not a validating implementation of every extension. Atom 0.3 is not supported. RSS 1.0 uses RDF sequence order when present. JSON Feed requires a recognized version, an items array and a nonempty string ID per article. It prefers sanitized HTML over plain text and falls back to the summary.

Articles can include multiple authors, publisher categories (separate from subscription tags), linked enclosures, thumbnails, rights and comments. The reader understands Dublin Core and Media RSS metadata. Podcast feeds can provide iTunes artwork, bylines, summaries, categories, season and episode numbers, episode type, explicit labels and durations. The `ArticleMetadata` migration adds a nullable column; older articles gain metadata when their publisher returns them on a future download.

Audio, video and other attachments have distinct icons in the article list. In the reader, audio and video use native browser controls and responsive artwork. Media is served by the publisher, not proxied by the API. Players request no preload and never autoplay. Use the file link below a player if your browser cannot play a format.

Leaving the article stops playback. For seekable recordings, the reader saves your position in this browser’s local storage per account, article and attachment URL. Press Play to resume. Finishing the recording clears the position. Progress does not sync between devices and a changed media URL starts a new bookmark.

Downloads are limited to 30 seconds and 10 MiB per feed, 4 seconds and 512 KiB per icon or homepage, with at most four redirects. XML with DTDs is rejected, including legacy feeds with a DOCTYPE. XML and JSON are limited to depth 128 and 10,000 entries per feed. The first item per identity wins. On a fresh download, matching articles receive publisher edits without resetting read/starred flags or counting as new. Explicitly older revisions are ignored. Identity is the exact publisher ID, otherwise SHA-256 of the lowercased title plus `-` and selected article URL, otherwise SHA-256 of the complete RSS item serialization. Changes to identity inputs can create a new article. Invalid or missing publication dates fall back to Dublin Core date, updated date or Unix epoch. Relative links resolve against the final feed URL or explicit XML bases. Atom prefers HTML alternate links; external article content is not fetched, and unreadable content falls back to the summary.

The initial SQLite schema includes the scheduling fields, a unique `(FeedId, UniqueId)` index and a trigger that clears validators, icon, lease and schedule when the URL changes. Articles are retained. The `FeedStatuses` view reports the latest completed attempt. If you created a disposable development database with the earlier schema, recreate it or point the API and migration command at a fresh database.

## Troubleshooting

- **Missing SDK or tool:** check `dotnet --list-sdks`, run `dotnet tool restore` at the root and use `dotnet ef`, not a global executable.
- **No such table/view:** verify the SQLite path and working directory, then apply its migrations. Startup does not modify schema.
- **Sign-in failure:** check the HTTPS origin, callback path, client credentials, registration policy and local account status. The Vite proxy expects port 5001.
- **Install/build drift:** check `node -v` and `yarn -v`, keep only `yarn.lock`, and reinstall with `yarn install --frozen-lockfile`. Yarn Classic may report Node deprecation and third-party pnpm/workspace metadata notices. Vite reports a large main chunk; these do not indicate failed builds. Do not replace the pinned local generator with a newer major.

See the [roadmap](docs/roadmap/README.md) for verification records and reader work.

## Reading and migrating subscriptions

New accounts can choose **Add feed** or **Import OPML** directly from the welcome screen. Use **Feeds → Edit feeds → Import feeds** to preview UTF-8 OPML/XML. The preview is local; canceling it sends nothing. The importer accepts up to 2 MiB and 5,000 outlines (including folders), nested at most 32 levels. It reports unsupported outlines. Each enclosing folder becomes a tag, not a nested path. Identical trimmed HTTP(S) `xmlUrl` strings are merged within the signed-in account; query parameters and their order are preserved. Existing names and tags are retained. Confirmation submits up to four entries concurrently to `POST /api/feeds/import` (maximum 100 tags per entry). Retry sends only failed entries. New feeds are due on the next scheduled poll; use manual sync if scheduling is disabled.

To pause a subscription, open **Feeds → Edit feeds**, expand the feed, check **Disable feed**, and select **Update**. This stops automatic checks and hides the feed from navigation, article lists, and counts. Select **Show disabled feeds** in the editor to **View articles** or to uncheck **Disable feed** and save. Articles, read status, stars, and tags are preserved. Manual sync remains available.

**Export feeds** downloads `subscriptions.opml` with one entry per tag, or at the top level for untagged subscriptions. This is not an article or reading-history backup. Treat it as private: URLs can contain personal query parameters.

Use **All articles**, **Unread**, **Starred**, a feed or a tag, then search by title or author. Press Enter to search. Choose **Throw (T)** in the viewer to mark the current article as read and move to the next one. Use **Load more** for the next page, or move forward from the last loaded article with J, right arrow or T. A failed page fetch leaves the current article selected; use **Retry next page**. Bulk read affects only the loaded unread articles. Press **?** or select **Keyboard shortcuts** in the sidebar to see all bindings. Shortcuts outside text fields, Settings and the subscriptions drawer: J/K or right/left to navigate, M to toggle read, S to star, V to open, T or Shift+T to mark read and move forward/back, R to refresh results.

On a phone, tap **Subscriptions** or swipe right from the left edge to open the sidebar. Swipe left to close it. Release past halfway to finish either gesture. **Settings** stays below the scrolling subscription list. While reading, **Mark read** keeps the article open even in **Unread**; **Throw** advances. Use **← Articles** to return to the list.

To install Syndicator, open the deployed HTTPS site and use your browser’s install or **Add to Home Screen** command. The production service worker provides a retry page for offline launches, not offline article storage.

**Settings** saves theme, article text size and list density on this device. Comfortable rows include a short text preview; Compact hides it. Hover over a relative date for the exact publication time. If a feed fails to refresh, open that feed and use **Retry sync**. Saved articles remain available.

### Reader API and rollback

Deploy the frontend and API together. `GET /api/items?filter=Unread&limit=50&search=example` now returns `{items, nextCursor}`. Optional `feedId`, `tagId`, `filter` (`Unread` or `Starred`) and `search` are combined before paging. Search is a trimmed, literal substring of title or author (SQLite LIKE, ASCII case-insensitive; `%` and `_` are literal). Feed and tag `/api/feeds/{id}/items` and `/api/tags/{id}/items` return the same page shape for their respective scopes. This replaces both arrays and nested item responses.

Order is oldest first by `(Datetime, ItemId)`. Pass `nextCursor` unchanged as `cursor` with the same filters until it is null. The default page size is 50; values above 100 are capped. Malformed cursors and nonpositive limits return 400. Paging is not a snapshot across concurrent updates. No schema migration is required from Phase 2. To roll back, restore **both** the API and frontend from `14c05a4`, retain the SQLite database, and reload browser tabs. Do not mix the old and new bundles.

### Reader browser checks

From `syndicator-frontend`, install the locked dependencies and run `yarn playwright install chromium` (or set `CHROMIUM` to a local Chromium executable). Start `yarn start` without HTTPS, then run `yarn test:browser` in a second terminal. The journey uses local Vite at `http://localhost:3000`, a fixture session and mocked API responses. The separate `./scripts/check.sh` exercises real EF Core queries and persistence with disposable SQLite databases.
