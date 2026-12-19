## Summary

The house and member IDs get their own types, `HouseId` and `MemberId`, so the compiler refuses one where the other is expected. Nothing changes for a user or in the database. It sets the pattern that `JobId` copies in #5.

## Acceptance criteria

### 1. The IDs are distinct types

- **Given** the code after this change
- **When** `House.Id` is `HouseId`, and `Member.Id` is `MemberId` and `Member.HouseId` is `HouseId`
- **Then** the `houseId` parameters of `IMemberRepository`, `MemberRepository` and `MemberSeeder` are `HouseId`, and passing a `MemberId` or a bare `Guid` where a `HouseId` is expected doesn't compile.

### 2. New IDs are unique

- **Given** a new house or member needs an ID
- **When** the code creates one (`MemberSeeder` and the house seeding in `StorageExtensions`)
- **Then** each ID wraps a fresh `Guid`, and two new IDs are never equal. One test per ID type proves this, each named for what it proves.

### 3. IDs round-trip through storage

- **Given** a house and a member stored in a real SQLite file
- **When** they are read back, including by `FindByEmailAsync` and `ListAsync` filtering on the house ID
- **Then** the IDs equal the ones stored, and the lookups find the same rows as before.

### 4. The stored format is unchanged

- **Given** a house and a member saved through the new types, whose IDs wrap known GUIDs (for example `3F2504E0-4F89-11D3-9A0C-0305E82C3301` for the house)
- **When** the `Houses.Id`, `Members.Id` and `Members.HouseId` columns are read as raw values
- **Then** each equals a fixed upper-case text literal written in the test for that GUID (such as `"3F2504E0-4F89-11D3-9A0C-0305E82C3301"`), not a value worked out by the code under test, and the column type of all three stays `TEXT`.

### 5. An existing database stays readable and unchanged

- **Given** a database created by applying the existing migrations to an empty SQLite file, with a house and a member inserted by raw SQL. SQLite holds these IDs as upper-case GUID text and compares text case-sensitively, so every ID in the raw SQL is upper case, as the app writes it today. A lower-case ID wouldn't be found.
- **When** the app's storage is started on that file and the member is looked up by the house ID
- **Then** the member is found, and its IDs equal the inserted ones. Reading the raw `Houses.Id`, `Members.Id` and `Members.HouseId` text after start-up, each still equals the fixed literal that was inserted, so no data change happened. The applied migrations are exactly the two existing ones (as `StorageTests` checks), so no new migration is needed.

### 6. EF Core sees no pending model changes

- **Given** the model with the new ID types and their conversions
- **When** it is compared with the migrations' model snapshot
- **Then** EF Core reports no pending model changes, and `HouseTodoListDbContextModelSnapshot.cs` is unchanged.

### 7. Behaviour is otherwise unchanged

- **Given** the existing unit, integration and architecture tests, updated only for the new types
- **When** they run
- **Then** they pass, including the rule that every member query stays inside one house (ADR 0005).

## Out of scope

- `JobId` and anything about jobs (#5).
- `IParsable` and JSON support for the new types; each is added when a feature first needs it.
- The analyser that refuses primitive `...Id` parameters.
- Any schema, column or migration change.
- A new package.

## Assumptions

1. Each type is a hand-written `readonly record struct` in Core wrapping a `Guid` in a `Value` property, with a `New()` factory that wraps `Guid.NewGuid()`. *(Confirmed by the owner.)*
2. The EF Core conversion is a `ValueConverter<HouseId, Guid>` (and the same for `MemberId`) in Adapters, registered on the properties in `HouseTodoListDbContext`, converting to `Guid` rather than to a string, so the SQLite provider keeps its own `Guid` storage format. *(Confirmed by the owner.)*
3. The foreign key and the `(HouseId, Email)` unique index keep working with the converter on both ends, so it is applied to the key and the foreign key. *(Confirmed by the owner.)*
4. `Program.cs` needs no change beyond what compiles, because `var` carries the new type. *(Confirmed by the owner.)*

## Open questions

None.

## Size

About 185 changed lines: production 55 (the two types, the converters and their registration, the changed signatures and the seeding), tests 115 (the existing tests changed for the new types, plus the scenarios 2 to 6), test infrastructure 15 (a raw-SQL reader and inserter), configuration and docs 0.

## Notes for the implementer

- Read ADR 0005 (every row and query is scoped to a house) and ADR 0002 (EF Core migrations). Core mustn't reference EF Core, so the converters live in Adapters (`ARCHITECTURE.md`).
- Code that changes: `House.cs`, `Member.cs`, `IMemberRepository.cs`, `MemberSeeder.cs`, `MemberRepository.cs`, `HouseTodoListDbContext.cs`, `StorageExtensions.cs` (line 50 builds the seeded house with `Guid.NewGuid()`), and the tests in `HouseMembershipTests`, `MemberSeederTests`, `ProgramTests`, `MemberStorageTests` and `StorageTests` (which asserts `Guid.Empty`).
- The production code in PR #156 is fine and shouldn't change; the review fixes below are all in the tests.
- Do not add a migration. For scenario 5, don't build on `StorageTests`: it uses `Migration.InitialDatabase` to roll back to an empty database, so it never holds existing rows. Instead apply the existing migrations, insert a house and a member with raw SQL (upper-case GUID text), start the app's storage on that file, then find the member by house ID. After start-up, also read the raw `Houses.Id`, `Members.Id` and `Members.HouseId` text and compare each with the inserted literal, and check the applied migrations are exactly the two existing ones, as `StorageTests` does. `AnExistingDatabaseIsReadableWithNoDataChange` currently reads back only the house's name, so it would pass if start-up rewrote the IDs or applied another migration.
- For scenario 4, compare with a fixed upper-case literal, not with `Guid.ToString()` or any other computed value. In `IdsAreStoredAsUpperCaseGuidTextInTextColumns`, check `typeof` for `Houses.Id` as well as `Members.Id` and `Members.HouseId`.
- For scenario 2, `NewHouseIdsAreNeverEqual` in `MemberSeederTests` also checks `MemberId`, and it tests the ID types, not the seeder. Split it into one test per type (for example one for `HouseId`, one for `MemberId`), each named for what it proves, and move them out of `MemberSeederTests` into a test class for the ID types. Keep the test names cited in the PR description's Scenarios list in step with the renamed tests.
- No existing test checks for pending model changes; scenario 6 adds one.
- Follow `CLAUDE.md`: PascalCase sentence test names, no underscores, hand-written fakes, blank lines between arrange, act and assert with no comments. Repository tests must keep checking that queries stay inside one house.
- No guardrail file needs to change.
