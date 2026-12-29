## Summary

Core gains the rules for adding an area of the house, such as "Bathroom 2" or "Garden": which names are allowed and which problem is reported when one isn't. Nothing is stored, no page changes and the app's behaviour is unchanged. Later issues (#228, #227) build the table and the page on these rules.

## Acceptance criteria

The rules, stated in general terms:

- An area belongs to one house and has a name and a new `AreaId` (a GUID with its own type).
- A name is trimmed. A missing (null) name counts as empty. After trimming, a name must be 1 to 100 characters, counted as a string's length.
- `AddArea` returns at most one problem: `NameEmpty`, `NameTooLong` or `NameTaken`. A name that fails the length rules never reaches the repository.
- `IAreaRepository.AddAsync` returns false when the house already has that name, and `AddArea` turns false into `NameTaken`. How names are compared, how areas are ordered and keeping houses apart are rules of the real repository (#228), which the interface's comments state; they aren't tested here.

### 1. A name makes an area of the house

- **Given** a house with no areas
- **When** `AddArea` adds "Bathroom 2" to that house
- **Then** the result has no problem and holds an area with that name, that house and a non-default `AreaId`
- **And** the repository was asked to add exactly that area

### 2. The name is trimmed

- **Given** a house with no areas
- **When** `AddArea` adds "  Garden  "
- **Then** the area's name, in the result and as given to the repository, is "Garden"

### 3. An empty name is refused

- **Given** a house with no areas
- **When** `AddArea` adds a name that is null, "" or "   "
- **Then** the result's problem is `NameEmpty` and it holds no area
- **And** the repository was not asked to add anything

### 4. A name of 101 characters is refused

- **Given** a house with no areas
- **When** `AddArea` adds a name of 101 "a" characters
- **Then** the result's problem is `NameTooLong` and it holds no area
- **And** the repository was not asked to add anything

### 5. A name of 100 characters is added, counted after trimming

- **Given** a house with no areas
- **When** `AddArea` adds a name of 100 "a" characters, once as it is and once with two spaces either side
- **Then** each result has no problem, and the area's name is the 100 characters without spaces

### 6. A name the house already has is refused

- **Given** the repository reports the name "Garden" as taken
- **When** `AddArea` adds " Garden "
- **Then** the result's problem is `NameTaken` and it holds no area

## Out of scope

- The `Areas` table, the real repository, migrations, registration of `AddArea` with the app (#228 and #227).
- Any page, link or message text.
- How names are compared (case, accents), ordering of areas and keeping houses apart (#228).
- Renaming and deleting areas, giving a job an area, and anything to do with jobs.
- A created time on the area.
- Editing `ARCHITECTURE.md`; the owner adds the new types.

## Assumptions

1. The new Core types are `Area` (`AreaId Id`, `HouseId HouseId`, `string Name`, with a public constant `NameMaxLength` of 100), `AreaId`, `AreaProblem`, `AddAreaResult` (`AreaProblem? Problem`, `Area? Area`), `AreaName` (the check, like `JobText`), `AddArea` and `IAreaRepository`. *(Unconfirmed: names follow the `Job` family, and the issue only fixes `AddArea`, `AreaId`, `IAreaRepository` and the problem names.)*
2. `AddArea.AddAsync(HouseId houseId, string? name, CancellationToken cancellationToken = default)` returns `Task<AddAreaResult>`. *(Unconfirmed: mirrors `AddJob.AddAsync`.)*
3. `IAreaRepository` has `Task<bool> AddAsync(Area area, CancellationToken)` and `Task<IReadOnlyList<Area>> ListAsync(HouseId, CancellationToken)`. `ListAsync` has no caller yet but the issue says the interface lists a house's areas. *(Unconfirmed: signatures follow `IJobRepository`.)*
4. `AddArea` takes no clock, since an area has no time. *(Unconfirmed: nothing in the issue needs one.)*
5. `AreaProblem` has no member for an invalid character; any characters are allowed. *(Unconfirmed: the issue lists only three problems.)*
6. The fake repository is `FakeAreaRepository` in UnitTests. It records the areas added, returns them from `ListAsync` and reports false for any name in a set the test gives it, and it needs no tests of its own. *(Unconfirmed: the issue says it needs only that.)*

## Open questions

None.

## Size

About 230 changed lines: production 85 (logic and wiring), tests 120, test infrastructure 25, configuration and docs 0.

Scenarios 3 and 5 each hold several cases, which uses the 20 lines per scenario already; the types are small and there is no wiring.

## Notes for the implementer

- Follow `AddJob`, `AddJobResult`, `JobText` (and `JobTextCheck`), `JobProblem`, `JobId` and `IJobRepository` in `src/HouseTodoList.Core`, including the XML comments. `Job.TitleMaxLength` is the model for `Area.NameMaxLength`.
- `AreaId` needs `New()` like `JobId`, with a test in `IdTests` like the others. Leave out `TryParse`: nothing reads an area's ID from text until #225. `TypedIdRules` forbids `int`, `long`, `Guid` or `string` parameters named `id` or ending in `Id`, so use `AreaId` and `HouseId` types.
- Core may reference nothing else in the solution (ARCHITECTURE.md). Don't register `AddArea` in `Program`; #227 does that.
- Tests: model on `AddJobTests` and `FakeJobRepository` in `tests/HouseTodoList.UnitTests`. Test names are PascalCase sentences without underscores; hand-written fakes only. Scenario 3 is a `Theory`. One test asserts that `Area.NameMaxLength` is 100.
- State these rules in the interface's XML comments; #228 implements and tests them. Names are compared by one rule, for uniqueness and for order: A to Z count as a to z, and every other character is compared as it is. `ListAsync` returns the house's areas in that order. `AddAsync` returns false only when that house already has the name; any other storage failure throws. Every query is scoped to one house (ADR 0005).
- `tests/HouseTodoList.ArchitectureTests` needs no change, and is human-owned.
- The owner adds the new types to `ARCHITECTURE.md`; the implementer can't edit it.
