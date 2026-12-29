## Summary

Every job in the list on `/`, open or done, shows its priority as text under its title. Priorities are already stored (#12), but no page shows them. This lets members see them now, and prepares the ground for #215 (choosing the priority when adding a job) and #209 (editing the priority and ordering the list).

## Acceptance criteria

The rules these scenarios follow from:

- Every job in the list, open or done, shows its priority as the text "High priority", "Medium priority" or "Low priority", matching its stored `JobPriority` (High, Medium, Low). The text is under the job's title and above its description, if it has one.
- A job stored before priorities existed is Medium, so shows "Medium priority".
- Checks find the text within the job's row, by the text alone.
- Editing a job's title or description, marking it done and undoing that never change the priority shown.

### 1. The list shows each job's priority

- **Given** a house with an open High job "Fix gutter", an open Low job "Paint shed", a done Medium job "Buy bath", and a job stored before priorities existed
- **When** a member opens `/`
- **Then** "Fix gutter" shows "High priority" and "Paint shed" shows "Low priority" in the open jobs, "Buy bath" shows "Medium priority" under its title in the done jobs, and the older job shows "Medium priority".

### 2. The priority shown survives editing, done and undo

- **Given** an open High job "Fix gutter"
- **When** its title and description are edited, then it is marked done, then undone
- **Then** after each step the list shows "High priority" for it.

## Out of scope

- The add form doesn't change here. #215 adds the choice of priority, so until then a job added through the page is Medium.
- The order of the list and the edit page. Neither changes in this issue.
- Any way to change a priority after a job is added.
- Filtering or grouping by priority, colours or icons for priorities, more than three levels.
- Any change to storage or to the stored numbers (#12).
- Any change to guardrail files.

## Assumptions

3. The priority text sits in its own element between the title and the description, with no `id`, and checks find it by its text within the job's row. *(Confirmed by the owner.)*
6. The wording "High priority", "Medium priority" and "Low priority" is built in Web, beside the other page text in `JobMessages`. *(Confirmed by the owner.)*

## Open questions

None.

## Size

About 70 changed lines: production 20 (priority text for each level in Web 10, the element in the open and done rows 6, wiring and the widened `JobMessages` comment 4), tests 51 (two scenarios at about 22 lines each, scenario 1 holding four jobs, plus about 6 lines updating the two existing tests that expect the description straight after the title), test infrastructure 0 (the fake repository's `AddAsync` already takes any `Job`), configuration and docs 0.

## Notes for the implementer

- Read ADR 0005 (house scope), `docs/specs/12-prioritise-jobs.md` (the stored priority, `JobPriority` numbered High -1, Medium 0, Low 1) and `docs/specs/184-share-the-job-checks-and-tie-each-error-to-its-fie.md` (how page text lives in `JobMessages`). That #12 spec still says #210 adds the dropdown; that moved to #215, so ignore it there.
- Existing code: `Pages/Index.cshtml` (the open and done lists each render `job-title` then the optional `job-description`; add the priority element between them in both), `JobMessages` in Web, and `Job.Priority` in Core, which is already loaded and needs no change. Widen `JobMessages`'s summary comment to cover the priority text, if it no longer describes everything in the class. The edit page stays as it is.
- No page can create a High or Low job yet, so scenarios 1 and 2 store those jobs directly in the test setup, not through the add form, using the fake repository's `AddAsync` with a `Job` of the wanted priority. For the job stored before priorities existed, follow the existing tests that insert an old job (for example in `JobStorageTests`), or use a job with the default priority.
- Existing tests that read the list keep passing unchanged, except `AJobAddedWithADescriptionShowsItUnderItsTitle` and `SavingChangesTheTextAndKeepsTheJobsPlaceIdAndCreatedTime`, which expect the description directly after the title. Update those two to expect the priority text between them, and weaken nothing else in them.
- Tests: xUnit `Assert`, hand-written fakes, PascalCase sentence names, no arrange/act/assert comments.
- No guardrail file or package needs to change.
