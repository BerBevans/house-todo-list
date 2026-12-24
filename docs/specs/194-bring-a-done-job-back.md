## Summary

A signed-in house member can press "Undo" on a done job on `/` to bring it back to the open list, so a job marked done by accident isn't stuck. This is the second part of #7 (mark done is #7, refusing to edit a done job is #195). The issue also carries test fixes to existing tests and one new test.

## Acceptance criteria

The rules these scenarios follow from:

- A job is either open or done. Undo makes a done job open again, and nothing else about it changes (title, description, creation time, ID). Nothing is stored about when it was done, so nothing is cleared.
- The list on `/` keeps its two groups: `#open-jobs` first, then the heading "Done jobs" (`id="done-heading"`) and `#done-jobs`. Each group is oldest first by creation time, ties by ID. A reopened job therefore lands in the open list at the place its creation time gives, not at the end. The heading and its list appear only when at least one job is done; with jobs but none open the page shows "No open jobs." (`id="no-open-jobs"`), all as today.
- A done job's row shows its title, its description (if any) and one button that shows "Undo", with the accessible name (`aria-label`) "Undo " followed by the title, for example "Undo Fix the leaking tap". It has no "Edit" link, no "Delete" button and no other button. The button sits in its own form, which posts to `/` with the page handler `undo` (`/?handler=undo`), carries the job's ID in a hidden field named `job` (value `job.Id.Value`) and the anti-forgery token. It comes after the title and description.
- An open job's row is as today: title, description, "Edit", "Mark done " + title (shown as "Done"), "Delete " + title. Nothing about open rows changes.
- Undo changes the one job whose ID is the posted one and whose house is the signed-in member's house; the ID and the house are matched in the same statement, and the repository reports whether a row matched. Undoing a job that is already open is not an error: it matches, changes nothing and redirects as usual.
- A successful undo redirects to `/` with no message.
- The job ID is read only from the posted `job` field. An ID in the address (query string) never stands in for it.
- A post with a valid anti-forgery token whose job doesn't exist, belongs to another house, or whose `job` field is missing, empty or not a valid GUID answers 404, the same in every case, and nothing changes. A post without a valid anti-forgery token answers 400 and changes nothing.

### 1. Bring a done job back

- **Given** a signed-in member and a house with the done job "Fix the leaking tap" and the open job "Buy new bath"
- **When** they open `/` and press the button named "Undo Fix the leaking tap"
- **Then** they are redirected to `/` with no message. Both jobs are in `#open-jobs`, and "Fix the leaking tap" has its "Edit" link, its "Mark done Fix the leaking tap" button and its "Delete Fix the leaking tap" button.

### 2. The job returns to its place by creation time

- **Given** jobs created in this order: A (open), B (done), C (open), with titles chosen so that creation order differs from alphabetical order (for example "Paint hall", "Fix tap", "Mend gutter")
- **When** the member presses Undo on B
- **Then** `#open-jobs` lists A, B, C in creation order, not B last.

### 3. The heading goes with the last done job

- **Given** exactly one done job and some open jobs
- **When** the member presses its Undo button
- **Then** the page has no "Done jobs" heading and no `#done-jobs`. With a second done job still present, the heading and `#done-jobs` stay and list only that one.

### 4. Each Undo button acts on its own job

- **Given** two done jobs with the same title "Fix the leaking tap", and a third done job
- **When** a member opens `/`
- **Then** each done row has its own Undo form carrying that row's job ID, and pressing one reopens that job only, using the ID its form carries. The other two stay done.

### 5. Undoing a job that is already open

- **Given** a job brought back in another tab since this page loaded
- **When** the member presses the stale "Undo" button
- **Then** they are redirected to `/` with no message, and the job is still open.

### 6. A job that is gone, from another house, or has a bad ID

- **Given** a signed-in member with one of the house's done jobs on the page
- **When** they post to `/?handler=undo` with a valid anti-forgery token and a job ID that isn't stored, belongs to another house (done there), is missing, is empty, or is not a GUID (such as "abc")
- **Then** the answer is 404 in every case, and every stored job keeps its state.

### 7. No valid anti-forgery token

- **Given** a signed-in member and a stored done job
- **When** an undo is posted for it, or for any other ID, without a valid anti-forgery token
- **Then** the answer is 400 and the job stays done.

### 8. The repository changes only inside one house, and only the state

- **Given** a real database with a done job in house A, and two done jobs in house B (B1 and B2), every one with a title, a non-empty description and its own creation time
- **When** the repository is asked to reopen B1 by its ID with house A's ID, then with house B's ID, then again with house B's ID
- **Then** the call with house A's ID reports no row matched and changes nothing. Both calls with house B's ID report a row matched. B1 read back from the file is open, with its title, description and creation time unchanged. B2 and house A's job are still done, with their titles, descriptions and creation times unchanged.

### 9. A stranger gets no access

- **Given** someone signed in through Access who isn't a member
- **When** they post to `/?handler=undo`
- **Then** they get the holding page with a 403 and nothing changes. This is the existing gate; `MembershipGateRules` walks `/` with POST.

### Test fixes

These change tests and comments only, and none is a fault in the page. They are required, but are not scenarios.

- **T1.** In `DeleteJobPageTests`, rename `TheDeleteButtonIsOnItsOwnLineAtLeast1RemBelowTheEditLink`, which now checks that Delete comes below the Done button, to say that (for example `TheDeleteButtonIsOnItsOwnLineAtLeast1RemBelowTheDoneButton`).
- **T2.** In `JobStorageTests`, `AJobIsMarkedDoneOnlyThroughItsOwnHouseAndNoOtherJobChanges` gives its three jobs descriptions, so that a statement that wiped the description when marking done would fail.
- **T3.** In `JobStorageTests`, a test deletes a done job through the real repository and reads back that it is gone, with the other jobs unchanged.
- **T4.** In `DoneJobPageTests`, `OpenJobsComeFirstAndDoneJobsFollowUnderTheirOwnHeadingEachOldestFirst` uses titles whose alphabetical order differs from creation order within both groups, so sorting by title would fail it.
- **T5.** In `DoneJobPageTests`, `PressingDoneMovesTheJobUnderDoneJobsWithNoControlsAndNoMessage` checks that a done row has no `a`, `button`, `form` or `input` element, which is now wrong. Change that assertion to expect exactly the Undo form (one form, its hidden `job` and token fields, one button) and nothing else, keep its check that no message is shown, and rename the test to say so (for example `PressingDoneMovesTheJobUnderDoneJobsWithOnlyAnUndoButtonAndNoMessage`).
- **T6.** In `UndoJobPageTests`, add a test that a job ID in the address doesn't stand in for a missing `job` field: a post to `/?handler=undo&job=<the done job's ID>` with a valid anti-forgery token and no `job` field answers 404, and the job stays done. Follow `AnIdInTheAddressDoesNotMarkAJobWhenTheFieldIsMissing` in `DoneJobPageTests`.
- **T7.** In `Index.cshtml.cs`, put back the space the change removed from the summary of `HouseOfMemberAsync`, so that it reads "The signed-in member's house. The membership gate has already refused…" and the line drops out of the diff.

## Out of scope

- Refusing to edit a done job, or any change to the edit page or `EditJob` (#195).
- Any change to the "Done" or "Delete" handlers, or to open rows.
- A confirmation step, a message after undoing, or striking through done titles.
- A general set-state method, richer statuses, or a "done" time.
- Any schema change or migration: `Done` already exists.
- Any change to guardrail files.

## Assumptions

1. The button reads "Undo" with the accessible name "Undo " + title, as the issue says. *(Confirmed by the owner: it is in the issue's notes.)*
2. The repository port gets `Task<bool> ReopenAsync(HouseId houseId, JobId jobId, CancellationToken)`, one `ExecuteUpdateAsync` setting `Done` to false, matching house and ID, true when a row matched. The handler `OnPostUndoAsync` calls it directly, as the done and delete handlers do. *(Confirmed: built that way in the implementer's PR #202, and the owner raised no objection.)*
3. The Undo button keeps the default form button spacing, with no extra top margin, since nothing sits below it that a stray tap could hit. It has class `job-undo`. *(Confirmed: built that way in PR #202, and the owner raised no objection.)*

## Open questions

None.

## Size

About 295 changed lines: production 40 (logic and wiring), tests 245, test infrastructure 10, configuration and docs 0.

The implementer's PR #202 came to 283 changed lines before T6. T6 adds about 12 lines of test and T7 removes one line from the diff. This is above the 250 limit, so the outcome is `split` unless the owner approves one PR of up to 400 lines.

## Notes for the implementer

- Fit what is on `main`: `IJobRepository` in Core, `JobRepository` in Adapters (`MarkDoneAsync` is the shape to copy), and `Index.cshtml` and `Index.cshtml.cs` in Web (`OnPostDoneAsync` is the shape for the handler: parse with `JobId.TryParse`, 404 on a bad ID or no match, otherwise `RedirectToPage()`). Take the parameter as `[FromForm] string? job`, which satisfies `TypedIdRules` and keeps the address from supplying the ID. Keep it thin.
- `docs/specs/7-mark-jobs-done.md` and `docs/specs/185-delete-a-job.md` are the patterns for the row forms, the `job` field, the 404 and 400 rules and the page tests. The page tests are in `DoneJobPageTests` (helpers `app.PressAsync`, `app.LoadButtonAsync`, `app.SubmitFormAsync`, `app.PostWithTokenFromAsync`, `TestForms.FormsWithButton`); the storage tests in `JobStorageTests`.
- `FakeJobRepository` needs `ReopenAsync`, matching house and ID.
- ADR 0005: every query is scoped to the house. Test storage in `HouseTodoList.IntegrationTests` with two jobs in house B so a statement that drops the ID can't pass, and give every job a description so a statement that wipes it fails.
- No new endpoint is mapped and no package is needed, so `MembershipGateRules` covers the gate unchanged. Don't touch `.github/`, `Directory.*`, `.editorconfig` or the `*.ArchitectureTests` projects.
- Tests use `AccessApp`, `FakeJobRepository` and the stub issuer, with no assertion library, named as sentences, with blank lines between arrange, act and assert and no comments marking them.
