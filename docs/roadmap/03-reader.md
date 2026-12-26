# Phase 3 — Complete the reader

[Roadmap](README.md) · Previous: [Synchronization](02-synchronization.md) · Next: [Operations](04-operations.md)

**Outcome:** someone can move subscriptions into Syndicator, organize them, read and search a large backlog, and export subscriptions again. Use Phase 2's manual refresh results and ownership rules. Editor work can start once Phase 1 is green.

## 1. Make mutations reliable and finish the tag editor

- [ ] Define shared TanStack Query keys for feeds, tags, item lists and filters. Scope cached data to the active account and clear it on sign-out. Keep transport and token handling in the API client; use mutation hooks for server writes.
- [ ] In `syndicator-frontend/src/routes/TagEditor.tsx`, replace `maxId + 1` with unique temporary row keys and explicit draft status. POST new tags, replace drafts with the server's created DTO, then PATCH subsequent edits by persistent ID. Do not send UI-only fields.
- [ ] In `src/components/editableTable/EditableTable.tsx`, reconcile server data with unsaved drafts instead of holding a permanent copy of the initial props. Disable duplicate saves, preserve failed edits for retry and support cancel. Confirm deletion and refresh affected subscriptions.
- [ ] In `src/hooks/useItemAction.tsx`, optimistically update read/starred flags, filtered lists and feed counts together. Roll back only the failed change, then reconcile with the server. Test rapid successive edits and a failed request.

**Check:** create two tags starting with an empty account, rename and recolor one, reload, then delete it. Confirm no duplicate keys, phantom rows or lost feed associations on unrelated tags.

## 2. Deliver OPML migration

`src/components/feedEditor/ImportExport.tsx` currently logs parsed data and shows an export notification without producing a file.

- [ ] Accept OPML/XML even when the browser supplies an empty MIME type. Validate structure and impose file and subscription limits. Parse nested outlines into a preview before any writes.
- [ ] Define the mapping explicitly: import folder labels as tags, merge repeated subscription URLs within the current account, and preserve existing custom names. Avoid dropping meaningful URL parameters. Report unsupported entries instead of silently ignoring them.
- [ ] Submit confirmed subscriptions in bounded batches. Show created, existing, skipped and failed entries. Retry only failures. Schedule new feeds through Phase 2 rather than waiting for every download in the import request.
- [ ] Export valid UTF-8 OPML with escaped labels and URLs. For feeds with multiple tags, emit an entry under each relevant folder and merge them on reimport. Explain that the file contains subscriptions, not articles or reading history.

**Check:** round-trip a fixture with nested folders, Unicode, ampersands, duplicate URLs, untagged feeds and multiple tags. Importing it twice must not increase subscription count. Canceling preview must write nothing.

## 3. Bound item lists and add search

- [ ] Replace the unbounded default in `syndicator-backend/Controllers/ItemsController.cs`. Check the feed and tag item routes too. Use one shared query for ownership and filtering, with stable ordering by `(Datetime, ItemId)` and an opaque continuation cursor.
- [ ] Proposed contract: `GET /api/items?filter=Unread&limit=50&cursor=...` returns `{ items, nextCursor }`. Default to 50, cap at 100 and return a null cursor at the end. Reject invalid cursors. Version the response or coordinate client rollout because current hooks expect arrays.
- [ ] Add title and author search with optional feed, tag and reading-state filters. Document matching behavior and apply filters before pagination. Defer a dedicated search service until measurements justify it.
- [ ] Update `src/hooks/useItems.ts` and feed/tag hooks to use infinite queries. Reset pagination on filter or account changes. Keep a visible Load more action, loading/error states and a retry path. Preserve the current article when background results arrive.

**Check:** traverse a large fixture with many equal timestamps. For a fixed result set, every matching ID appears exactly once. Verify owner isolation, empty results, invalid cursors and the page-size cap. Confirm a bulk action clearly states whether it affects selected, loaded or all matching items.

## 4. Refine the reading experience

- [ ] In `src/components/ItemList.tsx`, track selection by article ID rather than position. Guard navigation on an empty list. When an article leaves the unread list, select a predictable neighbor.
- [ ] Provide subscriptions, article list and reading panes on wide screens. On narrow screens, use a single pane with back navigation that restores position. Preserve the existing keyboard navigation, add discoverable read/star/open actions, and ignore shortcuts while typing.
- [ ] Provide visible focus, descriptive control labels, comfortable line length, adjustable text size and light/dark/system themes. Keep Ant Design for forms and controls. Show feed failures without blocking access to saved articles.

## Exit checklist

- [ ] An automated browser journey imports subscriptions, tags a feed, reads an article, stars it, finds it by search after reload and exports the subscriptions.
- [ ] A failed mutation restores the correct article and counts. Refreshing while reading does not unexpectedly move focus or scroll position.
- [ ] Run the core journey with a keyboard on desktop and touch-sized controls on a narrow viewport. Verify empty, loading, offline-error and retry states.
- [ ] Existing accounts retain tags, subscriptions and reading state after the API/client rollout. Document the compatible rollback pair if the response contract changed.
