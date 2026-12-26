# Phase 3 — Complete the reader

[Roadmap](README.md) · Previous: [Synchronization](02-synchronization.md) · Next: [Operations](04-operations.md)

**Outcome:** someone can move subscriptions into Syndicator, organize them, read and search a large backlog, and export subscriptions again. Use Phase 2's manual refresh results and ownership rules. Editor work can start once Phase 1 is green.

## 1. Make mutations reliable and finish the tag editor

- [x] Define shared TanStack Query keys for feeds, tags, item lists and filters. Scope cached data to the active account and clear it on sign-out. Keep transport and token handling in the API client; use mutation hooks for server writes.
- [x] In `syndicator-frontend/src/routes/TagEditor.tsx`, replace `maxId + 1` with unique temporary row keys and explicit draft status. POST new tags, replace drafts with the server's created DTO, then PATCH subsequent edits by persistent ID. Do not send UI-only fields.
- [x] In `src/components/editableTable/EditableTable.tsx`, reconcile server data with unsaved drafts instead of holding a permanent copy of the initial props. Disable duplicate saves, preserve failed edits for retry and support cancel. Confirm deletion and refresh affected subscriptions.
- [x] In `src/hooks/useItemAction.tsx`, optimistically update read/starred flags, filtered lists and feed counts together. Roll back only the failed change, then reconcile with the server. Test rapid successive edits and a failed request.

**Check:** create two tags starting with an empty account, rename and recolor one, reload, then delete it. Confirm no duplicate keys, phantom rows or lost feed associations on unrelated tags.

## 2. Deliver OPML migration


- [x] Accept OPML/XML even when the browser supplies an empty MIME type. Validate structure and impose file and subscription limits. Parse nested outlines into a preview before any writes.
- [x] Define the mapping explicitly: import folder labels as tags, merge repeated subscription URLs within the current account, and preserve existing custom names. Avoid dropping meaningful URL parameters. Report unsupported entries instead of silently ignoring them.
- [x] Submit confirmed subscriptions in bounded batches. Show created, existing, skipped and failed entries. Retry only failures. Schedule new feeds through Phase 2 rather than waiting for every download in the import request.
- [x] Export valid UTF-8 OPML with escaped labels and URLs. For feeds with multiple tags, emit an entry under each relevant folder and merge them on reimport. Explain that the file contains subscriptions, not articles or reading history.

**Check:** round-trip a fixture with nested folders, Unicode, ampersands, duplicate URLs, untagged feeds and multiple tags. Importing it twice must not increase subscription count. Canceling preview must write nothing.

## 3. Bound item lists and add search

- [x] Replace the unbounded default in `syndicator-backend/Controllers/ItemsController.cs`. Check the feed and tag item routes too. Use one shared query for ownership and filtering, with stable ordering by `(Datetime, ItemId)` and an opaque continuation cursor.
- [x] Implemented contract: `GET /api/items?filter=Unread&limit=50&cursor=...` returns `{ items, nextCursor }`. Default to 50, cap at 100 and return a null cursor at the end. Reject invalid cursors. Version the response or coordinate client rollout because current hooks expect arrays.
- [x] Add title and author search with optional feed, tag and reading-state filters. Document matching behavior and apply filters before pagination. Defer a dedicated search service until measurements justify it.
- [x] Update `src/hooks/useItems.ts` and feed/tag hooks to use infinite queries. Reset pagination on filter or account changes. Keep a visible Load more action, loading/error states and a retry path. Preserve the current article when background results arrive.

**Check:** traverse a large fixture with many equal timestamps. For a fixed result set, every matching ID appears exactly once. Verify owner isolation, empty results, invalid cursors and the page-size cap. Confirm a bulk action clearly states whether it affects selected, loaded or all matching items.

## 4. Refine the reading experience

- [x] In `src/components/ItemList.tsx`, track selection by article ID rather than position. Guard navigation on an empty list. When an article leaves the unread list, select a predictable neighbor.
- [x] Provide subscriptions, article list and reading panes on wide screens. On narrow screens, use a single pane with back navigation that restores position. Preserve the existing keyboard navigation, add discoverable read/star/open actions, and ignore shortcuts while typing.
- [x] Provide visible focus, descriptive control labels, comfortable line length, adjustable text size and light/dark/system themes. Keep Ant Design for forms and controls. Show feed failures without blocking access to saved articles.

## Exit checklist

- [x] An automated browser journey imports subscriptions, tags a feed, reads an article, stars it, finds it by search after reload and exports the subscriptions.
- [x] A failed mutation restores the correct article and counts. Refreshing while reading does not unexpectedly move focus or scroll position.
- [x] Run the core journey with a keyboard on desktop and touch-sized controls on a narrow viewport. Verify empty, loading, offline-error and retry states.
- [x] Existing accounts retain tags, subscriptions and reading state after the API/client rollout. Document the compatible rollback pair if the response contract changed.

## Verification record

December 26, 2026 · Implementation `8d0181c` (based on `14c05a4`). The three item routes share one page contract. Feed and tag screens now use the common infinite query with scoped filters instead of dedicated array hooks. See [reader usage, API, and rollback instructions](../../README.md#reading-and-migrating-subscriptions).

- `./scripts/check.sh` passed: 14 backend tests, 10 frontend tests, builds, lint and generated model comparison. Vite reported a large bundle warning.
- Disposable SQLite tests covered two owners, idempotent imports, custom names, comma-containing tags, retained associations and reading flags, and traversal across 240 rows sharing two dates with combined filters. OPML tests covered Unicode, escaping, nested and repeated subscriptions, untagged feeds, unsupported outlines, malformed XML and limits.
- `CHROMIUM=$(which chromium) yarn test:browser` passed against local Vite on desktop and a 390 × 844 touch viewport. The journey exercised tag failure and retry, rename/recolor/reload/delete, canceling a preview, retrying only failed imports, feed tagging, loading, empty and offline-error states, optimistic removal and rollback, successive read/star changes, focus and scroll on refresh, search after reload and an actual OPML download.
- Browser tests use fixture authentication and HTTP responses; no live tenant, production data or external publishers were used. The schema is unchanged. Rollback requires the paired Phase 2 API and assets from `14c05a4`. Dedicated search infrastructure and bundle optimization remain deferred pending measurements.
