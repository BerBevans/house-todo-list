## Summary

A member can open an "Areas" page from the jobs page, add the areas of the house (such as "Bathroom 2" or "Garden") and see them listed in alphabetical order. This is the page for the rules (#224) and storage (#228) already built; giving a job an area, grouping, renaming and deleting come later.

## Acceptance criteria

The rules, in general terms:

- `/areas` shows the signed-in member's house's areas only (ADR 0005), in the order `IAreaRepository.ListAsync` returns them (alphabetical, which the repository guarantees). The page does not sort them again.
- A name is validated by `AddArea` (trimmed; 1 to 100 characters after trimming; not already in the house). The page adds nothing of its own to these rules.
- A refused add saves nothing, keeps in the field exactly what was posted (untrimmed, and empty if nothing was posted), shows one message about the field, and still lists the house's areas as they were.
- The messages are: `NameEmpty` gives "Enter a name.", `NameTooLong` gives "The name must be 100 characters or fewer.", `NameTaken` gives "There is already an area with that name."
- The message is a `<p id="Name-error" role="alert">` after the field, and the field has `aria-describedby="Name-error"` only while the message is shown.
- The jobs page `/` always has the "Areas" link, whatever jobs the house has.
- On a phone, the "Areas" and "Back to the jobs" links are at least 44px by 44px, and a long name with no spaces wraps instead of making the page scroll sideways.

### 1. The jobs page links to the areas page

- **Given** a signed-in member opens `/` and the house has open jobs, only done jobs, or no jobs at all
- **When** the page loads
- **Then** it has a link "Areas" to `/areas`, placed after the add-job form and before what follows it: the list of open jobs, the "No open jobs." paragraph (`id="no-open-jobs"`) or the "No jobs yet." paragraph
- **And** the add-job form still comes straight after the heading "Jobs"

### 2. A house with no areas

- **Given** the house has no areas
- **When** a member opens `/areas`
- **Then** the page has the heading "Areas" (`h1`), a text field labelled "Name" (`id="Name"`, empty), a button "Add area", and a link "Back to the jobs" to `/`
- **And** a paragraph `id="no-areas"` says "No areas yet." and there is no `ul` with `id="areas"`

### 3. Areas are listed in the repository's order, for this house only

- **Given** the house has the areas "Kitchen", "Bathroom 2" and "Garden", added to the repository in that order, and another house has "Attic"
- **When** a member opens `/areas`
- **Then** a `ul` with `id="areas"` has one `li` per area of the member's house, showing its name, in the order "Kitchen", "Bathroom 2", "Garden" (the order the repository returned, not sorted again)
- **And** "Attic" is not on the page, and there is no `id="no-areas"` paragraph

### 4. Adding an area

- **Given** the house has no areas
- **When** a member types "Bathroom 2" in "Name" and presses "Add area"
- **Then** the app saves the area and redirects to `/areas`
- **And** the reloaded page lists "Bathroom 2" and the "Name" field is empty

### 5. The name is trimmed

- **Given** the house has no areas
- **When** a member adds "  Garden  "
- **Then** the area saved and listed is "Garden"

### 6. An empty name is refused

- **Given** the house has no areas
- **When** a member adds a name that is empty, or only spaces ("   ")
- **Then** nothing is saved and the page shows "Enter a name." as `Name-error`
- **And** the "Name" field holds what was posted ("   " stays "   ") and has `aria-describedby="Name-error"`

### 7. A name over 100 characters is refused

- **Given** the house has no areas
- **When** a member adds a name of 101 "a" characters
- **Then** nothing is saved and the page shows "The name must be 100 characters or fewer." as `Name-error`
- **And** the field keeps the 101 characters and has `aria-describedby="Name-error"`
- **And** a name of 100 characters, with or without spaces around it, is added

### 8. A name the house already has is refused

- **Given** the house has the areas "Bathroom 2" and "Garden"
- **When** a member adds " Garden " (with spaces)
- **Then** nothing more is saved and the page shows "There is already an area with that name." as `Name-error`
- **And** the field holds " Garden " as posted and has `aria-describedby="Name-error"`
- **And** the `ul` with `id="areas"` still lists "Bathroom 2" and "Garden", with no `id="no-areas"` paragraph

### 9. A name taken at the same moment is a message, not an error

- **Given** the page was loaded when the house had no "Garden", and then someone else added "Garden"
- **When** a member adds "Garden"
- **Then** the response is the page (status 200, not an error status) showing "There is already an area with that name."
- **And** the field holds "Garden"

### 10. The page works on a phone

- **Given** a member opens `/areas` or `/`
- **When** the page is rendered
- **Then** the stylesheet makes the "Areas" and "Back to the jobs" links at least 44px high and 44px wide
- **And** the stylesheet lets the text of an area in the list wrap anywhere, so a 100-character name with no spaces doesn't widen the page

## Out of scope

- Renaming and deleting areas (#226), giving a job an area (#225), grouping the list by area (#9), and anything to do with jobs beyond the link.
- How names are compared and ordered, and keeping houses apart: these are rules of the repository (#228).
- Refusing non-members: `MembershipGateRules` already covers every page, so `/areas` needs no gate code of its own.
- A message after a successful add, and any area count or other detail.

## Assumptions

1. The page is `/areas`, reached by the link "Areas" on `/`; the Back link is "Back to the jobs". *(Confirmed by the owner.)*
2. The refused messages, `ul id="areas"` and `p id="no-areas"` are as stated above. *(Confirmed by the owner.)*
3. The field is `<input id="Name" name="Name" type="text" autocomplete="off">` with a `<label for="Name">Name</label>`, and the model property is `Name`, bound like `Title` on the jobs page (`ConvertEmptyStringToNull = false`). The message follows the jobs page: `<p id="Name-error" class="error" role="alert">`. *(Unconfirmed: copies the existing form pattern.)*
4. The "Areas" link goes after the add-job form and before the jobs list or its "No jobs yet." / "No open jobs." paragraph, always shown. *(Confirmed by the owner.)*
5. Class names and the stylesheet entries for the links and the wrapping are the implementer's choice, following the existing pages. *(Confirmed by the owner: class names stay the implementer's choice.)*
6. Six existing page tests pin the markup that follows the add-job form and need the link added: `ClearDoneJobsPageTests.cs:46`, `DeleteJobPageTests.cs:51`, `DoneJobPageTests.cs:54` and `:153`, and `UndoJobPageTests.cs:52` and `:144`. The assertions on `<main>\s*<h1>Jobs</h1>\s*<form` stay as they are, since they still hold. *(Confirmed by the owner.)*

## Open questions

None.

## Size

About 355 changed lines: production 115 (logic and wiring), tests 215, test infrastructure 20, configuration and docs 5.

Ten scenarios at 20 lines each is 200, plus about 15 lines for the six edited page tests and the stylesheet checks. The production figure covers `Areas.cshtml`, its model, the message mapping, the link on `/`, the stylesheet entries, the shared helper that replaces two private copies, and the `AddScoped<AddArea>` registration in `Program`. `IAreaRepository` is already registered by `StorageExtensions`. This is over 250 and under 400, so it relies on the owner's size approval.

## Notes for the implementer

- Follow `Index.cshtml` and `Index.cshtml.cs` for the form, the posted-value handling, `aria-describedby` and the way a model resolves the member's house (`HouseOfMemberAsync`), and `JobMessages` for where the three messages live (an `AreaMessages` class beside it).
- `AddArea`, `AddAreaResult`, `AreaProblem`, `AreaName` and `IAreaRepository` exist in Core. Register `AddArea` as scoped in `Program.BuildApp` next to `AddJob`; nothing else is added there. Keep the handler thin (ARCHITECTURE.md). On a refusal the page loads the house's areas again before showing the message.
- `NameTaken` in a race comes back from `AddArea` as that problem, because the repository's `AddAsync` returns false on a duplicate; do not catch exceptions in the page.
- `FakeAreaRepository.AddAsync` refuses only names in `TakenNames`; it doesn't look at the areas already added. For scenarios 8 and 9 the tests put "Garden" in `TakenNames`, and add the area too where it must be listed (scenario 8). For scenario 9, the name goes into `TakenNames` after the page is loaded and before the post.
- `FakeAreaRepository` lists in the order added, so the test for scenario 3 adds the areas out of alphabetical order and expects that same order back; it fails if the page sorts them. Real order is covered by `AreaStorageTests`.
- Write `@page "/areas"` in lower case. A bare `@page` in `Areas.cshtml` would redirect to `/Areas`.
- `HouseOfMemberAsync` is a private copy in `Index.cshtml.cs` and `EditJob.cshtml.cs`. This is the third page that needs it, so move it to one shared helper in Web and use it in all three.
- `EditJobPageTests` pins the whole `.job-edit, .cancel { … }` and `.job-title { … }` rules. Reuse a class or write a separate rule; don't add a selector to those two.
- Scenario 10's test must tie each rule to the element. Every page already contains `min-height: 44px` and `overflow-wrap: anywhere` for other classes, so check the class on each link and list item, and then that class's own rule. It is checked on the stylesheet text, as the existing test does for `form button { min-height: 44px;` (see `ClearDoneJobsPageTests`).
- Tests: model on `DeleteJobPageTests` and `AccessApp`, with the fake repository swapped in; sign in through the stub issuer. Blank lines between arrange, act and assert, and PascalCase sentence names.
- `ARCHITECTURE.md` and the `*.ArchitectureTests` are human-owned; no change is needed there.
