## Summary

A member can change an open job's priority, High, Medium or Low, from a "Priority" dropdown on the job's edit page. A priority that isn't one of the three is refused with the add form's message, so a refused save always says why. The job moves to its new place in the list. Two tidy-ups from #221's review ride along: three test names are corrected and one shared test helper replaces three copies.

## Acceptance criteria

The rules these scenarios follow from:

- The edit form at `/jobs/{id}/edit` has a dropdown labelled "Priority" (`<label for="Priority">Priority</label>`, a `<select>` with `id="Priority"` and `name="Priority"`), between "Description (optional)", with its message if any, and the "Save changes" button. It is the add form's dropdown, copied rather than shared.
- Its options are "High", "Medium" and "Low", in that order, with the posted values `High`, `Medium` and `Low`, exactly.
- A posted priority is valid only when it is exactly `High`, `Medium` or `Low`, compared with the case and every character as given. Anything else is invalid and the save is refused with nothing stored. That includes an empty value, white space, `Urgent`, `1`, `-1`, `0`, `high`, `HIGH` and `Medium ` with a trailing space. The framework's enum parsing would accept some of these, so it must not decide. `PostedPriority.Read` answers Medium for no field, so that case must be told apart before calling it.
- A post with no `Priority` field at all (not an empty one) leaves the job's priority as it is. The update then doesn't write the priority, so a job marked High stays High whatever else is saved.
- A post with a valid `Priority` stores it, together with the title and description, in the same update. The stored priority changes only for an open job of the member's house.
- The order of checks on a post is: the job is looked up (404 if the house has none, as today), then a done job is refused with 409, then the title, description and priority are all checked, then the update is made. Title, description and priority are always all checked, so one refusal can report a title problem, a description problem and a priority problem together. The 409 comes before the text and priority checks, so a done job answers 409 whatever was posted.
- A refusal for the priority shows "Choose High, Medium or Low." in an element with `id="Priority-error"` and `role="alert"`, and the dropdown has `aria-describedby="Priority-error"`. With no priority message, no element has `id="Priority-error"` and the dropdown has no `aria-describedby` attribute. The "Title" and "Description (optional)" fields are tied to their own messages as today.
- When a save is refused because of the title, the description or the priority (answered 200, as today), the dropdown shows the posted priority selected if it was valid. Otherwise it shows the job's own stored priority, whether the posted value was invalid or there was no "Priority" field. It never falls back to Medium.
- When the page is opened (GET), the dropdown shows the job's own priority selected.
- A done job's edit page (GET and POST) is the 409 page of #195, unchanged: no form, so no dropdown. A job marked done between the lookup and the update is refused with 409 and keeps its priority too.
- Marking a job done and undoing it keeps its priority (no change to those actions).
- Editing a job's priority changes its place in the list, which is ordered by priority, then created time, then ID (#220). The created time never changes. `docs/specs/6-edit-a-job.md` says an edit never changes a job's place; that now holds only when the priority stays the same.
- A missing job, another house's job and an ID that doesn't parse answer 404, whatever is posted. The membership gate and the anti-forgery check are unchanged.

### 1. The form shows the dropdown with the job's priority

- **Given** a signed-in member and an open High job "Fix the leaking tap" in their house, and an open Low job in the same house
- **When** they open each job's `/jobs/{id}/edit`
- **Then** the form has a dropdown labelled "Priority" with `id="Priority"` and `name="Priority"`, after "Description (optional)" and before "Save changes". Its options are "High", "Medium" and "Low" in that order with the values `High`, `Medium` and `Low`. "High" is selected on the High job's page and "Low" on the Low job's page. No element has `id="Priority-error"` and the dropdown has no `aria-describedby`.

### 2. A new priority is saved

- **Given** an open Medium job
- **When** a member posts a valid title, a description and `Priority` set to `High`, then again with `Low`
- **Then** each post redirects to `/`, and the list shows "High priority" and then "Low priority" for the job, with the posted title and description.

### 3. A changed priority moves the job, an unchanged one doesn't

- **Given** three open jobs, "A" (High, created first), "B" (Medium) and "C" (Medium, created after B)
- **When** a member changes C to High, and separately, starting again from the original three jobs, edits only B's title with its priority still Medium
- **Then** the first gives the order A, C, B (High jobs by created time, then Medium), the second gives A, B, C as before, and every job's created time is as it was in both.

### 4. A post with no Priority field leaves the priority alone

- **Given** an open High job
- **When** a member posts a valid new title and description with no `Priority` field
- **Then** the post redirects to `/`, the title and description are saved and the list shows "High priority" for the job. The same holds for a Low job.

### 5. A priority that isn't exactly High, Medium or Low is refused

- **Given** an open High job with a title and a description
- **When** a member posts a valid new title and description with `Priority` set to each of: an empty value, `Urgent`, `1`, `-1`, `high`, `HIGH` and `Medium ` (with a trailing space)
- **Then** each answers 200, and the job keeps its title, description and "High priority".

### 6. A refused priority is explained and the form keeps the rest

- **Given** an open High job
- **When** a member posts the title "Fix gutter", the description "Back wall" and `Priority` set to `Urgent`
- **Then** the answer is 200, "Choose High, Medium or Low." shows with `id="Priority-error"`, the dropdown has `aria-describedby="Priority-error"` and "High" selected (the job's own priority, not Medium), "Title" holds "Fix gutter" and "Description (optional)" holds "Back wall". The "Title" and "Description (optional)" fields have no `aria-describedby`. Nothing is saved.

### 7. A refusal for another reason keeps the right selection

- **Given** an open High job
- **When** a member posts an empty title with `Priority` set to `Low`, and separately posts an empty title with no `Priority` field
- **Then** both answer 200 with "Enter a title." shown. After the first, "Low" is selected (the valid posted value); after the second, "High" is selected (the job's own). In both, no element has `id="Priority-error"`, the dropdown has no `aria-describedby`, and nothing is saved.

### 8. Title, description and priority problems are all reported

- **Given** an open job
- **When** a member posts an empty title, a description of 2,001 characters and `Priority` set to `Urgent`
- **Then** "Enter a title.", "The description must be 2,000 characters or fewer." and "Choose High, Medium or Low." all show, "Title" has `aria-describedby="Title-error"`, "Description (optional)" has `aria-describedby="Description-error"` and the dropdown has `aria-describedby="Priority-error"`. Nothing is saved.

### 9. A done job's priority can't be changed

- **Given** a done High job
- **When** a member posts a valid title and `Priority` set to `Low`, and separately posts an empty title and `Priority` set to `Urgent`
- **Then** both answer 409 with the #195 message and no form, and the job keeps its title and "High priority". No priority message shows.

### 10. A job marked done before the update keeps its priority

- **Given** an open High job that is found at the start of a post but marked done before the update (a test does this through the fake repository, between the find and the update)
- **When** a member posts a valid edit with `Priority` set to `Low`
- **Then** the answer is 409 with the #195 "Nothing was saved." message, and the job keeps its title and High priority.

### 11. Done and undo keep the priority

- **Given** an open Low job
- **When** it is marked done and then undone
- **Then** the list shows "Low priority" for it after each step.

### 12. The repository's update writes the priority only when asked, and only for an open job of the house

- **Given** a real database with house A's open High job, house A's done High job, and house B's open High job
- **When** the update is called with house A's ID and a new priority `Low` for each, and then for house A's open job with no priority
- **Then** only house A's open job reports a match and takes `Low`. The done job and house B's job report no match and keep their priority, title and description. The call with no priority changes the title and description of house A's open job and leaves its priority as it was. The existing four-argument calls in `JobStorageTests` still compile and pass unchanged.

### 13. Test names and the shared helper

- **Given** the three tests `TheListShowsEveryJobOldestFirst` (`JobsPageTests`), `OpenJobsComeFirstAndDoneJobsFollowUnderTheirOwnHeadingEachOldestFirst` (`DoneJobPageTests`) and `TheFakeListsOldestFirstAndBreaksTiesByIdWithoutThrowing` (`FakeJobRepositoryTests`), and the helper that reads the titles in a list, now written three times (`TitlesIn` in `DoneJobPageTests` and `UndoJobPageTests`, `Titles` in `JobsPageTests.Order.cs`)
- **When** the change is built
- **Then** each of the three tests has a name that says the order is oldest first within a priority, with its body unchanged, and one shared test helper reads the titles for all three test classes, with the three copies gone. No test proves anything different.

## Out of scope

- Ordering the list (#220, already live), changing a priority from the list, filtering or grouping by priority.
- Any change to the add form or to how a job is added (#215).
- Any change to the done job's page (#195), to mark done, undo or delete.
- Any change to the stored numbers or the schema; no migration.
- Sharing the dropdown's markup between the pages.
- Any change to guardrail files.

## Assumptions

1. The dropdown's name, label, ids, option order and values, and the message text and markup, are the add form's. *(Confirmed by the owner.)*
2. A post with no `Priority` field leaves the priority unchanged; an empty one is refused. *(Confirmed by the owner.)*
3. After a refusal, the selection is the valid posted priority, otherwise the job's own, never Medium. *(Confirmed by the owner.)*
4. The done check (409) comes before the text and priority checks. *(Confirmed by the owner.)*
5. `IJobRepository.UpdateAsync` gets an optional priority parameter (`JobPriority? priority = null`) just before the cancellation token; null means the priority isn't written. *(Unconfirmed: it keeps the existing four-argument calls valid, as the issue asks.)*
6. Core checks the posted priority text with the exact-name rule (tell null, meaning no field, apart first, then use `PostedPriority.Read` as it is, so the rule has one copy) and returns `JobProblem.PriorityInvalid` with the title and description problems. The refused result carries the job's stored priority so the page can show it. Names are the implementer's. *(Unconfirmed: it follows the add form's split between Core and Web.)*
7. A priority posted equal to the job's current one is an ordinary save: it isn't treated as a problem. *(Unconfirmed: nothing in the issue asks otherwise.)*

## Open questions

None.

## Size

About 360 changed lines: production 90 (the optional priority through `IJobRepository`, `JobRepository` and `EditJob` 40, the exact-name check and the stored priority on the refused result 15, the page model's property, selection and message 20, the dropdown in `EditJob.cshtml` 12, widened comments 8 less overlap), tests 225 (13 scenarios at about 17 lines each, several holding multiple cases, plus 6 lines of renames), test infrastructure 45 (the shared title-reading helper and removing three copies 20, the fake repository's priority-aware update 10, a helper for posting the edit form with a priority and reading the selected option 15), configuration and docs 0.

This is over 250 lines, and the owner accepted it as one PR. The usual stop at 380 lines applies.

## Notes for the implementer

- Read ADR 0005 (every query scoped by house), `docs/specs/6-edit-a-job.md` (the edit page, its 404 and 400 rules), `docs/specs/195-refuse-to-edit-a-done-job.md` (the 409 rules and the check order), `docs/specs/215-choose-a-job-s-priority-when-adding-it.md` (the dropdown, the message, the exact-name rule) and `docs/specs/220-order-the-job-list-by-priority.md` (the order).
- Existing code: `EditJob.EditAsync` in Core finds, refuses a done job, calls `JobText.Check`, updates, and on a failed update finds again to tell done from missing. Add the priority check alongside `JobText.Check`, keep `JobText.Check` itself unchanged, and combine the problems in the order title, description, priority as `AddJob` does. `JobMessages.ForInvalidPriority` already exists; use it.
- `PostedPriority.Read` answers Medium for null, and `IndexModel.SelectedPriority` does the same. Neither is right here: for the edit page null means "leave it", so the check must tell null (no field) from empty (refused), and the page's selection must fall back to the job's stored priority. Don't change the add page's behaviour.
- `EditJobModel` binds `Priority` as a string with `[DisplayFormat(ConvertEmptyStringToNull = false)]`, as `IndexModel` does, and not as `JobPriority`, which would accept `1`, `-1`, `0` and other casings. On GET, fill the selection from the job; on a refused POST, from the posted value if valid, else the stored priority carried on the result.
- `JobRepository.UpdateAsync` uses `ExecuteUpdateAsync` with the filter `HouseId`, `Id` and `!Done`. Write the priority only when one was given (a conditional `SetProperty`); EF Core's setter builder allows this. `FakeJobRepository.UpdateAsync` must match, open jobs only, and leave the priority alone for null.
- Widen the summary comments that now say only title and description: `IJobRepository.UpdateAsync`, `EditJob`, `EditJobResult` and `EditJobModel`. The fake's header comment already describes the order.
- Tidy-ups: put the shared helper in a test helper class in `HouseTodoList.UnitTests`, keep the names `TitlesIn` and `ListWithId`, and import it with `using static`, so that most calls don't change. Make `DoneJobPageTests`, `UndoJobPageTests` and `JobsPageTests.Order.cs` use it. Rename only the three tests named in scenario 13; leave their bodies alone.
- Put the new page tests in `EditJobPageTests.Priority.cs`, as `JobsPageTests` does, so that `EditJobPageTests.cs` stays under the analyser's 500 lines of code. The class becomes `partial`.
- Tests: xUnit `Assert`, hand-written fakes, PascalCase sentence names, no arrange/act/assert comments. Use the signed-in stub issuer for page tests, reuse `app.SubmitFormAsync` for 200 pages and `app.PostWithTokenFromAsync` for the 409 posts. Storage tests go in `HouseTodoList.IntegrationTests` with a done job and another house's job.
- No new package, endpoint or guardrail change is needed; `.editorconfig`, `Directory.Build.props` and the architecture tests stay as they are.
