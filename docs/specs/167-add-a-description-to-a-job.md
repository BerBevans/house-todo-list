## Summary

A member can give a job an optional free-text description when adding it, and the list shows it under the job's title. The description is stored with the job, so it survives restarts, and jobs stored before this change simply have none. This is the last slice of #5. It depends on #175, which puts the add form above the list and makes `AccessApp.SubmitFormAsync` fail when a posted field isn't in the form.

## Acceptance criteria

The rules these scenarios follow from:

- A description is optional. White space at each end is trimmed; if nothing is left, the job has no description. Line breaks inside it are kept.
- Before counting and storing, `\r\n` and a lone `\r` are each replaced by `\n`. A description is at most 2,000 characters, counted after trimming and after that replacement, as .NET counts a string's length. The limit is `Job.DescriptionMaxLength`.
- A job's description is stored with the job. Jobs stored before this change have no description.
- A description is shown as plain text, never as markup, with its line breaks visible and long words wrapping rather than widening the page.
- A job with no description shows only its title.
- If the title or the description is refused, no job is added, the page answers 200, and both fields keep what was typed. If both are wrong, both messages show together.
- Everything else from #5 stays as it is: titles, oldest first, house scope, anti-forgery.

The jobs page is still `/`, with the add form above the list (from #175). The form has a field labelled "Title", a field labelled "Description (optional)" that accepts several lines, and a button labelled "Add job".

### 1. Add a job with a description

- **Given** a signed-in member on `/`
- **When** they type "Fix the leaking tap" in "Title", "Washer is worn. Check the stopcock too." in "Description (optional)" and press "Add job"
- **Then** they are redirected to `/`, and the list shows "Fix the leaking tap" with "Washer is worn. Check the stopcock too." under it.

### 2. A job without a description

- **Given** a signed-in member
- **When** they add a job with "Description (optional)" empty, or containing only spaces and line breaks
- **Then** the job is added with no description, and the list shows its title with nothing under it.

### 3. The description is trimmed and line breaks are kept

- **Given** a signed-in member
- **When** they add a job with the description "  Line one\r\nLine two  "
- **Then** the stored description is "Line one\nLine two", and the list shows "Line one" and "Line two" on separate lines. A lone `\r` inside a description is likewise stored as `\n`.

### 4. A description of the longest length is added

- **Given** a signed-in member
- **When** they add a job whose trimmed description is exactly 2,000 characters
- **Then** the job is added, and its whole description is stored and shown.

### 5. A description that is too long is refused

- **Given** a signed-in member on `/`, and a house that already has the job "Fix the leaking tap"
- **When** they add a job with title "Mend the fence" and a trimmed description of 2,001 characters
- **Then** no job is added, the page answers 200 and shows "The description must be 2,000 characters or fewer." beside the "Description (optional)" field, both fields keep what was typed, and the list still shows "Fix the leaking tap".

### 6. A line break counts as one character

- **Given** a signed-in member
- **When** they add a job whose description is 1,998 letters, a browser line break (`\r\n`) and one more letter: 2,001 characters as sent, 2,000 once the line break counts as one
- **Then** the job is added.

### 7. A refused title keeps the description

- **Given** a signed-in member on `/`
- **When** they press "Add job" with "Title" empty and "Description (optional)" holding "Needs doing soon"
- **Then** "Enter a title." shows, "Description (optional)" still holds "Needs doing soon", and no job is added.

### 8. Both fields are wrong

- **Given** a signed-in member on `/`
- **When** they press "Add job" with "Title" empty and a description of 2,001 characters
- **Then** both "Enter a title." and "The description must be 2,000 characters or fewer." show, each beside its own field, both fields keep what was typed, and no job is added.

### 9. A description is shown as text

- **Given** a signed-in member
- **When** they add a job with the description `<i>Soon</i>`
- **Then** the list shows those characters as written, and nothing in it is italic or runs.

### 10. Jobs from before have no description

- **Given** a database holding a job added before this change
- **When** the app starts and a member opens `/`
- **Then** the job is listed with its title and no description, and its stored description is null.

### 11. The description belongs to the house

- **Given** a job with a description in another house
- **When** a member opens `/`
- **Then** the other house's job and description are not shown. Every query stays inside one house (ADR 0005).

### 12. The page works on a phone

- **Given** a phone-width screen and the text size turned up
- **When** a member opens `/`
- **Then** the "Description (optional)" field is full width, sized in `rem`, at least 44px tall, and a 2,000-character description with no spaces wraps within the list instead of causing sideways scrolling.

## Out of scope

- Editing a job's description (#6), deleting, and marking done.
- Markdown, links or formatting in a description.
- Collapsing, truncating or searching descriptions.
- A `maxlength` attribute or character counter on the field.
- A confirmation after a successful add, or an anchor to the new job; that is for a later issue.
- Moving the add form and the page-test gaps; those are #175.
- Changing the oldest-first order, or the title rules from #5.
- Any change to guardrail files.

## Assumptions

1. The description limit is 2,000 characters. *(Confirmed by the owner.)*
2. The field is labelled "Description (optional)", trimmed at each end, and empty after trimming means no description; inner line breaks are kept and shown. *(Confirmed by the owner.)*
3. The limit is counted after trimming, with each line break counting as one character although browsers send two; stored text uses `\n`. *(Confirmed by the owner.)*
4. Above the limit the job isn't added, the page says "The description must be 2,000 characters or fewer.", and both fields keep what was typed; an empty or too-long title also keeps the typed description. *(Confirmed by the owner.)*
5. The description field is a multi-line text area. *(Confirmed by the owner.)*
6. The description is shown below its title in the same list item, with line breaks shown and long words wrapping. *(Confirmed by the owner.)*
7. The new column is optional; there is no default text, and a missing description is stored as null. *(Confirmed by the owner.)*
8. If both the title and the description are refused, both messages show together. *(Confirmed by the owner.)*

## Open questions

None.

## Size

About 230 changed lines: production about 100 (the `Job` description and limit 8, `AddJob` and a result that can hold both problems 30, the context mapping 4, the migration file 25, page model 15, page 10, styles 8), tests about 130 (use case tests 35, storage tests with the migration list and count updates 25, the old-job migration test 20, page tests for the description 35, changes to existing page tests that match the list item's markup 10, the extended page style test 5), test infrastructure 0, configuration and docs 0.

## Notes for the implementer

- Build after #175 has merged: the form is then above the list and `AccessApp.SubmitFormAsync` fails a test that posts a field the form lacks, so the posted field is named "Description". Don't redo either.
- Read ADR 0002 (migrations), ADR 0005 (house scope) and `docs/specs/5-add-and-see-jobs.md` and `docs/specs/166-store-jobs.md`.
- Existing code: `Job(JobId Id, HouseId HouseId, string Title, DateTimeOffset Created)` in Core, `AddJob.AddAsync(HouseId, string?, CancellationToken)` returning `AddJobResult(AddJobProblem, Job?)` and stopping at the first problem, `HouseTodoListDbContext` (the `Jobs` mapping), `JobRepository`, `Pages/Index.cshtml` and `Index.cshtml.cs`, and the layout's inline styles. Add the description as an optional trailing `string? Description = null` on `Job`, so existing `new Job(...)` calls in tests keep compiling.
- `AddJobResult` must report a title problem and a description problem together. Its shape is yours to choose (for example a title problem and a description problem each with a `None`, or a set of problems). `AddJob.AddAsync` must check both before returning, and the page model must show a message for each. Update the comments on `AddJob`, `AddJobProblem` and `AddJobResult` that speak only of the title, and the existing tests that build or read the result.
- Normalise `\r\n` and then a lone `\r` to `\n` in Core before counting and storing, so the page stays thin. Bind the description with `ConvertEmptyStringToNull = false`, as `Title` is.
- Add one EF Core migration in Adapters (ADR 0002): a nullable text column with `HasMaxLength` 2,000 (use `Job.DescriptionMaxLength`). Tests that assert the migrations need updating: `StorageTests` (the applied list in `TheFirstStartCreatesTheDatabaseAndTheHouse`, the count of 3 in `StartingAgainKeepsTheSameHouseAndMigration`), `JobStorageTests` (the count of 3 in `AJobSurvivesARestartWithoutReapplyingMigrations`) and `IdStorageTests.AnExistingDatabaseIsReadableWithNoDataChange` (it asserts the exact list). `EveryMigrationRollsBackToAnEmptyDatabaseAndReapplies` must still pass.
- Scenario 10's test migrates a database only as far as `CreateJobs`, inserts the old job with SQL, then migrates the rest and reads the job back. Don't test it with a new job that has no description.
- Styles: the form's rule `form label, form input, form button` and `form input` select `input`, not `textarea`. Extend them to the `textarea`, so it gets full width, a 44px minimum height and `rem` text. Add `white-space: pre-line` and `overflow-wrap: anywhere` for the description, never raw markup. Extend the existing page style test, `ThePageStatesAPhoneLayoutWithRemTextAndBigTapTargets` in `JobsPageTests`, rather than adding a new kind of test: it must check that the `textarea` is covered by the form's rules, and that the rule applied to the description contains `white-space: pre-line`, so that removing the line-break style fails a test.
- Existing page tests match the list item's exact markup (`job-title` list items in `JobsPageTests`); update them and count it in the estimate.
- Tests: xUnit `Assert`, hand-written fakes, PascalCase sentence names, no arrange/act/assert comments. Inject `TimeProvider`.
- No guardrail file needs to change and no new package is needed.
