## Summary

A signed-in house member can press "Clear done jobs" under the "Done jobs" heading on `/` to delete every done job of their house in one go, so the list stays short. Done jobs stay visible, with their "Undo" button, until someone clears them. Clearing is permanent, as "Delete" is; undoing is the step that applies before clearing.

## Acceptance criteria

The rules these scenarios follow from:

- The "Done jobs" group (heading `id="done-heading"`, list `id="done-jobs"`) is shown only when at least one job is done, as today. When it is shown, it also holds one form directly after the heading and before the list. The form has one button that shows "Clear done jobs". Its accessible name is the same, "Clear done jobs", because there is only one on the page. The button has class `job-clear` and has no `aria-label`.
- The form posts to `/` with the page handler `ClearDone` (`/?handler=ClearDone`) and carries the anti-forgery token and no other field. No job ID is posted, so nothing in the address or the form chooses which jobs go.
- Clearing deletes every job whose house is the signed-in member's house and which is done at the moment of the statement, in one statement. It touches no open job, no other house's job, and no job's data except by deleting it. Either member can clear, whoever marked the jobs done. This includes a job marked done after the page was loaded.
- The repository reports how many jobs it deleted. Clearing when none is done is not an error: it deletes nothing and redirects as usual.
- A successful clear redirects to `/` with no message, and the list then shows no done job and no "Done jobs" heading.
- A post without a valid anti-forgery token answers 400 and deletes nothing.
- Open jobs keep their "Edit", "Done" and "Delete" buttons, and done rows keep only their "Undo" button. Nothing about the rows changes.
- The existing "Delete" handler, which deletes any job whether or not it is done, doesn't change.
- The "Clear done jobs" button sits on its own line, with at least 1rem of space above it and at least 1rem below it, because a clear can't be undone. The space below separates it from the first done row. The space above separates it from the last open row's buttons: the "Done jobs" heading sits between them, so the gap is at least 1rem plus the heading. The button keeps the 44px tap target the existing `form button` rule gives it.

### 1. Clear the done jobs

- **Given** a signed-in member and a house with the done jobs "Fix the leaking tap" and "Paint hall" and the open job "Buy new bath"
- **When** they open `/` and press the button named "Clear done jobs"
- **Then** they are redirected to `/` with no message. `#open-jobs` lists only "Buy new bath", and there is no "Done jobs" heading, no `#done-jobs` and no "Clear done jobs" button. The two done jobs are no longer stored, and "Buy new bath" is still stored and open.

### 2. The button shows only while there are done jobs

- **Given** a house with open jobs only, or with no jobs at all
- **When** a member opens `/`
- **Then** the page has no "Clear done jobs" button. With at least one done job, the page has exactly one, inside the "Done jobs" group, after the heading `#done-heading` and before `#done-jobs`.

### 3. Clearing the last jobs

- **Given** a house whose jobs are all done
- **When** a member presses "Clear done jobs"
- **Then** they are redirected to `/`, and the page says "No jobs yet." with no `#no-open-jobs`, no "Done jobs" heading and no `#done-jobs`.

### 4. Another house's done jobs are left alone

- **Given** a done job in another house, and a signed-in member of a different house with one done and one open job
- **When** the member presses "Clear done jobs"
- **Then** only the member's house's done job is deleted. The other house's done job is still stored and still done.

### 5. Clearing when nothing is done

- **Given** a signed-in member whose page was loaded while a job was done, after which that job was brought back with "Undo" in another tab, so no job is done
- **When** they press the stale "Clear done jobs" button
- **Then** they are redirected to `/` with no message, and every job is still stored and open.

### 6. A job marked done after the page loaded is cleared too

- **Given** a member whose page was loaded while "Fix the leaking tap" was open, after which it was marked done in another tab
- **When** they press "Clear done jobs" on a page loaded while some other job was done
- **Then** both done jobs are deleted. The button clears whatever is done when it is pressed.

### 7. No valid anti-forgery token

- **Given** a signed-in member and a stored done job
- **When** a clear is posted to `/?handler=ClearDone` without a valid anti-forgery token
- **Then** the answer is 400 and the job is still stored.

### 8. The repository clears only inside one house, and only done jobs

- **Given** a real database with a done job and an open job in house A, and in house B two done jobs (B1 and B2) and two open jobs (B3 and B4), every one with a title and a description
- **When** the repository is asked to clear house B's done jobs, and then house B's again
- **Then** the first call reports 2 deleted, and B1 and B2 are gone. B3 and B4 are still stored and open, with their titles and descriptions unchanged, and so are both of house A's jobs, one still done. The second call reports 0 and changes nothing.

### 9. A stranger gets no access

- **Given** someone signed in through Access who isn't a member
- **When** they post to `/?handler=ClearDone`
- **Then** they get the holding page with a 403 and nothing is deleted. This is the existing gate; `MembershipGateRules` walks `/` with POST.

### 10. The button sits clear of the rows around it

- **Given** a page with at least one open job and one done job
- **When** a member looks at it
- **Then** the "Clear done jobs" button is on its own line, after the "Done jobs" heading and before the first done row, with at least 1rem above and below it. A test can prove only that the markup places the form there and that the stylesheet states this space, not how a browser lays it out.

## Out of scope

- A confirmation step before clearing, and any undo of a clear. The nightly backups are the safety net.
- A message or a count after clearing.
- Clearing selected jobs, clearing by age, or hiding done jobs instead of deleting them.
- Any change to the "Delete", "Done" or "Undo" handlers or to a row's buttons, to the edit page, or to the order of the list.
- Updating `docs/product.md` (the owner is doing that in a PR of their own).
- Any change to guardrail files.

## Assumptions

1. There is no confirmation step, as for "Delete". *(Confirmed by the owner.)*
2. The button reads "Clear done jobs", to use the same word as the "Done jobs" heading and the "Done" button (this replaces the wording in the original request), and is placed after the "Done jobs" heading and before the list. *(Confirmed by the owner.)*
3. The handler is `OnPostClearDoneAsync(CancellationToken)`, which calls the repository directly as the other handlers do and always redirects to `/` once the token is valid. No use case is added. *(Confirmed by the owner.)*
4. The repository port gets `Task<int> ClearDoneAsync(HouseId houseId, CancellationToken)`, one `ExecuteDeleteAsync` filtered by house and `Done`, returning the number deleted. *(Confirmed by the owner.)*
5. The spacing is one rule in the page's own styles in `_Layout.cshtml`, next to `.job-done, .job-delete { margin-top: 1rem; }`: `.job-clear { margin: 1rem 0; }`, which gives 1rem above and below. The existing `form button` rule makes the button a block, so it is on its own line, and gives 44px. The class selector outranks `form button`'s margin. The owner asked for at least 1rem; the exact rule is mine. *(Unconfirmed: follows how "Delete" is specified and tested, but the owner hasn't seen this rule.)*

## Open questions

None.

## Size

About 207 changed lines: production 32 (logic and wiring: port and adapter 8, handler 7, the form 8, spacing rule 2, page model and comment 7), tests 165, test infrastructure 10, configuration and docs 0.

Tests start from 20 lines for each of the 10 scenarios (200), less 20 because scenario 9 is covered by the existing gate walk, less 15 because scenarios 5 and 6 share setup with others and scenario 10 is a short markup and stylesheet check. Test infrastructure is the fake's `ClearDoneAsync`.

## Notes for the implementer

- Fit what is on `main`: `IJobRepository` in Core, `JobRepository` in Adapters (`DeleteAsync` is the shape to copy), and `Index.cshtml` and `Index.cshtml.cs` in Web. In `Index.cshtml` the done group is the `if (doneJobs.Count > 0)` block. Add the form after `<h2 id="done-heading">`. Use `<form method="post" asp-page-handler="ClearDone">` so the tag helper adds the token. Update the summary on `IndexModel`.
- Spacing: `_Layout.cshtml` has `form button { ... margin-top: 0.5rem; ... }` and `.job-done, .job-delete { margin-top: 1rem; }`. Add the `.job-clear` rule beside the latter. `DeleteJobPageTests.TheDeleteButtonIsOnItsOwnLineAtLeast1RemBelowTheDoneButton` shows how that spacing is tested: it matches the markup order and the exact stylesheet text in the page. Do the same for scenario 10.
- `docs/specs/185-delete-a-job.md`, `docs/specs/7-mark-jobs-done.md` and `docs/specs/194-bring-a-done-job-back.md` are the patterns for the page tests (`AccessApp.PressAsync`, `LoadButtonAsync`, `SubmitFormAsync`, `PostWithTokenFromAsync`, `TestForms.FormsWithButton`) and for the storage tests in `JobStorageTests`.
- ADR 0005: every query is scoped to the house. Test storage in `HouseTodoList.IntegrationTests` against the real repository, with two done and two open jobs in house B, so a statement that drops the house, drops `Done` or stops at one row can't pass. Give every job a description.
- `FakeJobRepository` needs `ClearDoneAsync`, matching house and done.
- No new endpoint is mapped and no package is needed, so `MembershipGateRules` covers the gate unchanged. Don't touch `.github/`, `Directory.*`, `.editorconfig` or the `*.ArchitectureTests` projects.
- Tests use `AccessApp`, `FakeJobRepository` and the stub issuer, with no assertion library, named as sentences, with blank lines between arrange, act and assert and no comments marking them.
