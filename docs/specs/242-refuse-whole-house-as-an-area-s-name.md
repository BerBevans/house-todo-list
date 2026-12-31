## Summary

"Whole house" can no longer be added as an area's name, in any mix of upper and lower case, so the job list and the "Area" dropdown, which use those words for jobs with no area, stay unambiguous. The rule lives in Core with the other rules for an area's name, so renaming (#243) will get it too. The words themselves are held once, in Core, and used wherever the pages show them.

## Acceptance criteria

The rule, stated in general terms: after trimming, an area's name must not equal "Whole house" when compared without regard to case (`StringComparison.OrdinalIgnoreCase`). Only the whole trimmed name is refused: a name that merely contains or extends the words, such as "Whole house extension", or has other spacing inside them, such as "Whole  house", is allowed. The check runs with the other name rules: empty is checked first, then length, then this one, so a name has at most one problem. A name that fails any name rule never reaches the repository. The problem is a new `AreaProblem.NameKeptForNoArea`.

### 1. "Whole house" is refused in Core

- **Given** a house with no areas
- **When** `AddArea` adds "Whole house"
- **Then** the result's problem is `NameKeptForNoArea` and it holds no area
- **And** the repository was not asked to add anything

### 2. Case and surrounding spaces make no difference

- **Given** a house with no areas
- **When** `AddArea` adds each of "whole house", "WHOLE HOUSE", "wHoLe HoUsE" and "  Whole house  "
- **Then** each result's problem is `NameKeptForNoArea` and holds no area
- **And** the repository was not asked to add anything

### 3. A name that only contains the words is added

- **Given** a house with no areas
- **When** `AddArea` adds each of "Whole house extension", "The whole house" and "Whole  house" (two spaces between the words)
- **Then** each result has no problem and holds an area with that name

### 4. The areas page refuses it with a message on the Name field

- **Given** a signed-in member on `/areas`, whose house has no areas
- **When** they type "whole HOUSE" in the "Name" field and press "Add area"
- **Then** the page shows the message "Whole house is kept for jobs with no area. Choose another name." in the paragraph `Name-error`, and the "Name" input's `aria-describedby` is `Name-error`
- **And** the "Name" field still holds "whole HOUSE"
- **And** no area was stored, so the page lists "No areas yet."

### 5. A different name is still added on the areas page

- **Given** a signed-in member on `/areas`
- **When** they add "Whole house extension"
- **Then** they are sent back to `/areas`, which lists "Whole house extension" and shows no message

### 6. An area that already has the name is left alone

- **Given** the house already holds an area named "Whole house" (stored without going through `AddArea`) and a job with no area and a job in that area
- **When** a member loads `/`
- **Then** the list still shows the group for the area "Whole house" after the group for jobs with no area, as `AnAreaNamedWholeHouseKeepsItsOwnGroupAfterTheJobsWithNoArea` in `JobsPageTests` already requires
- **And** `/areas` still lists it

### 7. The words are held once

- **Given** the source of `HouseTodoList.Core` and `HouseTodoList.Web`
- **When** the "Whole house" heading on `/`, the "Whole house" option of the "Area" dropdown on `/` and on the edit job page, and the refusal message are produced
- **Then** all of them use one constant in Core, and no other code or markup under `src` writes them out (comments may). The refusal message may build on it, and the pages show the same text as before.
- **And** the existing page tests prove the text is unchanged. That it's held once is for review to check, so no test scans the source.

## Out of scope

- Renaming an area (#243) and deleting one (#226).
- Renaming or removing an existing area named "Whole house", or any migration or clean-up of one.
- Refusing other look-alike names, such as "Whole-house" or "Wholehouse", and any rule on spacing inside the name.
- Changing how jobs with no area are shown or labelled.
- Editing `ARCHITECTURE.md`.

## Assumptions

1. The text is held as a public constant `Area.WholeHouseName` (`"Whole house"`) beside `Area.NameMaxLength`. *(Unconfirmed: the issue asks for one place in Core; this follows the existing constant.)*
2. The new problem is named `AreaProblem.NameKeptForNoArea`, and `AreaName.Check` returns it, so `AddArea` needs no change beyond what `Check` already feeds it. *(The first version said `NameReserved`, which analyser rule CA1700 refuses in an enum member's name, so the build used this one.)*
3. The message is "Whole house is kept for jobs with no area. Choose another name.", the one suggested on #226. It's shown the way the other name messages are, in `Name-error` tied to the field with `aria-describedby`. *(Unconfirmed: taken from the issue notes.)*
4. Comparison is ordinal and ignores case; no Unicode normalisation and no collapsing of inner spaces. *(Unconfirmed: the owner decided "any mix of upper and lower case, after trimming" and nothing more.)*
5. "Whole house" refused for any case and after trimming. *(Confirmed by the owner.)*
6. The pages keep showing exactly "Whole house" as before. *(Unconfirmed: the issue asks only to hold the words once.)*

## Open questions

None.

## Size

About 185 changed lines: production 35 (logic and wiring), tests 125, test infrastructure 10, configuration and docs 15.

The production figure covers the constant, the problem, the check, the message and replacing the three literals. Scenarios 2, 3 and 6 hold several cases, so they sit at the usual 20 lines each. The 15 for docs covers the XML comments.

## Notes for the implementer

- Rules for a name live in `AreaName.Check` (`src/HouseTodoList.Core/AreaName.cs`), which `AddArea` already calls. Add the check there so #243 gets it without repeating it. Update its XML comment, the one on `AreaNameCheck`'s `Problem` (it says "length rule") and the `AreaProblem` enum (with a comment like the others). Model on `docs/specs/224-add-the-rules-for-the-house-s-areas.md`.
- `AreaMessages.ForName` (`src/HouseTodoList.Web/AreaMessages.cs`) throws on an unknown problem, so it must handle `NameKeptForNoArea`; the page shows it through the existing `NameMessage` and `Name-error` in `Areas.cshtml`.
- The words are written out three times: the "Area" dropdown's option in `Pages/Index.cshtml` and in `Pages/EditJob.cshtml`, and the heading in `Pages/Index.cshtml.cs` (`GroupsOfJobsThatAre`). Replace all three with the Core constant. `IndexModel` and `EditJobModel` each have a property called `Area`, so the constant needs its namespace there. Core may not reference anything else (ARCHITECTURE.md).
- Existing tests: `AnAreaNamedWholeHouseKeepsItsOwnGroupAfterTheJobsWithNoArea` in `tests/HouseTodoList.UnitTests/JobsPageTests.Grouping.cs` already stores its area directly in the fake repository, so it needs no change and covers the first part of scenario 6. No test of `AddArea` or the areas page uses "Whole house" as an ordinary name.
- The real repository (`src/HouseTodoList.Adapters/AreaRepository.cs`) gets no rule, no change and no new integration test.
- Tests: hand-written fakes, PascalCase sentence names without underscores, scenarios 2 and 3 as `Theory`. The areas page tests go through the stub issuer as the other page tests do.
- No guardrail file needs changing.
