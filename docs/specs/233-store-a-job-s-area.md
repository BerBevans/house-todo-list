## Summary

A job can be stored with an area of its house, or with none, which means the whole house. Every job already stored keeps all its data and has no area. No page changes: choosing an area comes in #234 and #225.

## Acceptance criteria

The rules, stated in general terms:

- A job has an optional `AreaId`. Null means the whole house, and a job made without one has none.
- The `Jobs` table gets a nullable `AreaId` column that references `Areas (Id)` with `ON DELETE SET NULL`, and an index named `IX_Jobs_AreaId` on it.
- A job's area is read back exactly as stored, through `ListAsync` and `FindAsync`, which stay scoped to one house.
- Deleting an area sets `AreaId` to null on every job that used it, open or done, and changes nothing else about those jobs or any other job.
- The database refuses a job whose `AreaId` is not the ID of an existing area. It can't tell whether the area belongs to the job's house; that rule comes in #234.
- Editing a job, marking it done and undoing that never change its area. `IJobRepository` doesn't change.
- The migration never rebuilds the `Jobs` table, applied (`Up`) or rolled back (`Down`): both are hand-written SQL, so existing rows and the column defaults on `Done` and `Priority` stay as they are.

### 1. Jobs stored before this change are kept whole

- **Given** a database migrated only up to the migration before this one, holding an open job and a done job that have descriptions, one job of each priority (High, Medium, Low), and a job inserted with only the columns that have no default, so `Done` and `Priority` hold their defaults
- **When** the app's storage starts and applies the migration
- **Then** every one of those jobs is still there, with the same ID, house, title, created time, description, done flag and priority, and each has no area
- **And** a job inserted afterwards without `Done` or `Priority` gets `Done` false and `Priority` Medium (the column defaults)

### 2. The migration adds the column, the foreign key and the index, and rolls back cleanly

- **Given** a database migrated up to the migration before this one, holding an open and a done job, at least one of them High with a description
- **When** the migration is applied, one of the jobs is given an area, and the migration is then rolled back
- **Then** after applying, the schema differs from before only by: column `Jobs.AreaId` of type TEXT that allows null with no default, a foreign key from `Jobs.AreaId` to `Areas.Id` whose delete rule is `SET NULL`, and an index `IX_Jobs_AreaId` on `Jobs.AreaId`
- **And** after rolling back, the schema equals the schema before, including the default on `Done`, and both jobs are still there with every other field unchanged

### 3. A job's area is read back

- **Given** two houses, an area in each, and jobs: one in house A with house A's area, one in house A with no area, and one in house B with house B's area
- **When** house A lists its jobs and finds each of its two jobs by ID
- **Then** the job with an area has that area's ID, and the job without has none, in both the list and the finds
- **And** house A's list holds only its two jobs, and house B's list holds only its own, with its own area

### 4. Deleting an area sends its jobs back to the whole house

- **Given** an area "Garden" with an open job and a done job, another area "Shed" with a job, and a job with no area
- **When** the "Garden" area is deleted from the database
- **Then** the open job and the done job are still stored, with no area and every other field unchanged
- **And** the "Shed" job still has the "Shed" area, and the job with no area is unchanged

### 5. An area that doesn't exist is refused

- **Given** a stored house, and no area anywhere with the ID `X`
- **When** the repository adds a job for that house whose area ID is `X`
- **Then** the add throws a `DbUpdateException` from the foreign key
- **And** the job is not stored

### 6. Editing and marking done keep the area

- **Given** an open job with an area
- **When** its title and description are edited (with and without a priority), it is marked done, and then it is reopened
- **Then** after each step the job's area is the same as at the start

## Out of scope

- Any form, page, link or message: choosing an area when adding a job (#234), changing it when editing (#225), grouping the list (#9).
- Deleting areas in the app (#226): the tests delete with SQL.
- Checking that an area belongs to the job's house (#234, in Core).
- Any change to `IJobRepository`, `AddJob` or `EditJob`.
- Editing `ARCHITECTURE.md`: the owner updates it in a separate PR once this is live.

## Assumptions

1. The migration is named `AddJobArea`. *(Unconfirmed: follows `AddJobPriority`.)*
2. `Job` gets a last parameter `AreaId? AreaId = null`, so every existing call and test that builds a `Job` still compiles. *(Unconfirmed: follows how `Priority` was added.)*
3. The context maps `AreaId` with the existing `AreaIdConverter`, a foreign key to `Area` with `OnDelete(DeleteBehavior.SetNull)`, and an index. The snapshot and the designer file match. *(Confirmed by the owner, in the issue.)*
4. `Up` is `ALTER TABLE "Jobs" ADD COLUMN "AreaId" TEXT NULL REFERENCES "Areas" ("Id") ON DELETE SET NULL;` then `CREATE INDEX "IX_Jobs_AreaId" ON "Jobs" ("AreaId");`. *(Confirmed by the owner, in the issue.)*
5. `Down` is `DROP INDEX "IX_Jobs_AreaId";` then `ALTER TABLE "Jobs" DROP COLUMN "AreaId";`. *(Confirmed by the owner, in the issue. Tried on the SQLite the app ships with, 3.54.0: SQLite allows it because the foreign key is written on the column itself, and the table's definition comes back exactly as it was.)*
6. SQLite foreign key enforcement is on for the app's connections, as the existing `Jobs` to `Houses` test relies on. *(Unconfirmed: `AJobForAHouseThatDoesNotExistCannotBeStored` already passes.)*

## Open questions

None.

## Size

About 220 changed lines: production 40 (logic and wiring), tests 160, test infrastructure 15, configuration and docs 5.

Production counts the migration file (about 25), the `Job` parameter and the context mapping; the designer and snapshot are not counted. The tests are six scenarios at about 25 lines each, plus the check on the model and the small edits to the existing tests that pin the migration list. Test infrastructure is a helper to build an old database and insert areas and jobs with SQL.

## Notes for the implementer

- ADR 0002 (migrations) and ADR 0005 (house scope). Repository tests keep every query inside one house (scenario 3).
- `Job` is in `src/HouseTodoList.Core/Job.cs`; `AreaId` already exists in Core (spec 228). The mapping goes in `HouseTodoListDbContext.OnModelCreating`'s `Job` block, using `AreaIdConverter`; add `OnDelete(DeleteBehavior.SetNull)` to the relationship, and an index on `AreaId`. `JobRepository` needs no change: `ListAsync` and `FindAsync` read the new column through the entity, and `UpdateAsync`, `MarkDoneAsync` and `ReopenAsync` use `ExecuteUpdateAsync`, so they don't touch it.
- If `Down` fails in the rollback test, stop and say so. Don't rebuild `Jobs` instead.
- Generate the migration with the EF tooling to get the designer file and snapshot, then replace the generated `Up` and `Down` with the hand-written SQL, as `AddJobPriority`'s `Down` already is (`src/HouseTodoList.Adapters/Migrations/20261229133100_AddJobPriority.cs`). EF's own version rebuilds `Jobs`, drops the old table with foreign keys switched off and loses the default on `Done`: don't ship that. There are no backups.
- The latest migration is now `20261230090932_CreateAreas`. Name each place that pins the list or count of applied migrations, and add the new one: `StorageTests.cs` (the list in `TheFirstStartCreatesTheDatabaseAndTheHouse`, and the count 7 in `StartingAgainKeepsTheSameHouseAndMigration`), `JobStorageTests.cs` (the count 7 in `AJobSurvivesARestartWithoutReapplyingMigrations`) and `IdStorageTests.cs` (the list in `AnExistingDatabaseIsReadableWithNoDataChange`).
- Put the new tests in a new `JobStorageTests.Area.cs` partial, modelled on `JobStorageTests.Priority.cs`: scenario 2 follows `ThePriorityMigrationOnlyAddsTheColumnAndRollingItBackRemovesIt` (migrate by name, with `SchemaRecord` and `IMigrator`, going from `CreateAreas` to `AddJobArea` and back), and scenario 1 uses `ReplaceWithAnOldJobAtAsync("CreateAreas")`, extended or complemented to insert the open, done, High, Medium and Low jobs with SQL. `SchemaRecord` already reports foreign keys with their delete rule, and indexes, so it needs no change. Check that the "before" and "after" record the same for every other table.
- `TheModelHasNoPendingChangesAgainstTheMigrations` compares only the model with the snapshot, so it can't catch a missing index or delete rule. Scenarios 2 and 4 catch one missing from the SQL, but not one missing from the model, which a later EF rebuild of `Jobs` would then drop. So also assert on `db.Model` that `Job.AreaId` references `Area` with `DeleteBehavior.SetNull` and has the index `IX_Jobs_AreaId`.
- Insert areas in tests through `IAreaRepository` or SQL, and delete them with SQL (there's no delete in the app yet).
- Test names are PascalCase sentences without underscores; no mocking or assertion library; blank lines separate arrange, act and assert with no comments (CLAUDE.md).
