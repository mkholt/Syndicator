# Phase 2 — Make synchronization reliable

[Roadmap](README.md) · Previous: [Stabilization](01-stabilize.md) · Next: [Reader](03-reader.md)

**Outcome:** subscriptions refresh unattended. A slow or malformed feed cannot stop other feeds, duplicate articles or reset a user's reading state. Start after Phase 1 provides repeatable builds and SQL integration tests.

## 1. Fix overlapping work before changing the scheduler

Phase 1 replaced `Task.WhenAll` with sequential manual sync and added a hosted worker. Scheduled refreshes use independent owner-filtered scopes and an in-process lock shared with manual sync. Manual all-feed refreshes still share a request context. Replace this single-instance baseline with the safeguards below.

- [ ] First materialize the current user's feed IDs and process sequentially as a correctness baseline. Keep manual single-feed and all-feed endpoints working.
- [ ] Extract a single refresh operation used by both entry points and the scheduler. Give each operation its own dependency injection scope and context. Pass cancellation through HTTP, parsing boundaries and database operations.
- [ ] For scheduled work, use a narrowly scoped due-feed lookup returning only owner and feed identifiers. Establish the owner from trusted persisted data before creating the scoped context. Keep global ownership filters active for actual reads and writes. Manual requests must derive ownership from the signed-in user.
- [ ] Introduce bounded concurrency across feeds. Claim each feed atomically with an expiring database lease and unique claim ID. Reject a second claim while active. Check the claim before committing results so an expired worker cannot overwrite a newer run. Return a distinct already-running result to manual callers.

## 2. Separate downloading, parsing and persistence

Start in `Syndicator.Services/SyncService.cs` (`ReadFeed`, `MapItem`, `GetId`, `SaveItems`) and `ImageService.cs`.

- [ ] Fetch with a named `IHttpClientFactory` client rather than `XmlReader.Create(feedUrl)`. Configure timeouts, bounded response sizes, cancellation and a consistent outbound URL policy for feeds, redirects and images. Make icon updates best effort.
- [ ] Store ETag and Last-Modified validators per feed. Send them when available. On HTTP 304, record a successful check without parsing or inserting items. Only advance validators after successful processing; clear them when the subscription URL changes.
- [ ] Parse a bounded stream with the existing syndication library. Handle missing titles, dates, authors, links and IDs. Preserve established IDs where possible. Ensure fallback serialization is complete before deriving an ID. Document what happens when an existing article changes.
- [ ] Query only candidate identifiers in bounded batches, not every historical ID. Deduplicate within the response. Add a database uniqueness constraint scoped to the feed using an indexable identity representation. Inspect existing IDs and duplicates before migration; preserve reading state and flag ambiguous merges for review.
- [ ] Commit items, validators and success status together. Record failed attempts in a clean context after rollback. Never reinsert failed tracked items when logging errors. A canceled shutdown should release or expire the claim, not count as a publisher failure.

## 3. Schedule due feeds

Add scheduling fields through an EF migration. Review `Syndicator.Data/Models/Feed*.cs`, `SyncStatus.cs` and the `FeedStatuses` view. Keep scheduling data internal unless the reader needs it.

| Result | Proposed behavior |
| --- | --- |
| New subscription | Due immediately; spread the initial migration of existing feeds over one polling window. |
| New items | Reset failure count and use the configured active interval. |
| Unchanged or 304 | Record last successful check separately from last new item; gradually extend the interval up to a cap. |
| Timeout, 429 or transient server error | Respect retry guidance where provided, then use bounded backoff with jitter. |
| Malformed feed or persistent failure | Retain existing items, surface a concise diagnosis and retry less frequently. |
| Disabled | Exclude from automatic polling; allow an explicit manual check. |

Use UTC timestamps, a controllable clock for tests and configurable interval limits. Manual refresh may bypass the normal due time but not an active claim or publisher rate limit.

## 4. Choose and cut over the scheduler

- [ ] **Always-on host:** register a `BackgroundService` in `syndicator-backend/Program.cs` that polls due work and creates scopes. Keep scheduling disabled by default in local test runs.
- [ ] **Scale-to-zero host:** use an isolated Functions timer or a scheduled worker that runs the same refresh operation. Do not route scheduled work through the hard-coded localhost URL in `FeedSync/Sync.cs`.
- [ ] Deploy additive schema changes first. Run one controlled test feed, then disable the old timer before enabling the new scheduler. Observe at least two polling windows. If failures rise, disable scheduling and retain manual refresh while investigating. Retire old hosting configuration only after verification.

## Exit checklist

Use local RSS and Atom fixtures, a controllable HTTP handler and disposable SQL Server. Do not depend on publisher uptime.

- [ ] Two owners subscribe to the same URL. Each gets independent articles and statuses; manual refresh affects only the caller.
- [ ] Replaying a feed, racing manual and scheduled refresh, and restarting after an expired claim produce one stored item per feed identity. Existing read/starred flags survive.
- [ ] A 200 followed by a 304 skips parsing on the second request. A failed save does not advance validators. Duplicate entries and missing metadata have deterministic outcomes.
- [ ] A timeout, malformed feed or failed icon request does not prevent healthy feeds from finishing. Backoff and recovery are verified with simulated time.
- [ ] A scheduled refresh runs without an interactive login. Logs show duration, outcome and item counts without article bodies or private feed URLs.
