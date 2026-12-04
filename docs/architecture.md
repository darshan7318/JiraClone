# Architecture decisions

- Modular monolith, Angular standalone components and ASP.NET Core 8.
- SQLite EF Core persistence with ASP.NET Core Identity schema. No automatic database creation yet: migrations and provisioning must precede feature endpoints.
- Authentication services registered; no public registration or login endpoints yet. Next cycle adds administrator provisioning, secure cookie settings, CSRF protection and authorization tests.
- CI run 1 passed backend build, health smoke test and Angular build at 7e7d408. Subsequent changes require fresh CI evidence.
- EF packages currently use 8.0 patch floating versions; pin resolved versions and lock dependencies before release.
