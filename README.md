# JiraClone

Self-hosted internal agile project management platform. Public source repository; never commit organizational data, credentials or secrets.

## Engineering baseline
Angular + TypeScript, ASP.NET Core .NET 8 Web API, EF Core, SQLite initially with PostgreSQL planned. Modular monolith, Docker Compose, GitHub Actions. Original branding and UI.

## Backlog
- [ ] Sprint 00: runnable API and Angular shell, CI, architecture and contribution standards
- [ ] Sprint 01: secure identity, users, roles and permissions
- [ ] Sprint 02: projects, teams and membership
- [ ] Sprint 03: issues, epics, stories, bugs and subtasks
- [ ] Sprint 04: Kanban and workflow transitions
- [ ] Sprint 05: Scrum backlog and sprint planning
- [x] Sprint 06: comments, attachments and history
- [ ] Sprint 07: search and saved filters
- [ ] Sprint 08: dashboards and agile reports
- [ ] Sprint 09: notifications, audit and administration
- [ ] Sprint 10: security and regression tests
- [ ] Sprint 11: deployment and documentation
- [ ] Sprint 12: release candidate acceptance

## Definition of done
Implementation, tests, review, CI evidence and documentation. Never mark unverified work complete. No secrets, paid services, public deployment or unrelated repository changes. Keep engineering decisions and checkpoints in this repository.

## Engineering checkpoint — 2026-12-04

- CI [#37](https://github.com/darshan7318/JiraClone/actions/runs/47348692080) passed .NET Release compilation, existing API smoke tests and Angular production compilation at b56cc68.
- Sprint 05: sprint schema, lifecycle, backlog endpoints and Angular sprint management implemented. Interactive assignment and removal added in 944ae30; CI pending for that change.
- Planning uses server-authoritative backlog and sprint membership, refreshes both after changes and disables closed sprint mutations. Existing project authorization remains authoritative.
- Next: verify planning build, add dedicated issue and sprint regression coverage, then estimation and collaboration. Browser interaction, legacy database upgrade tests, formal migrations and role-specific sprint permissions remain open.
- Backlog checkboxes intentionally remain conservative until all acceptance evidence exists.

## Engineering checkpoint — 2026-12-05

- CI [#46](https://github.com/darshan7318/JiraClone/actions/runs/47413871889) passed Release compilation, API smoke tests (including comment regression additions at b782dbb), and Angular production build.
- Sprint 06: persistent comments and Angular discussion implemented; newest-first pagination added using parameterized SQLite SQL, pending CI. UTC timestamps and ID tie-breaker provide deterministic ordering.
- Next: verify ordering and pagination regression, then activity history and attachments. Author display, browser tests, formal migrations and release acceptance remain open.

- CI [#49](https://github.com/darshan7318/JiraClone/actions/runs/47442113513) verified chronological pagination at 14b10b8, including Release build, API smoke and Angular build. Author attribution now resolves current Identity usernames only for the authorized comment page; missing users show Former user. UI and regression assertion committed, CI pending. Usernames may be email addresses; visible only to authorized project readers. Next: verify attribution, then transactional issue activity history and attachments.

- CI [#55](https://github.com/darshan7318/JiraClone/actions/runs/47517444392) passed Release build, existing API smoke and Angular production build at bcaab8f. Status activity history and authorized paginated retrieval implemented. Dedicated regression tests added at 16b4fec; their CI remains pending. Next: verify tests, expand activity types, Angular timeline and attachments. No sprint acceptance claimed.

- CI [#56](https://github.com/darshan7318/JiraClone/actions/runs/47517846318) and [#57](https://github.com/darshan7318/JiraClone/actions/runs/47517858511) passed, verifying status activity regression coverage. Creation and field history implemented at 7b6709f; description changes record metadata only to avoid retaining old sensitive text. Updated regression coverage pending CI. Next: verify new tests, then activity timeline and attachments.

## Engineering checkpoint — 2026-12-06

- CI [#64](https://github.com/darshan7318/JiraClone/actions/runs/47562564241) completed successfully at `3d57abcc0dcb9a8918b062e2e48a1c3cba5ba77b`, including the assignment history and actor attribution regression commit. Angular timeline and actor resolution are present in this baseline.
- Sprint 06 remains open: Angular attachment management, browser interaction testing and acceptance evidence are outstanding.
- Attachment acceptance target: project-scoped access on every operation, CSRF protection for mutations, bounded upload and aggregate storage, safe download filenames, no inline execution, and regression tests for revoked membership and cross-project access. Backend upload, list, download and deletion are implemented.

- CI [#69](https://github.com/darshan7318/JiraClone/actions/runs/47646541644) passed Release compilation, API smoke tests and Angular production build at `10c10d1`. Deletion is restricted to the uploader with current membership or an administrator. Dedicated deletion, CSRF, cross-project, revoked membership and quota recovery assertions committed at `4d4563e`; their CI is pending. Physical deletion reclaims logical quota, not guaranteed secure erasure. Next: verify regression results, then Angular attachment management and activity integration. Sprint acceptance remains open.

## Engineering checkpoint — 2026-12-07

- CI [#74](https://github.com/darshan7318/JiraClone/actions/runs/47794960475) passed Release compilation, API smoke tests and Angular production build at `7af80b45`, including attachment activity regression assertions. Angular attachment management and transactional activity history are in this baseline.
- Authenticated session now exposes its own Identity ID (`57e937c`); Angular deletion controls and handler are restricted to uploader or administrator (`5cf2fc3`). Backend authorization remains authoritative, including membership revocation. CI [#77](https://github.com/darshan7318/JiraClone/actions/runs/47815396671) completed successfully at `46f9381`.
- Sprint 06 remains open: add browser acceptance coverage and review outstanding acceptance criteria. No sprint checkbox changed.

## Engineering checkpoint — 2026-12-09

- CI [#81](https://github.com/darshan7318/JiraClone/actions/runs/48191809724) passed at `08eeffd`, including .NET Release build, API smoke tests, Angular production build, Chromium installation and administrator browser collaboration regression. Ubuntu 24.04 runner pin verified.
- Member attachment ownership browser regression committed at `5dcfcc1`: isolated sessions, API fixture setup, non-owner delete control absent, own upload and deletion, administrator attachment preserved. CI verification pending. Backend remains authoritative. Sprint 06 stays open until verification and acceptance review.

- CI [#83](https://github.com/darshan7318/JiraClone/actions/runs/48200727677) failed: Release build, API smoke, Angular build, browser installation and administrator browser test passed; member browser test timed out. Source review found that the issue directory requires explicit project selection. Corrective test commit `8ac3aea` selects the assigned project, waits for the fixture issue and bounds browser actions to 10 seconds for actionable diagnostics. Correction CI pending; Sprint 06 remains open.

- CI [#85](https://github.com/darshan7318/JiraClone/actions/runs/48208520677/job/147978480237) at `4441dd8` verified successful Release build, API smoke tests, Angular build, browser tooling and browser collaboration regression steps. Reviewed both browser scenarios: administrator comment literal rendering, attachment upload/download/delete and history; member ownership controls and preservation of administrator attachment. Sprint 06 feature acceptance recorded; broader migration, security hardening and release acceptance remain separate gates. Sprint 07 next: project-scoped search with bounded pagination, authorization regression tests and user-owned saved filters. Earlier sprint checkboxes remain unchanged pending their own formal review.

- CI [#86](https://github.com/darshan7318/JiraClone/actions/runs/48224125624) succeeded at `e73d6f4` (Sprint 06 acceptance documentation). Sprint 07 started: project-scoped search endpoint (`dc51434`) supports literal case-sensitive title/description substring matching, status/priority/type filters, stable issue-number ordering and bounded pages (1–100 rows, zero-based page). Existing project/number index supports ordering; substring matching may scan the project. API regression assertions added at `25bcb8a`; CI pending. Next: verify search tests, add pagination boundary coverage, Angular search and user-owned saved filters. Sprint 07 remains open.

- CI [#89](https://github.com/darshan7318/JiraClone/actions/runs/48231925493/job/148057617269) at `80be164` passed Release build, API smoke (including search), Angular build and browser collaboration regression. Search boundary regression added at `fb2433c`: exact descending page order, hasMore transitions, empty page, non-vacuous literal percent matching, combined filters, cache policy and invalid bounds. New CI pending; offset pagination is deterministic for unchanged data, not a snapshot across concurrent mutations. Next: verify boundary tests, then Angular search and saved filters. Sprint 07 remains open.
