## Summary

Core and storage can rename an area of a house by the same rules as adding one, so that #247 can add the page. The area keeps its `AreaId`, so its jobs stay in it. No page, link or message text changes.

## Acceptance criteria

The rules behind every scenario, in this order:

1. The area is looked up first, as `EditJob` looks up its job. An area that the given house doesn't have, including another house's, is not found, whatever name was typed: empty, too long, kept for no area, taken or fine.
2. Then the new name is checked with `AreaName.Check` (trimmed; 1 to 100 characters; not "Whole house" in any case).
3. Then no *other* area of the same house may have that name, compared as `IAreaRepository` already describes (A to Z count as a to z, other characters as they are). An area never clashes with itself.

Not found is reported separately from the name's problems, as `EditJobResult.Found` does for jobs. `AreaProblem` gets no new member.

### 1. Rename an area

- **Given** house A has areas "Kitchen" and "Garden", and jobs assigned to "Kitchen"
- **When** "Kitchen" is renamed to "  Pantry  "
- **Then** the result is found and has no problem, and carries the area with its original `AreaId`, house and the name "Pantry"; listing house A gives "Garden" then "Pantry"; the jobs are still in that area (same `AreaId`)

### 2. A name that breaks the rules is refused

- **Given** house A has an area "Kitchen"
- **When** it is renamed to an empty or blank name, to a name of 101 characters after trimming, or to "whole HOUSE"
- **Then** the result is found and its problem is `NameEmpty`, `NameTooLong` or `NameKeptForNoArea` respectively, and the area is still called "Kitchen". A name of exactly 100 characters is accepted.

### 3. A name another area already has is refused

- **Given** house A has areas "Kitchen" and "Garden"
- **When** "Kitchen" is renamed to "Garden", or to "GARDEN"
- **Then** the result is found and its problem is `NameTaken`, and both areas keep their names. The repository reports this as a result, not an exception, when the unique index on house and name is what refuses it (SQLite error 2067); any other storage failure still throws.

### 4. An area may keep its own name or change only its case

- **Given** house A has an area "Garden"
- **When** it is renamed to "Garden", "garden" or " Garden "
- **Then** the result is found and has no problem, and the area is stored with the trimmed name as given ("Garden", "garden", "Garden")

### 5. An area that doesn't exist is not found, whatever the name

- **Given** house A has no area with a certain `AreaId`
- **When** a rename is asked for that id in house A, with a good name, or with a name that is empty, 101 characters long, "Whole house" or taken by another area of house A
- **Then** the result is not found (`Found` is false, no problem, no area) and nothing is stored
- **And** a rename with a good name gives the same result when the area goes between the lookup and the save

### 6. Another house's area is not found and not changed

- **Given** house B has an area "Shed"
- **When** house A asks to rename that area's `AreaId` to "Workshop", or to an empty name
- **Then** the result is not found, and house B's area is still "Shed"

### 7. Another house's names are never taken

- **Given** house B has an area "Garden", and house A has an area "Kitchen"
- **When** house A renames "Kitchen" to "Garden"
- **Then** the rename succeeds, and house B's "Garden" is unchanged

## Out of scope

- Any page, link or message text (#247), and deleting an area (#226).
- A special case for an existing area called "Whole house".
- A migration: the schema doesn't change.
- A new `AreaProblem` member.

## Assumptions

1. Core gets a `RenameArea` use case beside `AddArea`, taking the house, the area's id and the name, and returning a `RenameAreaResult` with `Found`, an `AreaProblem?` and the renamed `Area?`. #247 registers it, as the page that first uses it. *(Confirmed by the owner: not found is reported apart from the name's problems. Unconfirmed: the names, and leaving the registration to #247.)*
2. `RenameArea` finds the area with `IAreaRepository.ListAsync` for the house, so `IAreaRepository` gets no separate find method. *(Unconfirmed: the smallest change; the list is small.)*
3. `IAreaRepository` gains `RenameAsync(HouseId, AreaId, string name, ct)` returning a three-way outcome (renamed, not found, name taken), documented beside the existing name-comparison rule. The repository finds the area by id and house, so another house's area is not found there too, and an area gone since the lookup is reported as not found. `RenameArea` maps "not found" from it to `Found` false. *(Unconfirmed: a plain bool can't tell the two failures apart.)*
4. Saving under an area's own name needs no code of its own. *(Confirmed by the owner, in the issue.)*
5. The renamed area is returned with the stored (trimmed) name. *(Unconfirmed: #247 needs it to show the result.)*
6. When the name is valid but already belongs to another area of the house, `RenameArea` may rely on the repository's unique-index result rather than checking the list itself. *(Unconfirmed: one source of truth, and it also covers a name taken in the meantime.)*

## Open questions

None.

## Size

About 250 changed lines: production 60 (logic and wiring), tests 160, test infrastructure 30, configuration and docs 0. Seven scenarios at 20 lines each, and the storage tests named in the notes; production covers the use case, result type, interface method, outcome type and EF implementation.

## Notes for the implementer

- Follow `EditJob` (`src/HouseTodoList.Core/EditJob.cs`) for looking up first and for the `Found` flag on the result record, and `AddArea` (`AddArea.cs`) for the name check.
- The simplest rename in storage is one `ExecuteUpdateAsync` filtered by house and id, as `JobRepository` does: no row changed means not found. It reports a taken name differently from `AddAsync`: the `SqliteException` with `SqliteExtendedErrorCode` 2067 comes on its own, not inside a `DbUpdateException` (tried on this database, 2027-01-01). Setting `Name` on a loaded `Area` doesn't compile, because `Area` is a positional record.
- The Areas table uses the `NOCASE` collation and a unique index on house and name (`HouseTodoListDbContext`), so case-only changes of the area itself don't clash with itself.
- Every query is scoped to the house (ADR 0005). Repository tests must show that the rename and the uniqueness check stay inside one house (scenarios 6 and 7). For scenario 6, call `RenameAsync` itself with the other house's area: `RenameArea` looks the area up first, so a test through it never reaches the repository's own filter.
- A repository test must show that a storage failure other than the unique index still throws (scenario 3). A test-only trigger that aborts updates of `Areas` causes one: SQLite reports it as 1811.
- Extend `FakeAreaRepository` (`tests/HouseTodoList.UnitTests`) with the rename, comparing the new name with the house's other areas by the rule in `IAreaRepository`. It currently has `Added` and `TakenNames`. It also needs a way to lose an area once it has been listed, for scenario 5, as `RemoveWhenFound` does in `FakeJobRepository`.
- `AreaProblem`'s summary says "Why an area couldn't be added". Make it cover renaming too.
- Integration tests use a real SQLite file, in `HouseTodoList.IntegrationTests`. Scenario 1's jobs check belongs there.
- No guardrail file needs to change.
