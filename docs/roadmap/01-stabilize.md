# Phase 1 — Stabilize the build

[Roadmap](README.md) · Next: [Synchronization](02-synchronization.md)

**Outcome:** a contributor can build, test and start Syndicator using documented commands from a clean checkout. No live cloud credentials should be necessary to compile or run the automated checks.

## 1. Restore the frontend build

Start in `syndicator-frontend/`. At the assessment baseline, dependency installation with the frozen Yarn lockfile succeeded but `yarn build` stopped in TypeScript.

- [x] In `src/components/feedEditor/FeedForm.tsx:55`, check which tag fields the helper actually consumes. Accept `BaseTag` if it only uses common fields; otherwise load complete `Tag` records. Do not invent a `feeds` value or cast away the error.
- [x] In `src/components/feedEditor/FeedSyncButton.tsx:30`, align the result callback with `useAction`'s `string | undefined` contract. Test success, failure with a message and failure without one; the last case must still show an error.
- [x] Pin Node and Yarn versions, retain one lockfile and document the install command. Run `yarn install --frozen-lockfile`, `yarn build` and `yarn lint` from the frontend directory. Address any additional failures exposed after TypeScript passes.

## 2. Separate compilation from code generation

At baseline, `Syndicator.Models/Syndicator.Models.csproj` invoked `dotnet-typegen generate` and frontend lint with `--fix` during the build. The tool manifest under `syndicator-backend/.config/` did not declare TypeGen. The Visual Studio frontend project also failed to resolve .NET Framework 4.7.2 assemblies in the Linux build.

- [x] Remove the implicit generation and lint-fix steps. Pin a compatible generator in a repository-level tool manifest and provide a single explicit regeneration command using `Syndicator.Models/tgconfig.json`.
- [x] Keep generated files under `syndicator-frontend/src/models/` checked in. In CI, regenerate and fail on drift, including new untracked files. Normal compilation must not edit tracked files.
- [x] Provide a portable build entry point that builds the .NET projects and the Vite client separately. Preserve the Visual Studio workflow if useful; document whether the full `.sln` is supported on Linux.
- [ ] If trialing OpenAPI generation, compare nullable fields, string enums, dates and error responses against the current DTOs before replacing TypeGen. This trial does not block Phase 2.

## 3. Upgrade in small, testable groups

- [x] Pin the .NET 10 LTS SDK in `global.json`. Align the API, services, data, models, EF tooling and related packages. Check existing migrations and the `FeedStatuses` view on a disposable SQL Server database. Investigate unexpected schema differences before applying anything.
- [x] Treat `FeedSync/` separately: the old in-process Functions project cannot be modernized just by changing the target framework. If active, migrate it to an isolated worker or bring the Phase 2 scheduler replacement forward. If unused, explicitly remove it from the supported build and document its retirement. Do not leave a live timer without a replacement.
- [x] Resolve the restore warnings involving HtmlSanitizer, AngleSharp and Microsoft.Identity.Web. Add a regression fixture that verifies ordinary article formatting survives sanitization and disallowed markup is removed before display in `FeedItem.tsx`.
- [ ] Align TanStack Query and its devtools. Upgrade TypeScript, Vite and plugins together where required; update React, Ant Design and MSAL separately. Remove unused Create React App configuration. Check sign-in, routing, CSS modules and editor rendering after each group.

## 4. Make the build repeatable

- [x] Add a root README covering prerequisites, local SQL setup, migrations, Entra configuration names, development HTTPS, API/client startup, code generation and troubleshooting. Include example values only.
- [x] Add backend and frontend test runners with the regression cases above. Include a SQL-backed test proving one owner's reads and writes do not affect another owner's records.
- [x] Add CI for clean restore, compilation, frontend production build, lint, tests and generated-file drift. Keep deployment separate. Document how to run the same checks locally.

## Exit checklist

- [x] A second clean checkout passes the documented build and tests with no preinstalled TypeGen and no changes in `git status --short` afterward.
- [x] A deliberate DTO change causes the drift check to fail until regeneration.
- [ ] A developer can sign in locally, load feeds and display a fixture article. Record any live integration checks that still require a configured tenant separately from CI.
- [x] The supported build includes every deployed component, with no unresolved package compatibility warnings or unreviewed high-severity advisories.

## Verification record

December 26, 2026 — local implementation `9334af4`, fixture workflow `93e6024`. See [setup and commands](../../README.md).

- A second Linux worktree with empty .NET CLI home and NuGet package cache passed `./scripts/check.sh` with `TEST_SQL_SERVER` set. Both relational tests and eight Vitest cases passed, as did production compilation, lint and model comparison. `git status --short` was empty. Without a server, SQLite passed and the SQL Server test was explicitly skipped.
- A temporary new DTO caused `./scripts/models.sh --check` to exit 1, reporting a previously nonexistent output file and changed exports. Explicit regeneration restored a passing comparison. The probe was removed.
- EF's SQL Server comparison produced no table operations. The snapshot now includes the view mapping and ownership concurrency metadata. A separate view migration corrects inverted starred counts and selects one latest status on ties. Both legacy migrations and the correction ran on a disposable SQL Server 2022 database. SQLite uses its own migration history assembly.
- `yarn audit` and `dotnet list Syndicator.Tests package --vulnerable --include-transitive` reported no known vulnerabilities. TypeGen 7.0.1 targets .NET 10; the 8.x CLI targets .NET 11. No OpenAPI generation trial was undertaken.
- Chromium reached `/unread` and displayed Sign in over HTTP and HTTPS. Swagger returned 200 and the unauthenticated feeds endpoint returned 401. The client upgrade was verified as a combined stack, not with a separate live sign-in after each package group. Editor rendering, CSS and routing have automated smoke coverage. **Pending:** sign in against a configured tenant and read the fixture through the browser. No cloud deployment or hosted CI run was performed.
- The API-hosted worker replaces the Function in the supported build. Confirm the old timer is disabled at deployment. Distributed coordination, due times, retries and other [Phase 2](02-synchronization.md) features remain separate work.
