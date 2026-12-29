## Summary

A job gets a stored priority of High, Medium or Low. A job with no priority given is Medium, and jobs stored before this change become Medium too. No page shows or sets a priority yet: this is the storage half of "prioritise jobs" from the Later scope in `docs/product.md`, so that #210 (the "Priority" dropdown, its checks, the text in the list and the styles) and #209 (change it on the edit page, order the list) can build on it.

## Acceptance criteria

The rules these scenarios follow from:

- A job has exactly one priority: High, Medium or Low, a `JobPriority` enum in Core numbered explicitly: High -1, Medium 0, Low 1.
- Medium is 0 on purpose, so that EF's "not set", the column's default and an unset value in code are all Medium. Do not use High 0, Medium 1, Low 2: with a column default, EF would then store a High job as Medium. Do not use 1, 2, 3 either: the build fails on an enum with no zero member (CA1008), and `.editorconfig` is a guardrail file. The enum carries a short comment saying this, so nobody tidies the numbers.
- A job's priority is Medium unless it is given one. A `Job` made without a priority, and a job added through `AddJob` (which takes no priority yet), are Medium.
- The priority is stored with the job as a not-null integer column `Priority` on `Jobs`, holding the numbers above. The column's default is Medium (0).
- Updating a job's title and description, marking it done and undoing that never change its priority.
- Nothing about a page changes, and no query changes: every query still stays inside one house (ADR 0005).

### 1. A new job is stored as Medium

- **Given** a signed-in member's house, and a job added through `AddJob` (or made with no priority)
- **When** the job is stored and read back through a new context
- **Then** its priority is Medium, and the stored column holds 0.

### 2. A job stored before the migration is Medium

- **Given** a real SQLite database migrated only as far as `AddJobDone`, holding a job inserted with SQL
- **When** the remaining migration is applied
- **Then** the job is read back with priority Medium, the stored column holds 0, and the job's other fields (id, house, title "Old job", created time, no description, not done) are the same as before.

### 3. High and Low are stored and read back

- **Given** a real SQLite database
- **When** a High job and a Low job are each stored and read back through a new context
- **Then** each has the priority it was set with, and the stored columns hold -1 for High and 1 for Low.

### 4. Editing keeps the priority

- **Given** an open job stored as High, and another stored as Low
- **When** each one's title and description are updated
- **Then** each job still has the priority it had, and the new title and description.

### 5. Marking done and undoing keep the priority

- **Given** an open job stored as High, and another stored as Low
- **When** each is marked done, and then reopened
- **Then** after each step the job has the priority it had.

### 6. The migration only adds the column

- **Given** a real SQLite database migrated to `AddJobDone`, with its tables, columns, indexes and foreign keys recorded from SQLite's `PRAGMA` calls (not the stored SQL text, which can change when the schema doesn't)
- **When** it is migrated to the new migration by name (not to the latest), and the same things are recorded again, and then it is rolled back to `AddJobDone` and recorded a third time
- **Then** the only difference after applying is one added column `Priority` on `Jobs`, of type integer, not null, default 0, and after rolling back the record matches the original. The existing migration tests (the applied list and counts, and rolling every migration back to an empty database and applying them again) pass with it.

## Out of scope

- Any change to a page: the add form, the list, the edit page and the styles. #210 adds the "Priority" dropdown, its checks and the priority text in the list.
- Changing a priority on the edit page, and ordering the list by priority (#209). The order stays as it is.
- A way to set a priority through `AddJob`, `UpdateAsync` or any other use case.
- Filtering or grouping by priority, more than three levels, or custom names.
- Any change to guardrail files.

## Assumptions

1. Three levels, High, Medium and Low, stored as an enum numbered explicitly: High -1, Medium 0, Low 1. *(Confirmed by the owner.)*
2. The default, and the value for jobs stored before, is Medium. *(Confirmed by the owner.)*
3. The migration adds one not-null integer column with Medium (0) as its default and nothing else; updating the model snapshot is expected. *(Confirmed by the owner.)*
4. Reading a job back through a new context shows that its priority is persisted. *(Confirmed by the owner.)*
5. The column is called `Priority`. *(Unconfirmed: matches the property and the other column names.)*
6. The migration is named `AddJobPriority`, so the test can migrate to it by name. *(Unconfirmed: follows `AddJobDone` and `AddJobDescription`.)*

## Open questions

None.

## Size

About 220 changed lines: production 40 (the `JobPriority` enum with its comment 12, `Job` 2, the context mapping with the default 2, the migration file 24), tests 150 (scenarios 1 to 5 at about 20 lines each, scenario 6 about 35 for the before, after and rolled-back comparison, scenario 2's extra checks, and updating the migration lists and counts in `StorageTests`, `JobStorageTests` and `IdStorageTests`), test infrastructure 30 (helpers to migrate a database to a named migration, to read the raw column, and to record tables, columns, indexes and foreign keys from `PRAGMA` calls), configuration and docs 0.

## Notes for the implementer

- Read ADR 0002 (migrations), ADR 0005 (house scope) and `docs/specs/167-add-a-description-to-a-job.md`, the closest precedent: an added column, its migration and the tests that assert the migration list.
- Existing code: `Job` in Core (add `JobPriority Priority = JobPriority.Medium` as a trailing optional parameter after `Done`, so existing `new Job(...)` calls compile), `HouseTodoListDbContext` (the `Jobs` mapping), `JobRepository` (its updates use `ExecuteUpdateAsync` setting only title, description or done, so priority is kept without a change) and `AddJob`, which needs no change.
- Number the enum explicitly: High -1, Medium 0, Low 1, with a short comment on the enum saying why Medium is 0 (see the rules above). Map the property with `HasDefaultValue(JobPriority.Medium)`, stored as an integer. The owner built and ran these numbers: all three are stored and read back correctly with only a column default, and High sorts first.
- Add one migration in Adapters: a not-null integer column on `Jobs` with default 0, and nothing else. Update the tests that assert the migration list and counts, as #167 did: `StorageTests` (the applied list and the count of 5 in `StartingAgainKeepsTheSameHouseAndMigration`), `JobStorageTests` (the count in `AJobSurvivesARestartWithoutReapplyingMigrations`) and `IdStorageTests.AnExistingDatabaseIsReadableWithNoDataChange`. `EveryMigrationRollsBackToAnEmptyDatabaseAndReapplies` must still pass.
- `JobStorageTests` already migrates to an earlier migration with `IMigrator.MigrateAsync` and inserts an old job with SQL (`AJobStoredBeforeTheDoneColumnIsOpen`, `AJobAddedBeforeTheDescriptionColumnIsListedWithNoDescription`); follow them for scenario 2 and share a helper rather than copying it a third time.
- Scenario 6 is the only test that would notice the migration doing more. Compare what `PRAGMA table_info`, `index_list`, `index_info` and `foreign_key_list` return for every table, not `sqlite_master.sql`. Take the table names from `sqlite_master`, leave out `__EFMigrationsHistory` rows (only the schema is compared) and `sqlite_` internal tables. A rollback may rebuild the table, so compare by name, not by `cid` or index order, where order isn't meaningful.
- Test scenarios 3 to 5 with High or Low, never Medium, because Medium is the default and would hide a reset. Read back through a new context so the value comes from the database, not the tracker. `AHouseSeesOnlyItsOwnJobs` already covers house scope, so add no scenario for it.
- No guardrail file or package needs to change.
