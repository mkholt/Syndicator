# Syndicator implementation roadmap

These plans describe proposed work, not shipped functionality. The starting point is commit `a3a0e8bc`. Use ASP.NET Core, EF Core, SQLite, React, TypeScript, Vite and TanStack Query. Fix the build and ingestion path before expanding the reader. No rewrite is required.

| Order | Plan | Exit condition |
| --- | --- | --- |
| 1 | [Stabilize the build](01-stabilize.md) | A fresh checkout builds and runs tests without global project tools or source edits. |
| 2 | [Make synchronization reliable](02-synchronization.md) | Scheduled and manual refreshes can overlap safely without duplicate items or lost reading state. |
| 3 | [Complete the reader](03-reader.md) | A user can migrate subscriptions, organize them, search and read a large backlog on desktop and mobile. |
| 4 | [Optimize from evidence](04-operations.md) | Feed health is visible and measured improvements justify their operating cost. |
| 5 | [Passkey-based local accounts](05-passkeys.md) | A fresh installation supports passwordless accounts without an external provider. |

## How to use the plans

Treat each numbered section as a candidate change set. Work in order unless a plan notes independent tasks. Check off an item only after its tests pass. For each phase, record the commit, checks run, results, and any deferred decisions alongside the exit checklist. Use synthetic fixtures and disposable databases, not production subscriptions.

## Decisions that affect scope

| Decision | Working assumption | Revisit when |
| --- | --- | --- |
| Personal reader or hosted service? | Keep local account ownership independent of OIDC login methods. Test with two owners even for a personal deployment. | Before sharing feed content or changing identity providers. |
| Is the API always running? | The hosted worker requires one always-on API instance. Use persistent storage for the SQLite file. | Hosting changes, scale-to-zero, or additional replicas. |
| How long should articles be kept? | Retain articles by default; never silently discard unread or starred items. | Phase 4 provides evidence of storage pressure and the owner approves a policy. |
| How are API types shared? | Make TypeGen reproducible first. Evaluate a generated OpenAPI client separately. | A small trial demonstrates contract parity and removes maintenance work. |

See [Phase 1 verification](01-stabilize.md#verification-record) and the [local setup guide](../../README.md).
