## Summary

An owner can choose an area from a dropdown on the add form at `/`, or leave the job with the house as a whole. The chosen area is stored on the new job (#233). A posted area that isn't one of the house's own areas is refused with a message and nothing is saved. The check and its message are built so that the edit form (#225) can reuse them unchanged.

## Acceptance criteria

The rules these scenarios follow from:

- The add form on `/` has a dropdown labelled "Area": `<label for="Area">Area</label>` and a `<select>` with `id="Area"` and `name="Area"`. It comes after the "Priority" dropdown and its message, if any, and before the "Add job" button.
- Its first option is "Whole house", with an empty value. After it come the options for the house's areas, in the order `IAreaRepository.ListAsync` gives (by name, A to Z counting as a to z). Each of those options shows the area's name and has the area's ID as its value, written as `AreaId.Value.ToString()` (lower case, hyphenated).
- The options are the areas of the signed-in member's house only, never another house's.
- A job takes the area posted. An empty `Area`, or a form with no `Area` field at all, means the whole house, so the job has no area.
- A posted `Area` is valid only when it is empty, or is exactly, character for character, the value of one of the options. Anything else is refused and nothing is saved. That includes the ID of another house's area, an ID no area has, text that isn't an ID, white space, an area's ID in upper case, an area's ID with braces or without hyphens, and an area's ID with a space before or after it. Core compares the posted text with the option values as text. It does not parse it with `JobId.TryParse` or `Guid.Parse`, which accept other spellings of the same ID.
- Title, description, priority and area are always all checked, so a refusal can report a problem for each of the four together.
- The area check is in Core, in one place that `EditJob` can use later as it is. It is not part of `JobText.Check`, so editing a job is unchanged. Core returns a new `JobProblem` value for a refused area, and the message text stays in Web, in `JobMessages`, also in one place the edit page can use later.
- A refused area shows the message "Choose an area from the list." in an element with `id="Area-error"` and `role="alert"`, the same markup as the other messages, and the dropdown has `aria-describedby="Area-error"`. With no area message, no element has `id="Area-error"` and the dropdown has no `aria-describedby` attribute.
- When an add is refused, the page answers 200, "Title" and "Description (optional)" keep what was typed, and the "Priority" dropdown keeps its posted choice as it does now. The "Area" dropdown has the posted area selected if the posted value was valid, and "Whole house" selected otherwise.
- After a successful add the page redirects to `/`, where "Whole house" is selected. "Whole house" is also selected when `/` is first shown.
- The proof that an area was saved is the stored job's `AreaId`, because no page shows it yet.
- The list on `/` and the edit page don't change. Editing a job keeps its area, marking it done and undoing that do too.

### 1. The form shows the area dropdown

- **Given** a signed-in member whose house has the areas "Shed", "garden" and "Bathroom", and another house that has the area "Attic"
- **When** they open `/`
- **Then** the form has a dropdown labelled "Area" with `id="Area"` and `name="Area"`, after the "Priority" dropdown and before the "Add job" button
- **And** its options, in order, are "Whole house" with an empty value, "Bathroom", "garden" and "Shed", each of the last three with its area's ID as its value, and "Whole house" is selected
- **And** "Attic" is not an option, no element has `id="Area-error"`, and the dropdown has no `aria-describedby`

### 2. A house with no areas still shows the dropdown

- **Given** a signed-in member whose house has no areas
- **When** they open `/`
- **Then** the "Area" dropdown has one option, "Whole house", with an empty value, selected

### 3. A job is added with the chosen area

- **Given** a signed-in member on `/` whose house has the areas "Garden" and "Shed"
- **When** they add a job titled "Fix gutter" with "Area" set to the value of the "Garden" option, then a job titled "Paint door" with "Area" set to the value of the "Shed" option
- **Then** each add redirects to `/`, and the stored "Fix gutter" job has the "Garden" area's ID and the stored "Paint door" job has the "Shed" area's ID, in the signed-in member's house
- **And** the page after each redirect has "Whole house" selected in "Area" and "Medium" selected in "Priority"

### 4. Whole house, an empty Area or no Area field means no area

- **Given** a signed-in member whose house has an area
- **When** they add a job with "Area" set to the empty value, and a job from a form that has no `Area` field at all
- **Then** both adds redirect to `/`, and both stored jobs have no area

### 5. An area that isn't one of the house's options is refused

- **Given** a signed-in member whose house has an area "Garden" and one existing job, another house that has an area, and a valid title
- **When** the form is posted with "Area" set to each of: the ID of the other house's area, an ID that no area has, `garden`, `1`, a single space, the "Garden" ID in upper case, the "Garden" ID in braces, the "Garden" ID without hyphens, and the "Garden" ID with a trailing space
- **Then** each answers 200 and adds nothing, so the house still holds only the existing job

### 6. A refused area is explained and the form keeps the rest

- **Given** a signed-in member whose house has the area "Garden"
- **When** they post the title "Fix gutter", the description "Back wall", "Priority" `High` and "Area" set to an ID that no area has
- **Then** "Choose an area from the list." shows with `id="Area-error"` and `role="alert"`, and the "Area" dropdown has `aria-describedby="Area-error"` and "Whole house" selected
- **And** "Title" holds "Fix gutter", "Description (optional)" holds "Back wall", "High" is selected in "Priority", and the "Title", "Description (optional)" and "Priority" fields have no `aria-describedby`

### 7. A refusal for another reason keeps the chosen area

- **Given** a signed-in member whose house has the areas "Garden" and "Shed"
- **When** they post an empty title with "Area" set to the value of the "Shed" option
- **Then** "Enter a title." shows as before, the "Shed" option is selected in the "Area" dropdown, no element has `id="Area-error"`, and the dropdown has no `aria-describedby`

### 8. Every problem is reported together

- **Given** a signed-in member on `/` whose house has an area
- **When** they post an empty title, a description of 2,001 characters, "Priority" `Urgent` and "Area" `nonsense`
- **Then** "Enter a title.", "The description must be 2,000 characters or fewer.", "Choose High, Medium or Low." and "Choose an area from the list." all show, each field has `aria-describedby` naming its own message (`Title-error`, `Description-error`, `Priority-error`, `Area-error`), and nothing is added

### 9. The area is checked inside the member's own house

- **Given** two houses, each with an area, and no jobs
- **When** house A adds a job with the ID of house B's area, and then with the ID of its own area
- **Then** the first is refused with the area problem and stores nothing, and the second stores the job with house A's area ID

## Out of scope

- The edit page (#225), grouping or showing a job's area in the list (#9), and renaming or deleting areas (#226).
- Any change to storage, the migrations, `IJobRepository` or `IAreaRepository`. #233 did the storage.
- Any change to `EditJob`, `JobText.Check` or the edit page's markup.
- Creating an area from the add form, or a link from the form to `/areas`.
- Any change to guardrail files.

## Assumptions

1. The label is "Area" and the first option "Whole house" has an empty value. *(Confirmed by the owner, in the issue.)* The select is `id="Area"` and `name="Area"`, and the refusal message is `id="Area-error"`. *(Unconfirmed: the same pattern as "Priority".)*
2. The refusal message text is "Choose an area from the list.", with `role="alert"` like the other messages. *(Unconfirmed: the issue gives no text; this follows the wording of "Choose High, Medium or Low.")*
3. The new `JobProblem` value is called `AreaInvalid`, and the Web lookup `JobMessages.ForInvalidArea`. Names are the implementer's. *(Unconfirmed: follows `PriorityInvalid` and `ForInvalidPriority`.)*
4. `AddJob` gets the area repository as a constructor parameter and takes the posted area as a nullable string, a new parameter after the priority and before the cancellation token. It lists the house's areas once and decides from that list. Null and the empty string both mean no area. *(Unconfirmed: it is the simplest way to keep the check in Core and tell the option values from the post.)*
5. The option value is `AreaId.Value.ToString()` with no format string, and the check compares the posted text to that text with an ordinal comparison. *(Unconfirmed: it is the default spelling, and the issue asks for no parsing.)*
6. If an area is deleted between the check and the save, the foreign key from #233 makes the save fail and the page answers a plain 500, as ARCHITECTURE.md says for the unexpected. No page deletes areas until #226. *(Unconfirmed: the window is tiny and nothing can open it yet.)*
7. The unit-test fake `FakeAreaRepository.ListAsync` is changed to return areas by name, A to Z counting as a to z, as the real repository does, because scenario 1 depends on it. *(Confirmed by the owner, in the issue.)*

## Open questions

None.

## Size

About 260 changed lines: production 75 (the area check and its problem value in Core 25, `AddJob` taking and passing the area 10, the message in `JobMessages` 5, page model property, areas list, message and selection 20, the dropdown in `Index.cshtml` 12, widened comments 3), tests 165 (nine scenarios, with the Core-level unit tests of scenarios 5 and 9 included), test infrastructure 20 (`FakeAreaRepository` ordering, a helper that posts an area, the two Priority helpers, and the new `AddJob` constructor argument in existing tests), configuration and docs 0.

This is a little over the 250 aim. The owner approved building it as one PR (2026-12-31).

## Notes for the implementer

- Read ADR 0005 (every query scoped to one house; scenario 9 is its test) and these specs: `docs/specs/215-choose-a-job-s-priority-when-adding-it.md` (the same pattern for the "Priority" dropdown, which this follows closely), `docs/specs/184-share-the-job-checks-and-tie-each-error-to-its-fie.md` (how a message is tied to its field) and `docs/specs/233-store-a-job-s-area.md` (`Job.AreaId`, which already exists and is stored).
- Existing code to copy: `PostedPriority.Read` for an exact-name check that doesn't use the framework's parsing, `AddJob.AddAsync` (combines the problems in the order title, description, priority, so add the area last), `JobMessages` (`ForInvalidPriority` is the pattern for the new lookup), and `IndexModel` and `Index.cshtml` (the `Priority` property with `ConvertEmptyStringToNull = false`, so an empty value stays empty; `PriorityMessage` and `Priority-error` are the markup to copy). `AddJobResult`'s comment says "at most one title problem, one description problem and one priority problem": widen it, and the comments on `JobProblem`, `AddJob` and `JobMessages`.
- Put the area check where `EditJob` can call it with the house's areas and the posted text, and `JobMessages.ForInvalidArea` where the edit page can use it. Don't put either in the page model, so #225 needs no copy. A missing field means the whole house here but "keep the job's area" when editing, so #225 has to be able to tell null from empty before it calls the check.
- Tell "no field" (null) from "empty" in the page model by binding `Area` as a string with `ConvertEmptyStringToNull = false`. Both mean no area. Anything non-empty must match an option value exactly.
- The page needs the areas on GET and on a refused POST, from `IAreaRepository.ListAsync(houseId)`. The areas page already uses that repository, so it is registered.
- `new AddJob(` is called in `AddJobTests.cs` (once), `AddJobTests.Priority.cs` (twice) and the integration test `JobStorageTests.Priority.cs` (once), which can pass `new AreaRepository(db)`. `JobsPageTests` starts `AccessApp` with only `FakeJobRepository`: register a `FakeAreaRepository` there too, as `AreasPageTests` does, or the page reads areas from the temporary database instead.
- `JobsPageTests.Priority.cs` has two helpers that read the whole page: the options regex in `TheAddFormHasAPriorityDropdownBetweenTheDescriptionAndTheButtonWithMediumSelected` expects exactly three options, and `SelectedPriority` expects exactly one `selected="selected"` option. A second dropdown breaks both. Limit them to the `select` with `id="Priority"` without weakening what they check, and say in the PR description that you changed them. The layout pattern in the same test (`</select>\s*<button type="submit">Add job</button>`) would still pass, by running on through the second dropdown: make it expect the Area field between Priority and the button. Other page tests that read `<option` or `selected` the same way need the same limit; search for them.
- `FakeAreaRepository.ListAsync` returns areas in the order added. Give it the real order (by name, A to Z counting as a to z, other characters as they are) as in `IAreaRepository`'s comment. `OnlyThisHousesAreasAreListedInTheOrderTheRepositoryGivesThem` in `AreasPageTests` expects the order added, so it then expects "Bathroom 2", "Garden", "Kitchen".
- Use the signed-in stub issuer for page tests, as the existing ones do. Tests: xUnit `Assert`, hand-written fakes, PascalCase sentence names without underscores, no arrange, act and assert comments.
- No guardrail file or package needs to change. Don't edit `ARCHITECTURE.md`.
