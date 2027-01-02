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

**Optional automatic updates:** [Enable the systemd timer](docs/systemd.md#optional-automatic-updates) to deploy tested builds without giving GitHub access to your server. On `snapshot`, it checks once a minute by default (configurable up to an hour) and waits for the newest push to pass CI. On `nightly`, it polls around the 03:17 UTC build and backs off if publication is delayed. Manual deployment remains the default.

## Build and verify

Use Bash (Linux, macOS or WSL), Git, .NET SDK **10.0.401** (`global.json`), Node **26.13.1** (`syndicator-frontend/.nvmrc`) and Yarn Classic **1.22.22**. With that Node version installed, use `npm install --global yarn@1.22.22` if Yarn is missing or enable your existing Corepack shim. Use Yarn only in the frontend. Package restores need registry access, not cloud credentials.

From the repository root:

```bash
./scripts/build.sh            # restore/build .NET projects, frozen Yarn install, tsc and Vite
./scripts/check.sh            # includes build, xUnit, ESLint, Stylelint, Prettier, Vitest and model comparison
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

### Frontend styling

In `syndicator-frontend`, use named imports from `*.module.css`. Nest child selectors and states under their parent and put shared colors, dimensions and typography in `src/base.module.css`. For shared UI colors, sizes and motion, consume Ant Design’s `--ant-*` variables where the component renders, not on `:root` outside the theme. Keep article typography, media and reading density in Syndicator. Use the shell’s `data-wide` (Ant’s `lg`) for responsive CSS.

Prefer component props and theme tokens, then named CSS module classes via `className` or semantic `classNames` slots. Use data attributes for state. Don’t target library classes, use `!important`, or write inline styles. Reserve a JSX `styles` callback for semantic slots that genuinely require runtime values. Use roles, labels or app-owned test IDs in browser tests.

`yarn start`, `yarn build` and `yarn lint` regenerate CSS Modules Kit declarations in the ignored `.css-types/` directory. For editor navigation, use the workspace TypeScript version and the recommended CSS Modules Kit extension. Run `yarn css:types` after changing selectors, or `yarn cmk --watch` in a second terminal for continuous generation.

`yarn lint` checks types, ESLint, static HTML/SVG, Stylelint and Prettier. Use `yarn format` to format handwritten sources and tests; generated models are excluded.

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

In **Add Feed**, leave **Name** blank to use the first nonempty title found during sync. Until then, the reader shows the feed URL’s hostname. Sync never replaces a custom name. The `FeedDetails` migration also stores the publisher’s homepage (`rootLink`) separately from the subscription URL when supplied.

Use the publisher’s feed URL; format detection is automatic. The reader supports RSS 2.0, Atom 1.0, RSS 1.0 (RDF), legacy RSS 0.91–0.94 and UTF-8 JSON Feed 1.0/1.1. This is reader support, not a validating implementation of every extension. Atom 0.3 is not supported. RSS 1.0 uses RDF sequence order when present. JSON Feed requires a recognized version, an items array and a nonempty string ID per article. It prefers sanitized HTML over plain text and falls back to the summary.

Articles can include multiple authors, publisher categories (separate from subscription tags), linked enclosures, thumbnails, rights and comments. The reader understands Dublin Core and Media RSS metadata. Podcast feeds can provide iTunes artwork, bylines, summaries, categories, season and episode numbers, episode type, explicit labels and durations. The `ArticleMetadata` migration adds a nullable column; older articles gain metadata when their publisher returns them on a future download.

Feed article HTML is sanitized at import and again before display in a sandboxed document. The frame allows same-origin access for reader-controlled resizing and keyboard navigation, and new tabs for HTTP(S) links. Keep scripts disabled: the frame is a separate document, **not** a separate origin. Only the reader stylesheet is authorized by its content security policy.

Feed icons are fetched during sync, not when an article opens. PNG, JPEG, GIF, WebP and ICO inputs must decode as a supported format, with at most 2,048 pixels per side and 2 million pixels total. The server stores one frame as PNG up to 128 × 128 in SQLite. Existing icons are normalized on read until refreshed. No separate filesystem backup is required.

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

Use **All articles**, **Unread**, **Starred**, a feed or a tag, then search by title or author. Press Enter to search. Choose **Throw (T)** in the viewer to mark the current article as read and move to the next one. Use **Load more** for the next page, or move forward from the last loaded article with J, right arrow or T. A failed page fetch leaves the current article selected; use **Retry next page**. Bulk read affects only the loaded unread articles. Press **?** or select **Keyboard shortcuts** in the sidebar to see all bindings. Shortcuts outside text fields, Settings and the mobile sidebar: J/K or right/left to navigate, M to toggle read, S to star, V to open, T or Shift+T to mark read and move forward/back, R to refresh results.

On a phone, tap the menu icon to open **Subscriptions**. Tap the fold icon or outside the sidebar to close it. **Settings** stays below the scrolling subscription list. While reading, **Mark read** keeps the article open even in **Unread**; **Throw** advances. Use **← Articles** to return to the list.

To install Syndicator, open the deployed HTTPS site and select **Install Syndicator** on the sign-in page or in Settings when offered. Otherwise, use the browser’s install command or **Share → Add to Home Screen** in Safari on iPhone or iPad. The production service worker provides a retry page for offline launches, not offline article storage.

**Settings → Remote images** controls HTTPS article images, artwork and video posters per account in this browser. **Ask before loading** (default) offers **Show images** for the open article or **Always trust this feed** to automatically load images for that feed. Remove a feed from the trusted list in Settings to revoke access. Choose **Only for trusted feeds** and select subscriptions to load their images automatically, or choose **Never** or **Always**. Trust applies to all image hosts referenced by that feed. Allowed images load directly without a referrer or proxy; image hosts can still see your IP address and request time. This setting does not affect feed icons or media you play.

**Settings** saves theme, article text size and list density on this device. Comfortable rows include a short text preview; Compact hides it. Hover over a relative date for the exact publication time. If a feed fails to refresh, open that feed and use **Retry sync**. Saved articles remain available.

### Live updates

With the reader open, new webhook, RSS and Atom articles trigger an in-app notification. For a single arrival, the notification shows the article title and feed name. Click either to open the saved article (`/articles/{id}`), even beyond the first page. The list starts at that article; choose **All articles** to return to the full list. Opening an article does not mark it read.

Each scheduled or manual refresh batch produces at most one summary per reader. Multiple arrivals offer **Open latest** and **View unread**. Each tab groups bursts for 750 ms and shows at most one notification every 15 seconds. Read, star and deletion changes update the list and counters silently, as do reconnects. Refreshes that add no articles do not trigger an arrival notification. Press **R** to refresh manually.

Each signed-in tab uses a cookie-authenticated Server-Sent Events stream (`GET /api/events?reader={userId}`). The reader ID must match the session. Arrival events carry only an article ID and count; no article content or webhook credentials are streamed. On connection or reconnection the client refetches current data instead of replaying missed notifications. This runs in one API process and does not require a separate broker. See [proxy setup](docs/systemd.md).

### Incoming webhooks

In **Feeds → Edit feeds → Add webhook**, name the feed and choose an authentication method:

- **Secret URL** (default): copy the full HTTPS URL ending in `/api/webhooks/{id}/{key}` into the sender. No authorization header is needed. Treat the entire URL as a password and [exclude webhook paths from logging](docs/systemd.md).
- **Authorization header**: copy the endpoint and send the separate `Authorization: Bearer …` header. Prefer this if the sender supports it, especially if URLs may be logged. Credentials work only with the selected method; do not send both.

Anyone with the credential can publish to this feed, but cannot read it. The key is shown once and only a hash is stored. **Rotate webhook key** on the expanded feed immediately replaces a lost or exposed credential and lets you change methods without losing articles. Deleting the feed revokes access and removes its articles.

Set `WEBHOOK_URL` to the displayed secret URL and try either payload below. For header authentication instead, use the shorter endpoint and add `-H "Authorization: Bearer $WEBHOOK_KEY"` to each command.

```bash
curl --fail "$WEBHOOK_URL" \
  -H 'Content-Type: application/json' -d '{"title":"Build complete","text":"All tests passed."}'

curl --fail "$WEBHOOK_URL" \
  -H 'Content-Type: application/json' -d '{"type":"AdaptiveCard","version":"1.2","body":[
    {"type":"TextBlock","weight":"Bolder","text":"Deployment complete"},
    {"type":"FactSet","facts":[{"title":"Environment","value":"Staging"}]}]}'
```

Each successful POST (204) creates one unread article, including retries. Open reader tabs show an in-app notification and refresh automatically. Webhook feeds are not polled or exported to OPML. Requests are limited to 64 KiB. For internet-facing installations, limit request rates at the proxy and avoid logging webhook URLs and authorization headers.

Send a nonempty `title` or `text`, a direct Adaptive Card, or cards in `attachments[].content`. Text blocks and facts render in reading order, including inside containers and columns. The first readable text or fact supplies the title when omitted. HTML and Markdown are literal text. Images, inputs, actions and other unsupported elements are ignored; messages with no readable content return 400.

### Reader API and rollback

Deploy the frontend and API together. `GET /api/items?filter=Unread&limit=50&search=example` now returns `{items, nextCursor}`. Optional `feedId`, `tagId`, `filter` (`Unread` or `Starred`) and `search` are combined before paging. Search is a trimmed, literal substring of title or author (SQLite LIKE, ASCII case-insensitive; `%` and `_` are literal). Feed and tag `/api/feeds/{id}/items` and `/api/tags/{id}/items` return the same page shape for their respective scopes. This replaces both arrays and nested item responses.

Order is oldest first by `(Datetime, ItemId)`. Pass `nextCursor` unchanged as `cursor` with the same filters until it is null. The default page size is 50; values above 100 are capped. Malformed cursors and nonpositive limits return 400. Paging is not a snapshot across concurrent updates. No schema migration is required from Phase 2. To roll back, restore **both** the API and frontend from `14c05a4`, retain the SQLite database, and reload browser tabs. Do not mix the old and new bundles.

### Reader browser checks

From `syndicator-frontend`, install the locked dependencies and run `yarn playwright install chromium` (or set `CHROMIUM` to a local Chromium executable). Start `yarn start` without HTTPS, then run `yarn test:browser` in a second terminal. The journey uses local Vite at `http://localhost:3000`, a fixture session and mocked API responses. The separate `./scripts/check.sh` exercises real EF Core queries and persistence with disposable SQLite databases.
