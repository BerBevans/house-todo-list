## Summary

An owner can see and change an open job's area from an "Area" dropdown on its edit page, or put the job back to the house as a whole. The check on what is posted and the message are the add form's (#234), reused. The dropdown's markup is copied from it. A post with no Area field leaves the job's area alone, as a post with no Priority field leaves its priority.

## Acceptance criteria

The rules these scenarios follow from:

- The edit form at `/jobs/{id}/edit` has a dropdown labelled "Area": `<label for="Area">Area</label>` and a `<select>` with `id="Area"` and `name="Area"`. It comes after the "Priority" dropdown and its message, if any, and before the "Save changes" button. It is the add form's dropdown, copied rather than shared.
- Its first option is "Whole house", with an empty value. After it come the options for the house's areas, in the order `IAreaRepository.ListAsync` gives. Each shows the area's name and has the value `AreaId.Value.ToString()`. The options are the signed-in member's house's areas only.
- A posted `Area` is valid only when it is empty, or is exactly, character for character, the value of one of the options. This is the add form's rule, checked by the same code (`PostedArea.TryRead`), so another house's area ID, an unknown ID, text that isn't an ID, white space, an upper-case or braced or hyphenless ID, and an ID with a space before or after it are all invalid. Anything invalid is refused and nothing is saved.
- A post with no `Area` field at all is different from an empty one. No field means keep the job's area, whatever else is saved. An empty `Area` means the whole house, so the job's area is cleared. A valid area ID sets it. Core must be able to tell null (no field) from empty before it checks.
- A save writes the title, description, priority and area in one update. The stored area changes only for an open job of the member's house.
- The order of checks on a post is as for the priority: the job is looked up (404 if the house has none), then a done job is refused with 409, then the title, description, priority and area are all checked, then the update is made. A refusal can report a problem for each of the four together. A done job answers 409 whatever was posted.
- A refused area shows "Choose an area from the list." in an element with `id="Area-error"` and `role="alert"`, using `JobMessages.ForInvalidArea` as it is, and the dropdown has `aria-describedby="Area-error"`. With no area message, no element has `id="Area-error"` and the dropdown has no `aria-describedby` attribute.
- When a save is refused because of the title, the description, the priority or the area (answered 200, as now), the dropdown has the posted area selected if it was valid, "Whole house" included. Otherwise (an invalid value, or no field) it has the job's own stored area selected, or "Whole house" if the job has none.
- When the page is opened (GET), the dropdown has the job's own area selected, or "Whole house" if it has none.
- A done job's edit page (GET and POST) is the 409 page of #195, unchanged: no form, so no dropdown. A missing job, another house's job and an ID that doesn't parse answer 404, whatever is posted. The membership gate and the anti-forgery check are unchanged.
- The list on `/`, the add form, marking done and undoing don't change. Marking a job done and undoing it keep its area.
- A posted area equal to the job's current one is an ordinary save.
- The proof that an area was saved is the stored job's `AreaId`. Opening the job's edit page again shows it too; the list doesn't until #9.

### 1. The form shows the area dropdown with the job's own area

- **Given** a signed-in member whose house has the areas "Shed", "garden" and "Bathroom", another house that has the area "Attic", an open job in "Shed" and an open job with no area
- **When** they open each job's `/jobs/{id}/edit`
- **Then** the form has a dropdown labelled "Area" with `id="Area"` and `name="Area"`, after the "Priority" dropdown and before "Save changes"
- **And** its options, in order, are "Whole house" with an empty value, "Bathroom", "garden" and "Shed", each of the last three with its area's ID as its value. "Shed" is the only option selected on the first job's page, and "Whole house" the only one on the second's
- **And** "Attic" is not an option, no element has `id="Area-error"`, and the dropdown has no `aria-describedby`

### 2. A house with no areas still shows the dropdown

- **Given** a signed-in member whose house has no areas, and an open job
- **When** they open its edit page
- **Then** the "Area" dropdown has one option, "Whole house", with an empty value, selected

### 3. A chosen area is saved with the other fields

- **Given** a signed-in member whose house has the areas "Garden" and "Shed", and an open job with no area
- **When** they post a valid title, a description, a valid "Priority" and "Area" set to the value of the "Garden" option, then again with the value of the "Shed" option
- **Then** each post redirects to `/`, and the stored job has the posted title, description and priority and, after each post, the "Garden" and then the "Shed" area's ID, in the signed-in member's house

### 4. Whole house clears the area

- **Given** an open job in the area "Garden"
- **When** a member posts a new valid title and description with "Area" set to the empty value
- **Then** the post redirects to `/`, the title and description are saved and the stored job has no area

### 5. A post with no Area field keeps the area

- **Given** an open job in the area "Garden", and an open job with no area
- **When** a member posts a valid new title and description, with no `Area` field, for each
- **Then** each post redirects to `/`, the title and description are saved, and the first job still has the "Garden" area's ID and the second still has no area

### 6. An area that isn't one of the house's options is refused

- **Given** a signed-in member whose house has the area "Garden", an open job in "Garden" with a title and a description, another house that has an area, and a valid new title, description and priority, each different from the job's
- **When** the form is posted with those and "Area" set to each of: the ID of the other house's area, an ID that no area has, `garden`, `1`, a single space, the "Garden" ID in upper case, the "Garden" ID in braces, the "Garden" ID without hyphens, and the "Garden" ID with a trailing space
- **Then** each answers 200, and the job keeps its title, description, priority and its "Garden" area

### 7. A refused area is explained and the form keeps the rest

- **Given** a signed-in member whose house has the areas "Garden" and "Shed", and an open High job in "Garden"
- **When** they post the title "Fix gutter", the description "Back wall", "Priority" `Low` and "Area" set to an ID that no area has
- **Then** the answer is 200, "Choose an area from the list." shows with `id="Area-error"` and `role="alert"`, and the "Area" dropdown has `aria-describedby="Area-error"` and "Garden" selected (the job's own area, not "Whole house")
- **And** "Title" holds "Fix gutter", "Description (optional)" holds "Back wall", "Low" is selected in "Priority", the "Title", "Description (optional)" and "Priority" fields have no `aria-describedby`, and nothing is saved

### 8. A refusal for another reason keeps the right area selection

- **Given** an open job in the area "Garden", and a house that also has the area "Shed"
- **When** a member posts an empty title with "Area" set to the value of "Shed", then an empty title with "Area" set to the empty value, then an empty title with no `Area` field
- **Then** each answers 200 with "Enter a title." shown and nothing saved. "Shed" is selected after the first, "Whole house" after the second and "Garden" after the third. In all three, no element has `id="Area-error"` and the dropdown has no `aria-describedby`
- **And** for a job with no area, an empty title and no `Area` field shows "Whole house" selected

### 9. Every problem is reported together

- **Given** an open job in a house that has an area
- **When** a member posts an empty title, a description of 2,001 characters, "Priority" `Urgent` and "Area" `nonsense`
- **Then** "Enter a title.", "The description must be 2,000 characters or fewer.", "Choose High, Medium or Low." and "Choose an area from the list." all show, each field has `aria-describedby` naming its own message (`Title-error`, `Description-error`, `Priority-error`, `Area-error`), and nothing is saved

### 10. A done job's area can't be changed

- **Given** a done job in the area "Garden", and an open job in "Garden" that is marked done after it is found and before the update (a test does this through the fake repository)
- **When** a member posts a valid title with "Area" set to the empty value, and separately posts an empty title with "Area" `nonsense`, and for the open job posts a valid edit with "Area" set to the empty value
- **Then** all answer 409 with the #195 message and no form, no area message shows, and each job keeps its title and its "Garden" area

### 11. The area is checked and changed inside the member's own house

- **Given** two houses, each with an area, an open job in house A and an open job in house B
- **When** house A edits its job with the ID of house B's area, then with the ID of its own area, and then posts to house B's job
- **Then** the first is refused with the area problem and stores nothing, the second stores house A's area ID, and the post to house B's job answers 404 and changes nothing

### 12. The repository's update writes the area only as asked, and only for an open job of the house

- **Given** a real database with house A's two areas, its open job and its done job both in the first, and house B's open job in an area of house B
- **When** the update is called with house A's ID and, on the open job, set to the second area, then keep (the default, as in the existing calls that give no area), then clear, and set (to the second area) on the other two
- **Then** on house A's open job set stores the second area, keep leaves it there while still changing the title, description and any priority given, and clear stores none. The done job and house B's job report no match and keep their area, title, description and priority. The existing calls in `JobStorageTests` still compile and pass unchanged

### 13. The pin test for the form's layout is updated, not weakened

- **Given** `TheEditFormHasAPriorityDropdownShowingTheJobsPriority` in `EditJobPageTests.Priority.cs`, whose pattern expects `</select>\s*<button type="submit">Save changes</button>` straight after the Priority dropdown, and its `SelectedIn` helper
- **When** the Area field is added
- **Then** the pattern expects the Area label and select between the Priority dropdown and the button, still requiring everything it required before, and `SelectedIn` reads only the `select` with `id="Priority"`, so what it proves doesn't depend on the area options' values failing its pattern. The PR description names the change

## Out of scope

- The add form (#234), storing the area (#233), grouping or showing a job's area in the list (#9), and renaming or deleting areas (#226).
- Any change to the schema, the migrations, `AreaRepository` or `IAreaRepository`. The only storage change is the area parameter on `IJobRepository.UpdateAsync` and `JobRepository.UpdateAsync`.
- Creating an area from the edit page, or a link from it to `/areas`.
- Any change to the add form's behaviour, to `JobText.Check` or to guardrail files.

## Assumptions

1. The label, the "Whole house" first option, ids, option order and values, the message text and its markup, and the missing-field and refusal rules, are the add form's and the issue's. *(Confirmed by the owner, in the issue.)*
2. A new Core type says keep, clear or set an area (for example a small record struct `AreaChange`), whose default value is keep. `IJobRepository.UpdateAsync` gets it as a parameter after the priority and before the cancellation token, so the existing calls in the storage tests compile unchanged. Names are the implementer's. *(Unconfirmed: the issue asks for a clear way to say keep, clear or set; a default of keep matches how the priority was added.)*
3. `EditJob` takes `IAreaRepository` and the posted area as a nullable string after the priority, and lists the house's areas to check it. Null means keep; empty or an area ID in the list is checked with `PostedArea.TryRead`. The check is not duplicated. *(Unconfirmed: it keeps the logic in Core, as the issue says.)*
4. The refused result carries the area to show, as it carries the priority: the posted one if valid, otherwise the job's own. The page goes on telling a refused save by `PriorityToShow` or the problems, never by the area being null, which means "Whole house". The page lists the areas itself with `IAreaRepository`, as `IndexModel` does. *(Unconfirmed: it follows the priority's pattern.)*
5. The option value is `AreaId.Value.ToString()` and the comparison is ordinal, as on the add form. *(Unconfirmed: the issue says the same code.)*
6. If an area is deleted between the check and the save, the foreign key makes the save fail and the page answers a plain 500. No page deletes areas until #226. *(Unconfirmed: the window is tiny and nothing can open it yet.)*
7. The unit-test fakes `FakeAreaRepository` and `FakeJobRepository` already order and update as the real ones; `FakeJobRepository.UpdateAsync` is extended for the area change. *(Unconfirmed: needed for the page tests.)*

## Open questions

None.

## Size

About 360 changed lines: production 95 (the keep, clear or set type 12, `IJobRepository` and `JobRepository` 15, `EditJob` taking the areas and checking the area 25, the result's area to show 4, page model property, areas list, selection and message 25, the dropdown in `EditJob.cshtml` 12, widened comments 2), tests 240 (13 scenarios at 20 lines, several with many cases, partly offset by the repository scenario reusing existing storage-test setup), test infrastructure 25 (the fake repository's area change, registering `FakeAreaRepository` and area helpers in `EditJobPageTests`, an area-posting helper), configuration and docs 0.

This is over the 250 aim. The owner approved building it as one PR (2026-12-31).

## Notes for the implementer

- Read ADR 0005 (every query scoped to one house; scenarios 11 and 12 test it) and these specs: `docs/specs/209-change-a-job-s-priority-on-the-edit-page.md` (the same pattern for the priority: null keeps, check order, selection after a refusal, the 409 rules), `docs/specs/234-choose-an-area-when-adding-a-job.md` (the dropdown, `PostedArea.TryRead`, `JobProblem.AreaInvalid`, `JobMessages.ForInvalidArea`) and `docs/specs/233-store-a-job-s-area.md`.
- Existing code: `EditJob.EditAsync` finds, refuses a done job, calls `JobText.Check`, tells null priority from empty and calls `PostedPriority.Read`, then updates and on a failed update finds again to tell done from missing. Add the area alongside the priority, combining problems in the order title, description, priority, area. `JobRepository.UpdateAsync` already writes the priority only when given with a conditional `SetProperty`; do the same for the area (set to the ID, set to null, or not at all). `AreaId?` is a nullable column, so clearing is a real write of null.
- `EditJobModel` binds `Area` as a string with `[DisplayFormat(ConvertEmptyStringToNull = false)]`, as it does `Priority` and as `IndexModel` does `Area`. Copy the markup from `Index.cshtml`. On GET, select the job's `AreaId`; on a refused POST, from the result. Don't use `IndexModel.SelectedArea`, which treats null as "Whole house", where here null means keep.
- Widen the comments that say only "title, description and priority": `IJobRepository.UpdateAsync`, `EditJob`, `EditJobResult` and `EditJobModel`.
- Tests: `EditJobPageTests` starts `AccessApp` with only `FakeJobRepository`; register a `FakeAreaRepository` as `JobsPageTests` does, or the page reads areas from the temporary database. Put the new page tests in a new partial file, `EditJobPageTests.Area.cs`, to keep `EditJobPageTests.cs` under the analyser's 500-line limit. `JobsPageTests.Area.cs` has `Options` and `Selected` helpers; share or copy them, limited to one `select` by its id. Don't reuse `SelectedIn`'s `\w+` pattern for Area: it matches neither an empty value nor an ID with hyphens. For the done job and the job marked done between the find and the update, post with `PostWithTokenFromAsync("/", ...)` as the priority test does, because `SubmitFormAsync` opens the edit page first. Storage tests go in `JobStorageTests.Area.cs`. Tests use xUnit `Assert`, hand-written fakes, signed-in stub issuer, PascalCase sentence names without underscores, and no arrange, act and assert comments.
- No guardrail file or package needs to change. Don't edit `ARCHITECTURE.md`.
