## Summary

The app can store the house's jobs in its SQLite database and read a house's jobs back, oldest first. Nothing a user can see changes. This is the storage slice that the page for adding and listing jobs (#5) builds on.

## Acceptance criteria

The rules these scenarios follow from:

- A job has an ID, a house, a title and a created time. The caller passes all four in, and the ID comes from `JobId.New()`.
- A house's job list holds only that house's jobs. Every job query is scoped to one house (ADR 0005).
- The list is ordered by created time, oldest first. Jobs with the same created time are ordered by ID, so the order is the same on every load.
- A stored job is read back exactly as it was added: the same ID, house and title, and the same created time to the tick (a tick is 100 nanoseconds, the finest precision `DateTimeOffset` has). A created time is read back as the same instant in UTC.
- The longest title is 200 characters. The limit is one named constant in Core, and the column's maximum length uses it.

### 1. A job is read back as it was added

- **Given** a house with no jobs
- **When** a job is added with a new ID, that house, the title "Fix the gutter" and a created time of 2026-12-06 15:49:09.1234567 UTC
- **Then** listing that house's jobs returns one job with that ID, that house, that title and that created time to the tick

### 2. Jobs are listed oldest first

- **Given** a house with three jobs added in the order created 2026-12-03, created 2026-12-01 and created 2026-12-02
- **When** the house's jobs are listed
- **Then** they come back in the order created 2026-12-01, 2026-12-02, 2026-12-03

### 3. Created times that differ by less than a second keep their order

- **Given** two jobs in one house created 2026-12-01 10:00:00.0000001 and 2026-12-01 10:00:00.0000002 UTC, the later one added first
- **When** the house's jobs are listed
- **Then** the earlier one comes first

### 4. Jobs with the same created time are ordered by ID

- **Given** three jobs in one house with the same created time, added in an order that differs from the order of their IDs
- **When** the house's jobs are listed, more than once
- **Then** they come back ordered by ID, the same on every load

### 5. A created time is ordered by the instant, whatever its offset

- **Given** two jobs in one house: the first created at 2026-12-01 12:00 +02:00 (10:00 UTC) and the second at 2026-12-01 10:30 +00:00
- **When** the house's jobs are listed
- **Then** the first comes first, because 10:00 UTC is earlier than 10:30 UTC

### 6. A house sees only its own jobs

- **Given** two houses, with two jobs in the first and one in the second
- **When** each house's jobs are listed
- **Then** the first house's list holds exactly its two jobs and the second's holds exactly its one

### 7. A house with no jobs has an empty list

- **Given** a house with no jobs, and another house that has jobs
- **When** the first house's jobs are listed
- **Then** the list is empty

### 8. Jobs survive a restart

- **Given** a job was added and the app's storage has been shut down
- **When** storage starts again on the same database file
- **Then** the job is listed with the same ID, house, title and created time, and the migrations are not applied a second time

### 9. A title of the longest length is stored whole

- **Given** a title of exactly 200 characters, of mixed ASCII and non-ASCII letters
- **When** a job with that title is added and listed
- **Then** the title comes back unchanged

### 10. A job needs an existing house

- **Given** a house ID that no house has
- **When** a job for it is added
- **Then** the add fails and no job is stored

### 11. The migration is reversible and the model matches it

- **Given** a database migrated to the latest migration
- **When** every migration is rolled back and reapplied
- **Then** the jobs table is gone after the rollback, the same three migrations are applied after the reapply, and EF Core reports no pending model changes

### 12. The database holds IDs as text and created times as sortable integers

- **Given** a stored job
- **When** its row is read with raw SQL
- **Then** its ID and house are upper-case GUID text, as for houses and members (see `IdStorageTests`), and its created time is a number whose order matches the order of the instants

### 13. Two new job IDs are never equal

- **Given** two job IDs made with `JobId.New()`
- **When** they are compared
- **Then** they are not equal

### 14. A job holds what it was created with

- **Given** a job ID, a house ID, the title "Fix the gutter" and a created time
- **When** a `Job` is created from them
- **Then** its ID, house, title and created time are those values, and `Job.TitleMaxLength` is 200

## Out of scope

- Any page, route or visible change.
- The use case that trims a title and refuses an empty or over-long one (#5). SQLite doesn't enforce the column length, so no scenario here adds a title longer than 200 characters.
- The description, the done flag, the completed time and the updated time. They arrive with the issues that use them.
- Finding one job, changing a job, deleting a job, and listing done jobs.
- `IParsable` on `JobId`.
- Wiring the repository into any page or endpoint.

## Assumptions

1. `JobId` is a `readonly record struct JobId(Guid Value)` with a static `New()`, written by hand in the shape of `HouseId`. *(Confirmed by the owner.)*
2. `Job` is a sealed record `Job(JobId Id, HouseId HouseId, string Title, DateTimeOffset Created)` in Core, with the title limit as a public constant `Job.TitleMaxLength = 200`. *(Confirmed by the owner.)*
3. `IJobRepository` has `AddAsync(Job, CancellationToken)` and `ListAsync(HouseId, CancellationToken)`, which returns `IReadOnlyList<Job>`, in the shape of `IMemberRepository`. *(Confirmed by the owner.)*
4. The created time is stored as an integer count of ticks of the UTC instant, which SQLite can sort. It is read back as a `DateTimeOffset` with a zero offset. The offset it was added with is not kept, since only the instant matters. *(Confirmed by the owner.)*
5. The table is `Jobs` and the migration is named `CreateJobs`. The job's house is a required foreign key to `Houses`, like `Members`. *(Confirmed by the owner.)*
6. No extra index is added. EF Core's own index on the house column is enough for a few hundred jobs. *(Confirmed by the owner.)*
7. The repository doesn't validate the title; Core's use case does that in #5. *(Confirmed by the owner.)*

## Open questions

None.

## Size

About 245 changed lines: production 105 (logic and wiring: `JobId`, `Job`, `IJobRepository`, `JobRepository`, the context mapping and converters, the registration, and the migration file), tests 120 (the unit tests for scenarios 13 and 14, the repository tests, and the updates to the existing migration-count, rollback and pending-changes tests), test infrastructure 20 (helpers for starting storage and building jobs in a new integration test class), configuration and docs 0.

## Notes for the implementer

- Follow ADR 0002 (SQLite with EF Core migrations) and ADR 0005 (every row has a house, every query is scoped to one). Core keeps no EF Core or SQLite references (ARCHITECTURE.md).
- Mirror `HouseId`, `Member` and `IMemberRepository` in Core, and `MemberRepository` and `HouseTodoListDbContext` in Adapters: the same ID converters, `AsNoTracking` reads and `HasConversion` use. Use `Job.TitleMaxLength` directly for the column's maximum length, with no second constant in Adapters.
- Register `IJobRepository` in `StorageExtensions.AddStorage` next to the other repositories. Take the time as an argument; never read the clock (CLAUDE.md).
- EF Core doesn't generate IDs for these types, so create a job with `JobId.New()`. A default ID would be stored as all zeros.
- SQLite's EF Core provider can't sort by `DateTimeOffset`. Use a value converter to UTC ticks (assumption 4) and order by it, then by ID, in the query.
- Generate the migration with the EF tooling, with `HouseTodoList.Adapters` as the startup project. It will also drop the two `ValueGeneratedOnAdd` lines for houses and members from the model snapshot; that is expected and harmless.
- `StorageTests` and `IdStorageTests` expect exactly two migrations (`20261206154909_CreateHouses`, `20261206173803_CreateMembers`), in `TheFirstStartCreatesTheDatabaseAndTheHouse`, `StartingAgainKeepsTheSameHouseAndMigration` and `AnExistingDatabaseIsReadableWithNoDataChange`. Update them to three; they are in the size estimate.
- Core coverage counts only from `HouseTodoList.UnitTests`. Scenario 13 is a new test in `IdTests`, beside `TwoNewMemberIdsAreNeverEqual`. Scenario 14 is a small new unit test that creates a `Job`.
- The repository tests (scenarios 1 to 10 and 12) go in `HouseTodoList.IntegrationTests`, against a real SQLite file in a temporary folder, like the existing ones. For scenario 11, extend `EveryMigrationRollsBackToAnEmptyDatabaseAndReapplies` and `TheModelHasNoPendingChangesAgainstTheMigrations` in `StorageTests` and `IdStorageTests` rather than writing new tests.
- Use no assertion or mocking library, name each test as a PascalCase sentence for the behaviour, and separate arrange, act and assert with blank lines and no comments. `HouseTodoList.ArchitectureTests` applies the typed ID rule: no `Guid` parameter or property named `id` or ending in `Id`.
- The repository tests must prove every query stays inside one house (scenarios 6 and 7).
- No guardrail file needs to change for this issue.
