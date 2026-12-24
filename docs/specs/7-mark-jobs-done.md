## Summary

A signed-in house member can mark a job done with a button on its row on `/`. Done jobs are listed in their own group below the open jobs, so the list reads as what is left to do first, and a done row has no controls. This is the first part of #7; undo is #194 and refusing to edit a done job is #195.

## Acceptance criteria

The rules these scenarios follow from:

- A job is either open or done, and a new job is open. Only that is stored, not when it was done. Jobs that exist before this ships are open.
- The list on `/` has two groups. Open jobs come first, in an unordered list with `id="open-jobs"`. Done jobs come after them, under a heading "Done jobs" (`<h2 id="done-heading">`), in an unordered list with `id="done-jobs"`. Each group is oldest first (by creation time, ties by ID), as the list is today. The heading and its list appear only when at least one job is done.
- With no jobs at all, `/` shows "No jobs yet." as today. With jobs but none open, the place of the open list shows "No open jobs." (a paragraph with `id="no-open-jobs"`), followed by the done group.
- An open job's row has what it has today (title, description, an "Edit" link named "Edit " plus the title, a "Delete" button named "Delete " plus the title) and also a button that shows "Done", whose accessible name (`aria-label`) is "Mark done " followed by the title, for example "Mark done Fix the leaking tap". It sits in its own form, which posts to `/` with the page handler `done` (`/?handler=done`), carries the job's ID in a hidden field named `job` (value `job.Id.Value`) and the anti-forgery token. In the row it comes after the "Edit" link and before the "Delete" form.
- A done job's row shows the title and description and nothing else: no "Edit" link, no "Delete" button, no other button or form.
- Marking done changes the one job whose ID is the posted one and whose house is the signed-in member's house; the ID and the house are matched in the same statement, and the repository reports whether a row matched. Marking a job that is already done is not an error: it matches, changes nothing and redirects as usual.
- A successful mark-done redirects to `/` with no message.
- A post with a valid anti-forgery token whose job doesn't exist, belongs to another house, or whose `job` field is missing, empty or not a valid GUID answers 404, the same in every case, and nothing changes. A post without a valid anti-forgery token answers 400 and changes nothing.
- The existing delete handler doesn't look at whether a job is done: a delete posted for a done job (for example from a page loaded before it was marked done) deletes it, as for an open job (owner's decision 3). This issue doesn't change that handler.

### 1. Mark a job done

- **Given** a signed-in member and a house with the open jobs "Fix the leaking tap" and "Buy new bath"
- **When** they open `/` and press the button named "Mark done Fix the leaking tap"
- **Then** they are redirected to `/` with no message. "Buy new bath" is in the open list, and "Fix the leaking tap" is under "Done jobs" with no "Edit" link, no "Delete" button and no other button.

### 2. Open jobs first, done jobs below in their own group

- **Given** jobs created in this order: A (done), B (open), C (done), D (open)
- **When** a member opens `/`
- **Then** `#open-jobs` lists B then D, and below it the heading "Done jobs" and `#done-jobs` list A then C.

### 3. Each row's button acts on its own job

- **Given** a house with three open jobs, two of them with the same title
- **When** a member opens `/`
- **Then** each row has its own "Done" form carrying that row's job ID, and pressing one marks that job only, using the ID its form carries. The other two stay open.

### 4. No open jobs, and no jobs

- **Given** a house whose jobs are all done
- **When** a member opens `/`
- **Then** `#no-open-jobs` says "No open jobs." and the done group follows. With no jobs at all the page says "No jobs yet." and shows neither `#no-open-jobs` nor the "Done jobs" heading.

### 5. Marking a job that is already done

- **Given** a job marked done in another tab since this page loaded
- **When** the member presses the stale "Mark done" button
- **Then** they are redirected to `/` with no message, and the job is still done.

### 6. A job that is gone, from another house, or has a bad ID

- **Given** a signed-in member with one of the house's jobs on the page
- **When** they post to `/?handler=done` with a valid anti-forgery token and a job ID that isn't stored, belongs to another house, is missing, is empty, or is not a GUID (such as "abc")
- **Then** the answer is 404 in every case, and every stored job keeps its state.

### 7. No valid anti-forgery token

- **Given** a signed-in member and a stored open job
- **When** a mark-done is posted for it, or for any other ID, without a valid anti-forgery token
- **Then** the answer is 400 and the job stays open.

### 8. Delete still deletes a done job

- **Given** a member who loaded `/` while "Fix the leaking tap" was open, after which it was marked done
- **When** they press the old "Delete Fix the leaking tap" button
- **Then** the job is deleted and they are redirected to `/`.

### 9. The repository changes only inside one house

- **Given** a real database with a job in house A, and two jobs in house B (B1 and B2)
- **When** the repository is asked to mark B1 done by its ID with house A's ID, then with house B's ID
- **Then** the call with house A's ID reports no row matched and changes nothing. The call with house B's ID reports a row matched, B1 is done when read back from the file, and B2 and house A's job are still open.

### 10. Jobs stored before this change are open

- **Given** a database migrated to the schema before this change, holding a job
- **When** it is migrated to the new schema and the job is read
- **Then** the job is open.

### 11. A stranger gets no access

- **Given** someone signed in through Access who isn't a member
- **When** they post to `/?handler=done`
- **Then** they get the holding page with a 403 and nothing changes. This is the existing gate; `MembershipGateRules` walks `/` with POST.

## Out of scope

- Undo and everything about bringing a job back (#194). Until it ships, a done job can't be brought back. The owner accepts this, so it is not a fault in this issue.
- Any change to the edit page or `EditJob` (#195). Until it ships, a done job's edit page still opens and saves from an old tab or a typed address. The owner accepts this too.
- Don't build ahead: nothing goes in only because undo or the edit refusal will need it (no `Undo` button or handler, no general set-state method, no `Done` flag on `EditJobResult`).
- Clearing done jobs away for good (#186), richer statuses, a "done" time or who marked it, and done jobs ordered by when they were done.
- A confirmation step, a message after marking, or striking through done titles.
- Any change to the delete handler.
- Any change to guardrail files.

## Assumptions

1. Done and open are stored as one non-nullable boolean `Done` on `Job`, default false, added by an additive migration whose column defaults existing rows to false. `Job` gets a trailing optional `bool Done = false`, so existing constructions still compile. *(Confirmed by the owner: store only whether a job is done.)*
2. The repository port gets `Task<bool> MarkDoneAsync(HouseId houseId, JobId jobId, CancellationToken)`, one `ExecuteUpdateAsync` matching house and ID, true when a row matched. `ListAsync` is unchanged; the page splits its result into the two groups, keeping its order. The handler calls the repository directly, as the delete handler does. *(Confirmed by the owner.)*
3. The button reads "Done" and the group heading "Done jobs". *(Confirmed by the owner.)*
4. The "Done" button gets a top margin of 1rem, like the delete button, so a stray tap doesn't land on "Delete" below it. *(Confirmed by the owner: the spacing choice is fine.)*
5. The "Done" form sits between "Edit" and "Delete". *(Confirmed by the owner.)*
6. A done row shows the description as an open row does. *(Confirmed by the owner.)*

## Open questions

None.

## Size

About 290 changed lines: production 85 (logic and wiring), tests 180, test infrastructure 25, configuration and docs 0.

Tests start from 20 lines for each of the 11 scenarios (220), less 20 because scenario 11 is covered by the existing gate walk, and less 20 because scenarios 4 and 5 are small and share setup with others. Production: `Job` and the model 3, migration 30 (the owner's allowance, as `AddJobDescription` took), port and adapter 6, handler 10, `Index.cshtml` two groups and the button 28, page model split 4, spacing 4. Test infrastructure is the fake's `MarkDoneAsync` (10) and helpers for stale pages and the migration test (15).

This is above 250, but the owner has approved one PR of up to 400 lines, so the outcome is `complete`.

## Notes for the implementer

- Fit what is on `main`: `Job` in Core, `IJobRepository`, `JobRepository` and `HouseTodoListDbContext` in Adapters, and `Index.cshtml` and `Index.cshtml.cs` in Web. The delete spec `docs/specs/185-delete-a-job.md` is the pattern for the row forms, the `job` field, the 404 and 400 rules and the page tests (`AccessApp.SubmitFormAsync` and the helper that posts the form holding a named button). `_Layout.cshtml` has `form button { margin-top: 0.5rem }` and `.job-delete { margin-top: 1rem }`; give the Done button a matching rule. Keep the `jobs` class on both lists.
- ADR 0005: every query is scoped to the house. ADR 0002: schema changes are EF Core migrations, applied at startup. Test storage in `HouseTodoList.IntegrationTests` against the real repository, with two jobs in house B so a statement that drops the ID can't pass. Follow `AddJobDescription` for the shape of an additive migration and its test.
- `OnPostDoneAsync` takes `[FromForm] string? job` (a name that satisfies `TypedIdRules`), parses with `JobId.TryParse`, and answers as `OnPostDeleteAsync` does. Keep it thin.
- Don't touch `.github/`, `Directory.*`, `.editorconfig` or the `*.ArchitectureTests` projects. No package is needed. No new endpoint is mapped, so `MembershipGateRules` covers the gate unchanged.
- Tests use `AccessApp`, `FakeJobRepository` and the stub issuer, with no assertion library, named as sentences. `FakeJobRepository` needs `MarkDoneAsync`, matching house and ID.
