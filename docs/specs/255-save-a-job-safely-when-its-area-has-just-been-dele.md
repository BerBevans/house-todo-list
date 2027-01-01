## Summary

When a member saves a job into an area that is deleted after the save has checked it but before the job is stored, the page refuses it like any other area that isn't in the house's list, with "Choose an area from the list." under "Area", instead of a server error. This covers adding a job on `/` and editing one on `/jobs/{id}/edit`. It ships before any way to delete an area exists, so that deleting an area never goes live with the error.

## Acceptance criteria

The rules these scenarios follow from:

- A save that names an area which is missing when the job is stored is refused exactly as an area that isn't in the house's list is (`JobProblem.AreaInvalid`, shown by `JobMessages.ForInvalidArea` as "Choose an area from the list."). The page answers 200, nothing is stored, and the message, markup and ids are those the add form (#234) and edit form (#225) already have: the message in an element with `id="Area-error"` and `role="alert"`, and the "Area" dropdown with `aria-describedby="Area-error"`. No new message, problem kind, field or id is added.
- The refusal is decided when the job is stored, not by a second look at the areas: storage tells Core that "the area has gone", and Core turns that into the area problem.
- Everything else the member typed is kept: "Title", "Description (optional)" and "Priority" show what was posted. On the edit page, "Priority" shows the posted one if it was valid and the job's own if none was posted, as #209 decided.
- After an add refused because the area has gone, "Area" shows "Whole house" selected.
- After an edit refused because the area has gone, "Area" shows the job's own stored area selected, and "Whole house" only when the job has no area or its own area is the one that went. The dropdown's options are the house's areas as listed after the refusal, so the area that went isn't offered.
- An edit that names no area (no `Area` field) or clears it (empty `Area`), an edit or add naming an area that still exists, and an add with no area are saved as before.
- A job that is missing, belongs to another house, or is done is answered as before (404, 404, 409 with the #195 message), whatever area was posted, even one that has gone. The area message is shown only when the job was found and open.
- A refused add leaves nothing tracked by the database context, which goes on to list the jobs and the areas in the same request.
- Every query stays inside the signed-in member's house (ADR 0005).

### 1. An add into an area that has just gone is refused

- **Given** a signed-in member whose house has the area "Garden", and the add form on `/` posted with the title "Fix gutter", the description "Back wall", "Priority" `Low` and "Area" set to the value of the "Garden" option, where "Garden" is deleted after the form's area check and before the job is stored (a test does this through the fake area repository's `RemoveWhenListed` and the fake job repository)
- **When** the form is posted
- **Then** the answer is 200, "Choose an area from the list." shows with `id="Area-error"` and `role="alert"`, and the "Area" dropdown has `aria-describedby="Area-error"`, "Whole house" selected and no "Garden" option
- **And** "Title" holds "Fix gutter", "Description (optional)" holds "Back wall", "Low" is selected in "Priority", the "Title", "Description (optional)" and "Priority" fields have no `aria-describedby`, no job is stored and the job list shows none

### 2. An edit into an area that has just gone is refused, and the job keeps its own area

- **Given** a signed-in member whose house has the areas "Garden" and "Kitchen", an open High job "Old title" in "Garden", and the edit form for it posted with the title "Fix gutter", the description "Back wall", "Priority" `Low` and "Area" set to the value of the "Kitchen" option, where "Kitchen" is deleted after the form's area check and before the update (a test does this through the fakes)
- **When** the form is posted
- **Then** the answer is 200, "Choose an area from the list." shows with `id="Area-error"` and `role="alert"`, and the "Area" dropdown has `aria-describedby="Area-error"`, "Garden" selected and no "Kitchen" option
- **And** "Title" holds "Fix gutter", "Description (optional)" holds "Back wall", "Low" is selected in "Priority", the other fields have no `aria-describedby`, and the stored job still has the title "Old title", its priority High and the "Garden" area's ID
- **And** posting the form the answer shows, without changing "Area", stores the job in "Garden"
- **And** the same edit posted with no `Priority` field is refused the same way, with "High" (the job's own) and "Garden" selected

### 3. A refused edit shows Whole house when the job has no area left to show

- **Given** a house with the areas "Garden" and "Kitchen", and an open job, which is either in no area and posted with "Area" set to "Kitchen", or in "Garden" and posted with "Area" set to "Garden", where the posted area goes before the update
- **When** the form is posted
- **Then** the answer is 200 with the area message as in scenario 2, "Whole house" is selected in "Area", the area that went isn't offered, and nothing is saved

### 4. The storage tells a refused add from a stored one, and stays usable

- **Given** a real database with house A (which has the area "Garden") and a job whose area ID no stored area has
- **When** the job is added, the house's jobs and areas are then listed with the same context, and then a job with no area and a job in "Garden" are added
- **Then** the first add reports that the area has gone and stores nothing, the listings succeed and show no job, and the later two adds are stored
- **And** this replaces `AJobWithAnAreaThatDoesNotExistIsRefusedAndNotStored`, which expected a `DbUpdateException`

### 5. The storage tells an area that has gone from a job that wasn't found

- **Given** a real database with house A's open job in "Garden", house A's done job, house B's open job, and an area ID no stored area has
- **When** each job is updated with the missing area
- **Then** the open job's update reports that the area has gone, and the job keeps its title, description, priority and area. The done job's, house B's job's and an unknown job ID's report not found, and the two stored jobs keep their fields

### Already covered

These stay as they are, so no new test is needed beyond scenario 5, which covers a done, other-house or unknown job with an area that has gone. Those that read `UpdateAsync`'s result change only for its new return type:

- An add or edit with no area, or with one that still exists: `AnEmptyAreaOrNoAreaFieldAddsAJobForTheWholeHouse`, `EachJobIsStoredInTheChosenAreaAndTheFormGoesBackToItsDefaults`, `AChosenAreaIsSavedWithTheTitleDescriptionAndPriority`, `ChoosingTheWholeHouseClearsTheJobsArea`, `APostWithNoAreaFieldSavesTheTextAndKeepsTheArea` and `AnUpdateWritesTheAreaOnlyAsAskedAndOnlyForAnOpenJobOfTheHouse`.
- A missing, other-house or done job: `AJobTheHouseDoesNotHaveIsNotFoundAndNothingIsStored`, `AJobRemovedBetweenTheFindAndTheUpdateIsNotFound` and `ADoneJobsAreaCannotBeChanged`.

## Out of scope

- Deleting an area: no method, page or button is added. Scenarios run through the fakes and an area ID that was never stored.
- Any schema or migration change, any new message, problem kind or field, and any change to `ARCHITECTURE.md` or guardrail files.
- Renaming areas, and the list, its grouping and any other page.
- A second check of the area's house: which house an area belongs to is still decided by `PostedArea.TryRead` against the house's list.

## Assumptions

1. The area is deemed "gone" only when the job being written names an area and a foreign key refuses the write (SQLite extended code 787). The only other foreign key on `Jobs` is the house, and a job with no area for a house that doesn't exist must still throw, as `AJobForAHouseThatDoesNotExistCannotBeStored` expects. A job that names an area and has a missing house would be reported as an area that has gone; that can't happen through the app, where the house is the signed-in member's. *(Unconfirmed: the issue names code 787 as the symptom.)*
2. `IJobRepository.AddAsync` returns a `bool`, false meaning the area has gone, as `IAreaRepository.AddAsync` returns one for a taken name. When the job names an area, it catches the `DbUpdateException` with an inner `SqliteException` code 787, detaches the entry so the context forgets the job, and returns false. *(Unconfirmed: it follows `AreaRepository`.)*
3. `IJobRepository.UpdateAsync` returns a small outcome enum with `Updated`, `NotFound` and `AreaGone`, as `IAreaRepository.RenameAsync` returns `AreaRenameOutcome`. It catches the `SqliteException` that `ExecuteUpdateAsync` doesn't wrap. `NotFound` keeps meaning "no open job of this house with this ID", and `EditJob` still looks the job up again to tell done from missing. Names are the implementer's. *(Unconfirmed: a bool can't tell the two failures apart, and the issue asks for them to be told apart.)*
4. After an edit refused because the area has gone, the area shown is the job's own when the page's fresh list of the house's areas has it, otherwise "Whole house". This is the one rule behind both the Garden and Kitchen case and the own-area-went case. *(Unconfirmed: it follows the issue's decided behaviour with one rule.)*
5. The priority shown after a refusal caused by a gone area is the posted one if valid, otherwise the job's own, as for any other area refusal. *(Unconfirmed: #209's rule.)*
6. The fake job repository learns that an area has gone by being given the fake area repository (or a set of gone area IDs) to consult, and only when given one, so existing tests behave unchanged. *(Unconfirmed: the issue asks only for "a way".)*
7. An area ID that was never stored stands in for a deleted one in storage tests, as the issue says. *(Confirmed by the owner, in the issue.)*

## Open questions

None.

## Size

About 245 changed lines: production 100 (the outcome enum, `IJobRepository`, `JobRepository`, `AddJob`, `EditJob` and the edit page's area selection), tests 125 (five scenarios, and existing storage tests changed for the new return type), test infrastructure 20 (the fake job repository's refusal and posting with a token read earlier), configuration and docs 0.

## Notes for the implementer

- Read ADR 0005, and the specs `225-change-a-job-s-area-when-editing-it.md`, `234-choose-an-area-when-adding-a-job.md`, `233-store-a-job-s-area.md`, `209-change-a-job-s-priority-on-the-edit-page.md` and `246-add-the-rules-and-storage-for-renaming-an-area.md` (the outcome enum and the unwrapped `SqliteException`).
- `AreaRepository.AddAsync` and `RenameAsync` show both shapes: a `DbUpdateException` around a `SqliteException` for saving, a bare `SqliteException` for `ExecuteUpdateAsync`. Add a constant for 787, SQLite's `SQLITE_CONSTRAINT_FOREIGNKEY`, in `JobRepository`, as `UniqueIndexViolation` is in `AreaRepository`.
- `EditJob.EditAsync` already returns `AreaToShow`, set to the posted area when valid and otherwise the job's own, and the page lists the areas again after a refusal. Reuse that: on `AreaGone`, return `Found: true` with `JobProblem.AreaInvalid`, `PriorityToShow` as `chosen ?? job.Priority` and `AreaToShow` as the job's own area, and have the page show "Whole house" when that area isn't in its fresh list. The page reads a null `PriorityToShow` as a successful save, so returning only the posted priority would lose an edit without a word. Update the doc comments of `AreaToShow` and `SelectedArea`, which say a valid posted area is always shown.
- `IndexModel.SelectedArea` already gives "Whole house" when the posted area isn't in the freshly listed areas, so the add page needs only the message. `AddJob` returns `AddJobResult` with `JobProblem.AreaInvalid` and a null job when the add reports the area gone.
- `FakeAreaRepository.RemoveWhenListed` drops an area once listed; the fake job repository must then refuse it in `AddAsync` and `UpdateAsync`. As in the real database, an update looks for the open job first, so not found wins over a gone area, and only an area being written is checked. Callers of `UpdateAsync` in `JobStorageTests` (`.cs`, `.Area.cs` and `.Priority.cs`) change with the return type.
- Tests: xUnit `Assert`, hand-written fakes, the stub issuer, PascalCase sentence names without underscores, no arrange, act, assert comments. Keep partial test files under the analyser's 500-line limit.
- In scenarios 1 to 3, get the anti-forgery token before setting `RemoveWhenListed`, and post by hand. Loading a page for the token lists the areas, so the area would go before the post's own check, and the test would pass without this change. `AnAreaGoneBetweenTheLookupAndTheSaveIsNotFound` in `RenameAreaPageTests` shows how.
- No guardrail file or package needs to change.
