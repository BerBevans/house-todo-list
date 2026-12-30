## Summary

The app stores the areas of each house in a new `Areas` table. Names are unique within a house, compared without regard to A to Z case, and a house's areas come back in name order. No page changes: #227 adds the page and registers `AddArea`.

## Acceptance criteria

The rules, stated in general terms:

- An area is stored with its `Id`, its `HouseId` and its `Name`. A stored name is read back exactly as it was given.
- Names are compared by one rule, for uniqueness and for sorting: A to Z count as a to z, and every other character is compared as it is (SQLite's `NOCASE`). So "Garden" and "GARDEN" clash, and "Études" and "études" don't.
- `ListAsync(house)` returns that house's areas in that order, and never another house's.
- `AddAsync(area)` returns true when it stores the area, and false when the area's house already has a name that clashes by the rule above. Another house's areas never count as taken.
- A unique index on house and name backs the check. Only that index's violation means taken: every other storage failure, such as a house that doesn't exist, still throws.

### 1. An added area is stored and listed

- **Given** a house with no areas
- **When** the repository adds an area "Bathroom 2" with a new `AreaId`, and then lists the house's areas
- **Then** the add returns true
- **And** the list holds one area equal to the one added (same ID, house and name)

### 2. A name that differs only in A to Z case is taken

- **Given** the house has an area "Garden"
- **When** one repository adds "GARDEN", then "garden", then "Shed"
- **Then** the first two adds return false and the third returns true, so a refused add doesn't affect a later one
- **And** the list holds only "Garden" and "Shed"

### 3. Other characters are compared as they are

- **Given** the house has an area "Études"
- **When** the repository adds "études"
- **Then** the add returns true
- **And** the list holds both names

### 4. Areas are listed by name, A to Z folded to lower case

- **Given** a house where "Zebra room", "attic" and "_Shed" were added in that order
- **When** the repository lists the house's areas
- **Then** the names come back as "_Shed", "attic", "Zebra room"

### 5. Houses are kept apart

- **Given** two houses, and house A has an area "Garden"
- **When** the repository adds "Garden" to house B, and then lists each house's areas
- **Then** the add to house B returns true, because house A's names never count as taken
- **And** house A's list holds only its own "Garden", and house B's holds only its own, each with its own ID and house

### 6. A second add of the same name is reported as taken, not thrown

- **Given** two repositories on the same database and a house with no "Pantry"
- **When** both add "Pantry" with different IDs, and the first is stored just before the second saves
- **Then** the first returns true and the second returns false without throwing
- **And** the house has exactly one "Pantry"

### 7. Any other storage failure still throws

- **Given** a house ID that has no row in `Houses`
- **When** the repository adds an area to that house
- **Then** the add throws and does not return false
- **And** nothing is stored

### 8. The migration adds only the `Areas` table

- **Given** a database migrated up to the migration before this one
- **When** the migrations are applied
- **Then** the database has an `Areas` table with columns `Id`, `HouseId` and `Name`, and it differs from before in no other table
- **And** `Areas` has a unique index on `HouseId` and `Name`, `Name` has the `NOCASE` collation, and `HouseId` is a foreign key to `Houses`
- **And** rolling every migration back removes the table and applying them again restores it

### 9. An area survives a restart

- **Given** an area was added and the app's storage was started again on the same file
- **When** the house's areas are listed
- **Then** the area is still there, and the migration was not applied a second time

## Out of scope

- Any page, link or message text; registering `AddArea` in `Program` (#227).
- Renaming and deleting areas.
- Anything to do with jobs, including a job's area.
- A created time on the area.
- Editing `ARCHITECTURE.md`: the owner adds the `Areas` table.

## Assumptions

1. The repository is `AreaRepository` in `HouseTodoList.Adapters`, with a `DbSet<Area> Areas` on the context. *(Unconfirmed: follows `JobRepository` and `MemberRepository`.)*
2. `Name` is required and has `HasMaxLength(Area.NameMaxLength)`, like `Job.Title`. SQLite doesn't enforce the length; `AddArea` does. *(Unconfirmed: mirrors `Jobs`.)*
3. The foreign key to `Houses` cascades on delete, like `Jobs` and `Members`. *(Unconfirmed: same as the other house tables.)*
4. The migration is named `CreateAreas`. *(Unconfirmed: follows `CreateJobs`.)*
5. Scenario 6 stands for two adds arriving together. The second must hit the unique index, so the check can't rely on a read before the write. *(Unconfirmed: the issue gives the behaviour, not the test.)*

## Open questions

None.

## Size

About 320 changed lines: production 95 (logic and wiring), tests 205, test infrastructure 15, configuration and docs 5.

The estimate is above 250, so it relies on the size approval on this issue (up to 400). Production counts the migration file, the context mapping, the repository and its registration; the Designer and model snapshot are not counted. The tests are nine scenarios at about 22 lines each, plus the edits to the three tests that pin the migration list.

## Notes for the implementer

- ADR 0002 (migrations) and ADR 0005 (house scope): every query takes the house, and repository tests check it (scenario 5).
- Follow `Members.Email` in `HouseTodoListDbContext`: `UseCollation("NOCASE")` and a unique index on house and name. Add an `AreaId` value converter like `JobIdConverter`. Generate the migration with the EF tooling; `HouseTodoList.Adapters` is the startup project.
- Register `IAreaRepository` in `StorageExtensions.AddStorage` as scoped, like the others.
- `AddAsync` returns false only for the unique index on `HouseId` and `Name`: catch the `DbUpdateException` whose inner `SqliteException` has extended error code 2067 (unique constraint), not 1555 (primary key) or 787 (foreign key). Anything else, including a missing house, rethrows. A false return must leave the context clean so a later call on it isn't affected.
- `ListAsync` orders by name using the column's `NOCASE` collation, with `AsNoTracking`, like `JobRepository`. It needs no second sort key: the unique index rules out ties within a house.
- Scenario 6's test must fail for a repository that reads first and doesn't handle the index. Give the second repository a context built in the test with a `SaveChangesInterceptor` that calls the first repository's `AddAsync`, on its own context, just before the second saves.
- `SchemaRecord` doesn't report collations. For scenario 8, read the `Areas` table's SQL from `sqlite_master` to check `NOCASE`. Migrate to `CreateAreas` by name, not to the latest, so that later migrations don't break the test: `ThePriorityMigrationOnlyAddsTheColumnAndRollingItBackRemovesIt` in `JobStorageTests.Priority.cs` is the model.
- Tests that pin the migration list or count and so change: `StorageTests.cs` (the list and the count of 6), `IdStorageTests.cs` (the list) and `JobStorageTests.cs` (the count of 6). Add `AreaStorageTests` in `tests/HouseTodoList.IntegrationTests`, modelled on `MemberStorageTests` (its `RunAsync` helper and second-house setup), and use `SchemaRecord` for scenario 8. `TheModelHasNoPendingChangesAgainstTheMigrations` must still pass.
- `Area`, `AreaId`, `AddArea` and `IAreaRepository` already exist in Core (spec 224); don't change them. The interface comments already state these rules.
- Test names are PascalCase sentences without underscores; no mocking or assertion library.
- The owner adds the new table to `ARCHITECTURE.md`; the implementer can't edit it.
