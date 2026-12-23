## Summary

A signed-in house member can delete a job from the list on `/` by pressing the "Delete" button on its row, for a job added by mistake. Either member can delete any job of their house. Deleting is permanent: there is no confirmation and no undo, and the nightly backups are the safety net.

## Acceptance criteria

The rules these scenarios follow from:

- Every job's row on `/` has a form with a button. The button shows "Delete" and its accessible name (`aria-label`) is "Delete " followed by the job's title, for example "Delete Fix the leaking tap". Two jobs with the same title have the same name, and that is fine. The "Edit" link keeps its own name, "Edit " followed by the title.
- The row's form posts to `/` with the page handler `delete` (`/?handler=delete`) and carries the job's ID in a hidden field named `job`, whose value is `job.Id.Value`, plus the anti-forgery token. The add form keeps posting to the default handler.
- A delete removes the one job whose ID is the posted one and whose house is the signed-in member's house. The ID and the house are matched in the same statement, and the repository reports whether a row matched.
- A post with a valid anti-forgery token whose job no longer exists, belongs to another house, or whose `job` field is missing, empty or not a valid GUID answers 404, the same in every case, and nothing changes.
- A successful delete redirects to `/` with no message, and the list then no longer shows the job.
- A post without a valid anti-forgery token answers 400 and deletes nothing, whatever the ID is. The 404 rule above applies only once the token is valid.
- Either member of the house can delete any job of the house, whoever added it.
- On each row the "Delete" button sits below the "Edit" link, on its own line, with at least 1rem of space between the two, because a delete has no confirmation. The button keeps the 44px tap target the existing `form button` rule gives it.

### 1. Delete a job

- **Given** a signed-in member and a house with the jobs "Fix the leaking tap" and "Buy new bath"
- **When** they open `/` and press the button named "Delete Fix the leaking tap"
- **Then** they are redirected to `/` with no message, and the list shows only "Buy new bath". "Fix the leaking tap" is no longer stored.

### 2. Each row's button deletes its own job

- **Given** a house with three jobs, one of them with the same title as another
- **When** a member opens `/`
- **Then** each row has its own form with its own "Delete" button, named "Delete" followed by that job's title, and each form carries that row's job ID. Pressing one deletes that job only, using the ID its form carries.

### 3. The other member can delete it

- **Given** owner A added "Buy new bath", and owner B is signed in to the same house
- **When** owner B presses "Delete Buy new bath"
- **Then** the job is deleted.

### 4. A job that is already gone

- **Given** a signed-in member, and a job whose ID is not stored (for example deleted in another tab since the page loaded), while one of the house's other jobs is on the page
- **When** they post a delete for that ID with a valid anti-forgery token
- **Then** the answer is 404, and the house's jobs are all still stored.

### 5. Another house's job

- **Given** a job that belongs to another house, and a signed-in member of a different house whose list has a job on the page
- **When** the member posts a delete with that job's ID and a valid anti-forgery token
- **Then** the answer is 404, and the job is still stored.

### 6. A missing or malformed ID

- **Given** a signed-in member, and one of the house's jobs on the page
- **When** they post a delete with a valid anti-forgery token and no `job` field, an empty one, or one that is not a GUID (such as "abc")
- **Then** the answer is 404, and the house's job is still stored.

### 7. No valid anti-forgery token

- **Given** a signed-in member and a stored job
- **When** a delete is posted for it, or for any other ID, without a valid anti-forgery token
- **Then** the answer is 400, and the job is still stored.

### 8. The repository deletes only inside one house

- **Given** a real database with a job in house A, and two jobs in house B (B1 and B2)
- **When** the repository is asked to delete B1 by its ID with house A's ID, then with house B's ID
- **Then** the first call reports no row matched, and B1, B2 and house A's job are all still stored. The second reports a row matched, B1 is gone, and B2 and house A's job are still stored.

### 9. A stranger gets no access

- **Given** someone signed in through Access who isn't a member
- **When** they post a delete
- **Then** they get the holding page with a 403, and nothing is deleted. This is the existing gate; `MembershipGateRules` walks `/` with POST.

### 10. The button sits clear of "Edit"

- **Given** a job's row on `/`
- **When** a member looks at it
- **Then** the "Delete" button is on its own line below the "Edit" link, with at least 1rem between them. A test can prove only that the stylesheet states this space, not how a browser lays it out.

## Out of scope

- Marking jobs done (#7), undoing a delete, deleting several jobs at once, and a confirmation step.
- A message after a delete, and soft deletion or an archive.
- Pressing "Delete" twice quickly: the second post can show the 404 page although the job was deleted. That is accepted.
- Any change to guardrail files.

## Assumptions

1. The handler parameter is a string named `job`, which satisfies `TypedIdRules`. It is turned into a `JobId` with `JobId.TryParse(string? text, out JobId id)`, which #6 added to Core (it accepts what `Guid.TryParse` accepts, so null, empty and "abc" fail). This issue adds neither it nor tests for it. Each row's hidden `job` field holds `job.Id.Value`. *(Confirmed by the owner.)*
2. The repository gets `Task<bool> DeleteAsync(HouseId houseId, JobId jobId, CancellationToken)`, which deletes with one statement matching both (`ExecuteDeleteAsync`) and returns whether a row matched. *(Confirmed by the owner.)*
3. The handler calls the repository directly, as the page already does for listing; no new use case is added. *(Confirmed by the owner.)*
4. The 404 for every failing case is `NotFound()` with no body that differs between cases. *(Confirmed by the owner.)*
5. No new tap-target rule is needed, because the existing `form button` rule gives 44px. The "Delete" button is a block below the inline "Edit" link, and its top margin is raised to at least 1rem by a rule in the page's own styles in `_Layout.cshtml`. *(Confirmed by the owner.)*

## Open questions

None.

## Size

About 225 changed lines: production 30 (repository port and adapter 7, handler 10, row form 7, spacing rule 3, comment fix 3), tests 165, test infrastructure 30, configuration and docs 0.

Tests start from 20 lines for each of the 10 scenarios, less 20 because scenario 9 is covered by the existing gate walk, and more for the several cases in scenarios 6 and 7 and the second house B job in scenario 8. Test infrastructure is the fake's `DeleteAsync` (10) and the helper that posts the form holding a named button (20).

## Notes for the implementer

- #6 is merged (#188). On `main`: `JobId.TryParse(string?, out JobId)` is in Core; each row in `src/HouseTodoList.Web/Pages/Index.cshtml` has `<a class="job-edit" ... aria-label="Edit @job.Title">Edit</a>`; and `IndexModel` in `Index.cshtml.cs` has `OnGetAsync`, a default `OnPostAsync` for the add form and `HouseOfMemberAsync`. Add the delete form to the `<li>` after the "Edit" link, without changing the link.
- Add `OnPostDeleteAsync(string? job, CancellationToken)`: parse with `JobId.TryParse`, answer `NotFound()` if it fails, find the house with `HouseOfMemberAsync`, call `DeleteAsync`, answer `NotFound()` if no row matched, otherwise `RedirectToPage()`. Keep it thin. Razor Pages' automatic anti-forgery validation answers 400 before the handler runs; the form tag helper adds the token to each row's form (`<form method="post" asp-page-handler="delete">` or the equivalent).
- Styles: `_Layout.cshtml` has `form button { display: block; min-height: 44px; margin-top: 0.5rem; ... }`, which every form's button picks up, and `.job-edit` is `inline-flex`. So a form after the link starts on its own line, and the button's inherited margin is only 0.5rem. Add a rule for the delete button with a top margin of at least 1rem, with a specificity above `form button`. The Edit link's own 44px height stays.
- Add `DeleteAsync` to `IJobRepository` in `HouseTodoList.Core` (named `jobId`, like `FindAsync` and `UpdateAsync`), implement it in `JobRepository` in Adapters with `ExecuteDeleteAsync` filtered by house and ID, returning whether a row matched, and add it to `FakeJobRepository` in the unit tests, where it must also match both the house and the ID. ADR 0005 applies. Test it in `HouseTodoList.IntegrationTests` against the real repository (scenario 8). A storage test with one job per house can pass even when the ID is left out of the statement, which is why house B has two jobs.
- `FakeJobRepository.Remove` is commented "Removes a job, as nothing in the app can yet." That is untrue once this ships: update the comment (for example to say the tests use it to remove a job behind the page's back), and `DeleteAsync` may call it or share its code.
- Page tests: `AccessApp.SubmitFormAsync` takes a path and fields and doesn't tell forms apart. Add the smallest helper that finds the form containing the button with a given accessible name and posts that form's own hidden fields (including `job`) with the anti-forgery token. The page test must not supply the ID itself, so that it fails if a row carries the wrong ID. Scenarios 4 to 6 need no other helper: post to `/?handler=delete` through `SubmitFormAsync`, which loads that path and finds `job` among the page's field names when one of the house's jobs is on it, so the test can post any value for it, or leave it out. That job also proves nothing changed. Scenario 7 posts without a valid anti-forgery token (for example through `AccessApp.SendAsync` with a request built by hand).
- Tests use the stub issuer through `AccessApp` and `FakeJobRepository`, with no assertion library, and are named as sentences.
- No new endpoint is mapped (the handler is on `/`), so `MembershipGateRules` covers the gate unchanged. Do not touch `.github/`, `Directory.*`, `.editorconfig` or the `*.ArchitectureTests` projects. No guardrail file needs to change and no package is needed.
