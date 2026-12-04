# Local development
Install .NET 8 SDK and Node 22. Run `dotnet run --project src/JiraClone.Api --urls http://localhost:5080` from the root. In another terminal enter src/web, run npm install and npm start. Open http://localhost:4200.

Initial shell only; no authentication or real issue data. Do not deploy publicly. CI must pass before sprint completion. Generate and commit npm lockfile and migrate to npm ci in the next cycle.
