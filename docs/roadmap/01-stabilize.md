# Phase 1 — Stabilize the build

[Roadmap](README.md) · Next: [Synchronization](02-synchronization.md)

**Outcome:** a contributor can build, test and start Syndicator using documented commands from a clean checkout. No live cloud credentials should be necessary to compile or run the automated checks.

## 1. Restore the frontend build

Start in `syndicator-frontend/`. At the assessment baseline, dependency installation with the frozen Yarn lockfile succeeded but `yarn build` stopped in TypeScript.

- [ ] In `src/components/feedEditor/FeedForm.tsx:55`, check which tag fields the helper actually consumes. Accept `BaseTag` if it only uses common fields; otherwise load complete `Tag` records. Do not invent a `feeds` value or cast away the error.
- [ ] In `src/components/feedEditor/FeedSyncButton.tsx:30`, align the result callback with `useAction`'s `string | undefined` contract. Test success, failure with a message and failure without one; the last case must still show an error.
- [ ] Pin Node and Yarn versions, retain one lockfile and document the install command. Run `yarn install --frozen-lockfile`, `yarn build` and `yarn lint` from the frontend directory. Address any additional failures exposed after TypeScript passes.

## 2. Separate compilation from code generation

`Syndicator.Models/Syndicator.Models.csproj` invokes `dotnet-typegen generate` and frontend lint with `--fix` during the build. The tool manifest under `syndicator-backend/.config/` does not declare TypeGen. The Visual Studio frontend project also failed to resolve .NET Framework 4.7.2 assemblies in the Linux build.

- [ ] Remove the implicit generation and lint-fix steps. Pin a compatible generator in a repository-level tool manifest and provide a single explicit regeneration command using `Syndicator.Models/tgconfig.json`.
- [ ] Keep generated files under `syndicator-frontend/src/models/` checked in. In CI, regenerate and fail on drift, including new untracked files. Normal compilation must not edit tracked files.
- [ ] Provide a portable build entry point that builds the .NET projects and the Vite client separately. Preserve the Visual Studio workflow if useful; document whether the full `.sln` is supported on Linux.
- [ ] If trialing OpenAPI generation, compare nullable fields, string enums, dates and error responses against the current DTOs before replacing TypeGen. This trial does not block Phase 2.

## 3. Upgrade in small, testable groups

- [ ] Pin the .NET 10 LTS SDK in `global.json`. Align the API, services, data, models, EF tooling and related packages. Check existing migrations and the `FeedStatuses` view on a disposable SQL Server database. Investigate unexpected schema differences before applying anything.
- [ ] Treat `FeedSync/` separately: the old in-process Functions project cannot be modernized just by changing the target framework. If active, migrate it to an isolated worker or bring the Phase 2 scheduler replacement forward. If unused, explicitly remove it from the supported build and document its retirement. Do not leave a live timer without a replacement.
- [ ] Resolve the restore warnings involving HtmlSanitizer, AngleSharp and Microsoft.Identity.Web. Add a regression fixture that verifies ordinary article formatting survives sanitization and disallowed markup is removed before display in `FeedItem.tsx`.
- [ ] Align TanStack Query and its devtools. Upgrade TypeScript, Vite and plugins together where required; update React, Ant Design and MSAL separately. Remove unused Create React App configuration. Check sign-in, routing, CSS modules and editor rendering after each group.

## 4. Make the build repeatable

- [ ] Add a root README covering prerequisites, local SQL setup, migrations, Entra configuration names, development HTTPS, API/client startup, code generation and troubleshooting. Include example values only.
- [ ] Add backend and frontend test runners with the regression cases above. Include a SQL-backed test proving one owner's reads and writes do not affect another owner's records.
- [ ] Add CI for clean restore, compilation, frontend production build, lint, tests and generated-file drift. Keep deployment separate. Document how to run the same checks locally.

## Exit checklist

- [ ] A second clean checkout passes the documented build and tests with no preinstalled TypeGen and no changes in `git status --short` afterward.
- [ ] A deliberate DTO change causes the drift check to fail until regeneration.
- [ ] A developer can sign in locally, load feeds and display a fixture article. Record any live integration checks that still require a configured tenant separately from CI.
- [ ] The supported build includes every deployed component, with no unresolved package compatibility warnings or unreviewed high-severity advisories.
