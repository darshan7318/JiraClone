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
- [ ] Sprint 06: comments, attachments and history
- [ ] Sprint 07: search and saved filters
- [ ] Sprint 08: dashboards and agile reports
- [ ] Sprint 09: notifications, audit and administration
- [ ] Sprint 10: security and regression tests
- [ ] Sprint 11: deployment and documentation
- [ ] Sprint 12: release candidate acceptance

## Definition of done
Implementation, tests, review, CI evidence and documentation. Never mark unverified work complete. No secrets, paid services, public deployment or unrelated repository changes. Keep engineering decisions and checkpoints in this repository.

## Engineering checkpoint

- CI [#30](https://github.com/darshan7318/JiraClone/actions/runs/47343243371) passed .NET Release build, authentication/project membership smoke tests and Angular production build.
- Implemented identity, project membership, issue CRUD (excluding deletion), and three-column Kanban with persisted status transitions. Browser and dedicated issue lifecycle tests remain open.
- Sprint 05 domain model introduced in `0e36d900824f7f086d473e24a2729acb611365e5`: project-scoped sprint membership, planned/active/closed states, one active sprint per project. CI verification pending.
- Next: additive schema upgrade, sprint lifecycle endpoints, backlog assignment and regression tests. Formal migrations, team management, contribution standards and acceptance review remain open; backlog checkboxes intentionally remain conservative.
