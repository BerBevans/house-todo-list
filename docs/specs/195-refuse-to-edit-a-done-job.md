## Summary

A member who opens or saves the edit page of a done job is refused with a 409 and a short message telling them to bring the job back from the list first. This holds even from an old tab or a typed address, because the save checks the job's state when it is posted. It is the last part of #7 (mark done and undo are already built).

## Acceptance criteria

The rules these scenarios follow from:

- A done job can't be edited. Opening `/jobs/{id}/edit` or posting to it for a done job of the member's house answers 409, shows the message below and no form, and changes nothing.
- On a post, the job's state is checked when the post is handled, not when the page was loaded. The check comes before the text is checked, so a done job is refused with 409 whatever was typed, including a blank or too-long title or description. No field message is shown for it.
- The update that stores an edit matches only an open job of the member's house, by ID and house in the same statement. If no row matched, the job is looked up again: one the house has that is done is a 409, otherwise a 404. So a job marked done between the lookup and the update is still not changed.
- A job that is missing, deleted, belongs to another house (done or not) or has an ID that doesn't parse answers 404, as today. Lookup comes first, so a missing job is a 404 whatever its state elsewhere.
- An open job's edit page, its save and every message on it don't change.
- Nothing is built to keep what the member typed for a done job.

Names on the done page (`/jobs/{id}/edit` for a done job):

- The heading is "Edit job", as today.
- One paragraph with `id="job-done"` and `role="alert"`. On opening (GET) its text is exactly "This job is done. Bring it back from the list to edit it." After a save (POST) its text is exactly "This job is done. Bring it back from the list to edit it. Nothing was saved."
- One link "Back to the list" to `/`, with class `cancel` so it takes the existing 44px tap-target style. The page has no "Cancel" link, no form, no "Title" or "Description (optional)" field and no "Save changes" button.

### 1. Opening a done job's edit page

- **Given** a signed-in member and a done job "Fix the leaking tap" in their house
- **When** they open its `/jobs/{id}/edit`
- **Then** the answer is 409, with the heading "Edit job", `#job-done` holding "This job is done. Bring it back from the list to edit it.", and the link "Back to the list" to `/`. There is no form, field or button.

### 2. Saving a done job

- **Given** a done job, and a member who posts to its edit address with a valid anti-forgery token and a valid new title and description
- **When** the post is handled
- **Then** the answer is 409, `#job-done` holds "This job is done. Bring it back from the list to edit it. Nothing was saved.", there is no form, and the stored job is exactly as it was.

### 3. Text that would be refused anyway

- **Given** a done job
- **When** a member posts an empty title, or a title of 201 characters, or a description of 2,001 characters, or all of them
- **Then** the answer is 409 with the same message as scenario 2, no "Enter a title." or length message and no `Title-error` or `Description-error` element, and the stored job is as it was.

### 4. The job was marked done after the page was opened

- **Given** a member has the edit page of an open job open, and the job is then marked done (in another tab or by the other member)
- **When** they press "Save changes"
- **Then** the answer is 409 with the scenario 2 message, and the job keeps its old title and description.

### 5. The job is marked done between the lookup and the update

- **Given** an open job that is found at the start of a post but is marked done before the update (a test does this through the fake repository, between the find and the update)
- **When** a member posts a valid edit
- **Then** the answer is 409 with the scenario 2 message and nothing is stored.

### 6. Brought back, a job can be edited again

- **Given** a job that was done and has been brought back
- **When** a member opens its edit page and saves a valid change
- **Then** the page is the normal edit form, and the save redirects to `/` and stores the change.

### 7. Missing, deleted or another house's job is still a 404

- **Given** an ID that matches no job, a job another house has (open and done), a job deleted after the page was opened, or text that isn't an ID
- **When** a member opens its edit page, or posts to it with a valid anti-forgery token and valid or invalid text
- **Then** the answer is 404 and nothing is stored. A job deleted between the lookup and the update is also a 404.

### 8. Someone who isn't a member, or a post without a valid token

- **Given** a done job
- **When** a signed-in non-member opens or posts to its edit address, or a member posts with a missing or invalid anti-forgery token
- **Then** the non-member gets the existing 403 for both, the member without a valid token gets 400, and the job is unchanged. The token is checked before the page's handler, so the 400 comes whatever the job's state.

### 9. The repository's update touches only an open job of the house

- **Given** a real database with house A's open job, house A's done job, and house B's open job, each with a title and a description
- **When** the repository is asked to update each of them with house A's ID and new text, and house B's open job with house A's ID
- **Then** only house A's open job reports a match and takes the new text. The done job and house B's job report no match and keep their title, description, state and creation time. A done job's text is unchanged after the call.

## Out of scope

- The "Done", "Undo" and "Delete" actions and the list page; the list already shows no "Edit" link on a done job.
- Keeping what the member typed, or any way to reopen the job from the edit page.
- A different message for different state changes, or a message on the list.
- Any change to the open job's edit page, its messages or the title and description rules.
- Any schema change or migration.
- Any change to guardrail files.

## Assumptions

1. A done job's edit page answers 409 on both opening and saving, with the message text from the issue. *(Confirmed by the owner: decided 2026-12-24.)*
2. The paragraph is `id="job-done"` with `role="alert"`, matching the existing messages. *(Unconfirmed: it needs a name to be found, and `role="alert"` is what the other messages on this page use.)*
3. The link is called "Back to the list", with class `cancel`, to keep the 44px tap target; the open page's "Cancel" is kept for the open page only. *(Unconfirmed: the issue asks for a link back to the list, without a name.)*
4. The update itself refuses a done job (open-only in the same statement) so there is no gap between the check and the write. *(Unconfirmed: the issue asks that the check be made at save time; this closes the race with little extra code.)*
5. The heading stays "Edit job" on the done page. *(Unconfirmed: the page is still the edit page, and nothing in the issue asks for another.)*
6. `IJobRepository.UpdateAsync` keeps its signature and now returns true only when an open job of the house matched; its doc comment says so. *(Unconfirmed: keeps the change small.)*

## Open questions

None.

## Size

About 230 changed lines: production 40 (logic and wiring), tests 180, test infrastructure 10, configuration and docs 0.

Nine new scenarios at 20 lines each. Scenario 6 and the open-page behaviour are mostly covered by existing tests, so no extra is added for them.

## Notes for the implementer

- Fit what is on `main`: `EditJob` in Core (`EditAsync` finds, checks the text, then updates), `IJobRepository.UpdateAsync` and `JobRepository` in Adapters, `Pages/EditJob.cshtml` and `EditJob.cshtml.cs`, and `FakeJobRepository` in the unit tests.
- `EditJobResult(bool Found, ...)` needs a way to say "done". After the first find, return done before `JobText.Check`. When `UpdateAsync` returns false, find again: a done job is "done", anything else not found. Keep the handler thin: 404 for not found, set `Response.StatusCode = 409` and return `Page()` for done, with the view showing the paragraph and link instead of the form when the model says the job is done.
- `Job.Done` already exists, and `ReopenAsync` and `MarkDoneAsync` are built, so tests can use them.
- The fake repository's update must match open jobs only, like the real one, and needs a way to mark a job done after the find (like `RemoveWhenFound`).
- Don't print the message from a field-error path: for a done job there is no `Title-error` or `Description-error`.
- ADR 0005: scope every query by house; test storage in `HouseTodoList.IntegrationTests` (`JobStorageTests`), with a done job and another house's job so a statement that drops the state or the house fails.
- Look at `docs/specs/6-edit-a-job.md` (the edit page, 404 and 400 rules), `docs/specs/7-mark-jobs-done.md` and `docs/specs/194-bring-a-done-job-back.md`. Existing edit tests are in `EditJobPageTests`; reuse `app.SubmitFormAsync` and `app.PostWithTokenFromAsync`. `SubmitFormAsync` needs a 200 page, so use `PostWithTokenFromAsync` for the 409 posts.
- No new endpoint, package or guardrail change is needed; `MembershipGateRules` covers the gate as it is.
