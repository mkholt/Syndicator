# Phase 4 — Optimize from evidence

[Roadmap](README.md) · Previous: [Reader](03-reader.md)

**Outcome:** users can tell whether subscriptions are healthy, operators can explain resource usage, and optimizations have a measured benefit. Begin once the Phase 2 scheduler and Phase 3 reading journeys are representative. This phase can finish without changing the storage model or adding offline support.

## 1. Establish a baseline

- [ ] Instrument the refresh operation, item queries and client reading journey. Use structured outcomes and aggregate measurements. Avoid logging tokens, full subscription URLs, article content or search terms. Keep metrics labels low-cardinality.
- [ ] Prepare a reproducible synthetic workload with small and large histories, unchanged feeds, frequent publishers and failed requests. Record the fixture version, environment, concurrency, test duration and sample size.
- [ ] Run the same workload before and after each proposed change. When available, compare with an approved representative deployment window. Do not present synthetic results as production measurements.

| Question | Measure | First place to investigate |
| --- | --- | --- |
| Are subscriptions fresh? | Time overdue, last successful check, consecutive failures, refresh duration | Due-feed selection, leases and backoff |
| Are we downloading unnecessary data? | Bytes per check, 304 share, new items per download | Validators, polling intervals and icon requests |
| Is the reader responsive? | Median and p95 first-page latency, response bytes, time to display the selected article | EF projections, page size, index usage, browser rendering |
| What drives storage growth? | Daily item and sync-history growth, database size, monthly cost where available | `Items`, `SyncStatuses`, article bodies and images |

Record the baseline before setting numeric targets. For each proposed optimization name a target, a regression to guard against and a rollback condition.

## 2. Expose feed health

- [ ] Review `Syndicator.Data/Models/SyncStatus.cs`, the `FeedStatuses` view, DTO projections and `syndicator-frontend/src/components/SyncStatus.tsx`. Expose last successful check, last new item, next attempt, failure count and a user-readable failure category.
- [ ] Distinguish a healthy but quiet feed from a failed or disabled one. Offer manual retry when allowed and explain backoff when it is not. Keep previous articles readable.
- [ ] Write a short recovery procedure: distinguish one publisher failure from a stalled scheduler, check due work and expired claims, pause the scheduler if needed, then confirm successful recovery over two polling windows.

**Check:** simulate an unchanged publisher, repeated failure, recovery and stopped scheduler. Verify the reader shows distinct states and no other owner's diagnostics.

## 3. Address the largest measured cost first

Select one change at a time. Treat these as options, not a mandatory list.

- [ ] **Slow queries:** inspect representative SQL plans for item paging, feed status and unread counts. Trial a matching index or narrower projection. Compare query reads and latency against write overhead.
- [ ] **Slow rendering:** profile article lists before adopting virtualization. Retest keyboard navigation, focus restoration and scrolling after any rendering change.
- [ ] **Excessive polling:** tune intervals against freshness targets. Confirm active subscriptions do not fall behind and manual refresh remains responsive.
- [ ] **Storage pressure:** consider compacting old sync history before deleting articles. Keep the latest status needed by the view. For article retention, require explicit approval of scope, age policy and exclusions. Protect unread and starred items, retain enough identity history to prevent reimport, and test a dry run and restore on a disposable copy before enabling bounded deletion batches. Default to no deletion.

## 4. Decide whether larger investments are justified

| Option | Evidence required | Smallest useful trial | Defer if |
| --- | --- | --- | --- |
| Shared feed ingestion | Many owners fetch identical public content and the duplicate work has material cost. | Compare a public feed and article catalog plus per-owner subscriptions and reading state against the current model on synthetic accounts. | Mostly single-user usage, private/personalized feeds, or uncertain ownership boundaries. |
| Offline reading | Users regularly need to read without connectivity. | Opt-in cache for a limited set of articles, with account isolation, sign-out cleanup and a bounded queue for read/star changes. | No demonstrated demand or unresolved privacy, quota or conflict behavior. |
| Separate worker deployment | API load or hosting lifecycle measurably interferes with refreshes. | Run the same Phase 2 worker independently with existing claims and telemetry. | The integrated scheduler meets freshness and latency targets. |

A trial is not approval to migrate. For shared ingestion, exclude authenticated and personalized URLs, preserve owner-specific tags and flags, and require a reversible data migration plan. For offline mode, define how conflicting actions across devices are reconciled before enabling writes.

## Exit checklist

- [ ] A baseline report records the workload, observed values, agreed targets and limitations. Feed health and recovery behavior have been demonstrated.
- [ ] Each shipped change has a before/after comparison and a tested rollback path. Re-run Phase 2 ownership and deduplication tests and the Phase 3 browser journey.
- [ ] Record **adopt**, **defer** or **reject** for retention, shared ingestion, offline reading and worker separation. Include the evidence and the condition that would reopen the decision.
- [ ] If no bottleneck warrants a change, record that result instead of adding infrastructure.

### Suggested decision record

| Change | Baseline and sample | Target | Result and trade-offs | Decision | Rollback or revisit trigger |
| --- | --- | --- | --- | --- | --- |
| _Name_ | _Value, units, workload_ | _Desired outcome_ | _Measured change and regressions_ | _Adopt/defer/reject_ | _Specific condition_ |
