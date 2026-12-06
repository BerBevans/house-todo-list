## Summary

When the app starts it creates its SQLite database file if it is missing, applies the first migration (a `Houses` table only, with an id and a name) and makes sure exactly one house exists. Nothing user-visible changes; later features (members, jobs) get somewhere to store data, and `/healthz` keeps working.

## Acceptance criteria

### 1. First start creates the database and the house

- **Given** the configured database path points at a file that does not exist, in a folder that does
- **When** the app starts
- **Then** the file is created, the first migration is applied, and the `Houses` table holds exactly one row with a non-empty GUID id and the name "Our house"

### 2. Restart keeps the same house

- **Given** the app has started once and created its house
- **When** it starts again against the same database file
- **Then** no second migration is attempted, the `Houses` table still holds exactly one row, and its id and name are unchanged

### 3. Data survives a restart

- **Given** a database created by an earlier start, where the house's name has since been changed directly in the database to "Number 12"
- **When** the app starts again
- **Then** the existing house row is read back with the same id and the name "Number 12" (the seed does not overwrite or recreate it)

### 4. Health check still works with storage registered

- **Given** the app has started with a database path in a temporary folder
- **When** a client requests `GET /healthz`
- **Then** the response is 200 with the body `Healthy`

### 5. The house is available through a Core port

- **Given** a migrated and seeded database
- **When** the Core repository port for houses is asked for the house
- **Then** it returns the single `House` with the seeded id and name

### 6. Unusable database path stops the app

- **Given** the configured database path is in a folder that does not exist or cannot be written to
- **When** the app starts
- **Then** startup fails with an error that is logged, the app creates no folder, and it does not run without storage

### 7. Missing database path stops the app

- **Given** the configuration has no `Storage:DatabasePath` value (or it is empty)
- **When** the app starts
- **Then** startup fails with an error message that names the key `Storage:DatabasePath`, and no database file is created

### 8. Environment settings supply the path

- **Given** the Web project contains `appsettings.Production.json` with `Storage:DatabasePath` set to `/data/house-todo.db`, and `appsettings.Development.json` with it set to `house-todo.dev.db`
- **When** the app starts in the Production or Development environment
- **Then** it uses the matching path, and no other environment has a default path

### 9. Database files are not committed

- **Given** a developer has run the app in Development
- **When** they look at `git status`
- **Then** the created `*.db` file is ignored, because `*.db` is in `.gitignore`

### 10. Architecture rules still hold

- **Given** the new code
- **When** the architecture tests run
- **Then** they pass: Core has no EF Core reference, Adapters has no ASP.NET Core reference, and only `Program` in Web uses Adapters

### 11. Placeholders are gone

- **Given** the change is merged
- **When** the solution is searched
- **Then** `AdaptersPlaceholder`, `CorePlaceholder` and their tests no longer exist, and the solution builds and every test project still has at least one real test

## Out of scope

- `Members`, `Jobs`, seeding members from configuration, and any page or endpoint that shows the house or its name.
- Renaming a house, or any way to edit the name other than directly in the database.
- Authentication, the Access token and any other Web changes beyond calling the Adapters extensions from `Program.BuildApp`.
- Data Protection key storage, Litestream and any change to `deploy/` (see the notes).
- A house switcher, creating houses, or per-house settings (ADR 0005).
- `WebPlaceholder`: it stays, as this issue does not name it.
- Creating folders for the database, or any default database path.

## Assumptions

1. `House` in Core is a record with `Id` (GUID) and `Name` (string). *(Confirmed by the owner.)*
2. The database path comes from the configuration key `Storage:DatabasePath`, with no default. Production sets `/data/house-todo.db` in a Web `appsettings.Production.json` (`/data` is the only writable volume and `deploy/compose.yaml` has no variable for it). Development sets `house-todo.dev.db` in `appsettings.Development.json`. Missing or empty fails startup with a message naming the key. The app never creates folders. `*.db` is added to `.gitignore`. *(Confirmed by the owner.)*
3. Migrating and seeding run inside `Program.BuildApp`'s extension calls, before the app serves requests, so a failure stops startup. *(Unconfirmed: ADR 0002 says migrations apply at startup.)*
4. The seed adds a house only when the `Houses` table is empty, so it is safe to repeat. *(Unconfirmed: needed for restarts.)*
5. Package versions are those already approved in `Directory.Packages.props`; no new package is needed. *(Unconfirmed: checked against the allowlist.)*
6. The repository port is `IHouseRepository` in Core with a single read, returning the one house. Registered as scoped. *(Unconfirmed: nothing needs more yet.)*
7. Unit tests of `BuildApp` point `Storage:DatabasePath` at a temporary file (via command-line argument) or swap the repository for a fake, so they never write to the working directory. *(Unconfirmed: ARCHITECTURE.md says unit tests use fakes.)*
8. The seeded house is named "Our house", the column is required and limited to 200 characters. The name is fixed in code, not configuration. *(Confirmed by the owner.)*
9. The missing-key check lives in the Adapters registration extension, which takes the path as a parameter; `Program.BuildApp` reads the key and passes it on, so the error is raised once and Web needs no storage knowledge. *(Unconfirmed: keeps the rule in one place.)*

## Open questions

None.

## Size

About 250 changed lines: migration and entity configuration ~75, `DbContext`, repository and registration/migrate/seed extensions ~75, Core `House` and port ~15, `Program`, appsettings files and `.gitignore` ~15, integration tests ~55, unit test adjustments and deletions ~15. Designer and model snapshot files are excluded. This is at the limit; if the migration file comes out larger, say so in the PR.

## Notes for the implementer

- Follow ADR 0002 (migrations applied at startup, extension methods in Adapters, real SQLite file in a temporary folder for tests) and ADR 0005 (GUID ids; the repository, not callers, owns house scoping).
- `src/HouseTodoList.Web/Program.cs`: `BuildApp` currently only adds health checks and maps `/healthz`. Keep `HealthPath`, and keep the call pattern `BuildApp(args)` that `tests/HouseTodoList.UnitTests/ProgramTests.cs` uses. Its two tests run with `--environment Testing` and never set a database path, so with no default they would now fail on the missing key; update them to pass a temporary path.
- Web has no `appsettings*.json` files yet; add the Production and Development ones, and make sure they are copied to the output and the published image (the Web SDK does this by default).
- A relative SQLite path resolves against the process's current directory, not necessarily the project folder. `dotnet run` from the Web folder works; if you want it to hold wherever it is run, resolve relative paths against the content root in `Program`, and say so in the PR.
- The Dockerfile uses a read-only root filesystem (compose `read_only: true`); `/data` is the only writable place and is owned by UID 1654. `WORKDIR /app` is not writable, which is why production needs its own path. `deploy/` is human-owned; list any Compose change you think is needed in the PR for the owner.
- The Dockerfile restores only the three product projects with their lock files, so update `packages.lock.json` files where references change.
- `tests/HouseTodoList.ArchitectureTests/DependencyRules.cs` forbids EF Core and SQLite namespaces in Core and Web, and ASP.NET Core in Adapters. Registration extension methods in Adapters therefore extend `IServiceCollection` (from `Microsoft.Extensions.DependencyInjection`, not ASP.NET Core) and take a path, not `WebApplication`. Check that `Microsoft.Extensions.*` namespaces are not caught by the rules.
- SQLite creates a missing file but not a missing folder; do not add folder creation. Make sure the failure for criterion 6 is logged, not swallowed.
- Delete `AdaptersPlaceholder`, `CorePlaceholder`, and `tests/HouseTodoList.IntegrationTests/PlaceholderTests.cs`, plus any Core/Adapters placeholder test in `tests/HouseTodoList.UnitTests/PlaceholderTests.cs`. Leave the `WebPlaceholder` test if it covers Web.
- Include a repository test that the single house is returned, per ADR 0005.
