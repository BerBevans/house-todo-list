## Summary

A signed-in member can change a job's title or description from an edit page, reached by an "Edit" link on each job in the list. An edit follows the same rules and messages as adding a job, using the shared checks that #184 puts in Core. This is the second of three issues: #184 (shared checks) is built first, and #185 (deleting) last. It depends on #184. It also adds `JobId.TryParse` in Core, which #185 reuses.

## Acceptance criteria

The rules these scenarios follow from:

- The title and description rules, their messages and their single shared check in Core come from #184, and this issue calls them. It doesn't redefine them: a title is trimmed, not empty and at most 200 characters (`Job.TitleMaxLength`); a description is optional, has `\r\n` and a lone `\r` turned into `\n`, is trimmed, means none when empty, and is at most 2,000 characters (`Job.DescriptionMaxLength`). Both fields are always checked, so both messages can show together.
- Either member of the house can edit any job of their house. A job of another house is treated as if it did not exist: every find and update is scoped by house (ADR 0005).
- An edit changes only the title and description. The job keeps its ID, house and created time, so its place in the list (oldest first, ties by ID) does not change. An emptied description is stored as null.
- The address of the edit page is `/jobs/{id}/edit`, where `{id}` is the job's GUID (`job.Id.Value`, in its usual text form). The route is a plain `{id}` with no constraint. The page model has no parameter or property named `id` (or ending `Id`) of type `string` or `Guid` (`TypedIdRules`): the handlers read the route value from `RouteData.Values["id"]`, or take it through a parameter with another name bound to the route's `id` (for example `[FromRoute(Name = "id")] string? jobKey`).
- `JobId.TryParse(string? text, out JobId id)` in Core turns text into a job ID. It succeeds for any text that `Guid.TryParse` accepts and fails, with a default ID, for null, empty or any other text. The edit page uses it on the route value.
- The update names the job's ID and its house in the same statement and reports whether a row matched. No match is a 404, never an exception.
- A refused edit saves nothing, answers 200, and both fields keep exactly what was typed.
- Titles and descriptions are shown as plain text, never markup. The edit form carries an anti-forgery token.
- A request for a job that doesn't exist, belongs to another house, or has an ID that doesn't parse answers 404 and changes nothing, whatever the posted title and description are. The job is looked up first. A post with a missing or invalid anti-forgery token answers 400 whatever the ID is, because the token is checked before the page's handler runs.

Names on the pages:

- On `/`, each job's list item gains a link "Edit" to `/jobs/{id}/edit`. Its accessible name is "Edit" followed by a space and the job's title (for example "Edit Fix the leaking tap"), set with `aria-label`. Two jobs with the same title get the same name; that is fine. Otherwise no two share a name. The "Add job" form is unchanged.
- The edit page is at `/jobs/{id}/edit`. It shows the heading "Edit job", a single-line field labelled "Title", a multi-line field labelled "Description (optional)", a button "Save changes" and a link "Cancel" to `/`. The fields start with the job's current title and description (empty if none). Each message is shown in a `role="alert"` paragraph and tied to its field with `aria-describedby`, using the same `id` values as the add form after #184.

### 1. Open the edit page

- **Given** a signed-in member and a job "Fix the leaking tap" with the description "Washer is worn."
- **When** they follow "Edit Fix the leaking tap" from `/`
- **Then** `/jobs/{id}/edit` shows "Title" holding "Fix the leaking tap" and "Description (optional)" holding "Washer is worn.". For a job with no description, "Description (optional)" is empty.

### 2. Edit the title and the description

- **Given** that job on the edit page
- **When** they change "Title" to "Mend the tap", "Description (optional)" to "New washer bought", and press "Save changes"
- **Then** they are redirected to `/`, and the list shows "Mend the tap" with "New washer bought" under it, in the same place as before, with the same ID and created time.

### 3. Remove the description

- **Given** a job with a description
- **When** they empty "Description (optional)", or leave only spaces and line breaks, and press "Save changes"
- **Then** the job has no description, and the list shows its title with nothing under it.

### 4. The same rules as adding

- **Given** the edit page
- **When** they save a title of exactly 200 characters, or a description of exactly 2,000 characters, or a description with `\r\n` between lines, or a title and description with spaces at each end
- **Then** each is accepted and stored as it would be when adding: trimmed, line breaks as `\n`, and each line break counted as one character.

### 5. A refused edit keeps what was typed

- **Given** the edit page for "Fix the leaking tap"
- **When** they press "Save changes" with "Title" empty and "Description (optional)" holding "Needs doing soon"
- **Then** the page answers 200, shows "Enter a title." beside "Title" with `aria-describedby` tying them together, both fields hold what was typed, and the stored job is unchanged.
- A title of 201 characters gives "The title must be 200 characters or fewer."; a description of 2,001 characters gives "The description must be 2,000 characters or fewer."; both wrong shows both messages, each beside its own field.

### 6. An edit that changes nothing

- **Given** the edit page for a job
- **When** they press "Save changes" without changing anything
- **Then** they are redirected to `/` and the job is as it was.

### 7. Cancel

- **Given** the edit page
- **When** they look at "Cancel"
- **Then** it is a link to `/`. (A test can prove only the link's target, not what a browser does with it.)

### 8. The job is missing or belongs to another house

- **Given** an ID that matches no job, or a job in another house, or an ID that isn't an ID at all
- **When** a member opens `/jobs/{id}/edit`, or posts "Save changes" to it with a valid anti-forgery token and a valid or an invalid title or description
- **Then** the answer is 404 and nothing is stored. The answer is the same for a job in another house as for one that never existed.

### 9. The job is deleted while it is being edited

- **Given** a member has the edit page open and the job is then removed. Nothing in the app can delete a job until #185, so the test removes it through the fake repository.
- **When** the member presses "Save changes", with a valid or an invalid title or description
- **Then** the answer is 404, no exception is raised, and nothing is stored.
- **Given** a job that is found at the start of a post but is gone by the time of the update, so the update matches no row (a test removes it through the fake repository, between the find and the update)
- **When** a member posts a valid edit
- **Then** the answer is 404, no exception is raised, and nothing is stored.

### 10. Opening or saving without access

- **Given** a signed-in person who isn't a member, or a post with no valid anti-forgery token
- **When** they open the edit page, or post to it
- **Then** a non-member gets 403 for both. A member whose post has a missing or invalid token gets 400 and nothing changes, whatever the ID. Opening the page needs no token.

### 11. Every query stays inside one house

- **Given** the real repository with a job in house A and another job in house B
- **When** the repository is asked, as house A, to find or update house B's job by its ID
- **Then** find returns nothing, update reports no match and changes nothing, and house B's job is still stored as it was (ADR 0005). The same finds and updates for house A's own job succeed.
- **And** an update of house A's own job leaves its created time, ID and house as they were, and an update with no description stores null for the description.

### 12. Two members edit the same job

- **Given** both members have the edit page open for one job
- **When** each saves a different title
- **Then** both saves succeed and the last one saved is what is stored.

### 13. The pages work on a phone

- **Given** a phone-width screen and the text size turned up
- **When** a member opens `/` or the edit page
- **Then** the edit page's fields and buttons follow the existing form styles (full width, `rem` text, at least 44px tall), the "Edit" link on `/` and the "Cancel" link on the edit page are each at least 44px tall and wide, and a long title still wraps instead of causing sideways scrolling.

### 14. Turning text into a job ID

- **Given** `JobId.TryParse`
- **When** it is given the text of a GUID (such as `job.Id.Value.ToString()`), null, an empty string, or text that isn't a GUID such as "abc"
- **Then** the first succeeds with that GUID's ID, and the others fail.

## Out of scope

- Deleting a job (#185), and the shared checks, the messages and `aria-describedby` on the add form (#184).
- Marking a job done, undoing it, and any "updated" time or history of edits.
- A message after a successful edit; the redirect to `/` has no anchor or message.
- Changing the order of the list, or the rules for titles and descriptions.
- Any change to guardrail files, including `MembershipGateRules`.

## Assumptions

1. The edit page is its own page at `/jobs/{id}/edit`, not an inline form on the list. *(Confirmed by the owner.)*
2. A missing job or one in another house gives 404 on the edit page, with no difference between the two. *(Confirmed by the owner.)*
3. A successful edit redirects to `/` with no anchor or message, as an add does. *(Confirmed by the owner.)*
4. The edit link is named "Edit" followed by the job's title with `aria-label`. Names are unique unless two jobs share a title, which is fine. *(Confirmed by the owner.)*
5. Neither the job's created time nor its place in the list changes when edited. *(Confirmed by the owner.)*
6. If both members edit the same job, the last save wins. *(Confirmed by the owner.)*
7. The description box's leading newline needs no fix: a browser posts a line break as `\r\n`, Razor writes it back as `&#xD;&#xA;`, and a browser drops only a bare line feed straight after `<textarea>`. *(Confirmed by the owner.)*
8. `{id}` in the address is the GUID, `job.Id.Value`, since `JobId` has no text form of its own; `JobId.TryParse` is added in Core to read it back. *(Confirmed by the owner.)*
9. The edit page uses the same `id` values for its messages as the add form has after #184, and `role="alert"` as now. *(Confirmed by the owner.)*
10. `JobId.TryParse` accepts whatever text `Guid.TryParse` accepts. *(Confirmed by the owner.)*
11. One PR of up to 400 changed lines is approved for this issue. *(Confirmed by the owner: `size-approved`.)*

## Open questions

None.

## Size

About 290 changed lines: production 120 (`JobId.TryParse` 10, `EditJob` and its registration 25, repository port 5, adapter find and update 25, edit page and model 45, "Edit" and "Cancel" links and their style 10), tests 125 (every scenario above, including `TryParse`, the repository house-scope, created-time and null-description tests, and the lost-between-find-and-update test), test infrastructure 45 (fake repository find and update with a way to lose the row after the find, and a way to remove a job, 20, the post helper that takes a token from a loadable page 25), configuration and docs 0. This is within the approved 400; if it comes out higher, say so in the PR rather than trimming scenarios.

## Notes for the implementer

- Build after #184 has merged. Read ADR 0005 and ADR 0007, `docs/specs/5-add-and-see-jobs.md`, `167-add-a-description-to-a-job.md`, `170-test-helpers-for-submitting-a-form-and-faking-a-re.md` and `175-put-the-add-form-above-the-list-and-close-four-pag.md`.
- Existing code: `IJobRepository` (`AddAsync`, `ListAsync`), `JobRepository` in Adapters, `FakeJobRepository` in the unit tests (which must scope find and update by house like the real one), `Pages/Index.cshtml` and `Index.cshtml.cs`, `JobId` in Core (a `readonly record struct` with `New()` only), and the inline styles in `Pages/Shared/_Layout.cshtml`.
- `Job` is a positional record, so an edit can use `with`. No migration is needed. The update should be one statement (for example `ExecuteUpdateAsync` filtered by ID and house) that returns whether a row matched.
- Typed IDs: `TypedIdRules` bans a `string` or `Guid` parameter or property named `id` or ending `Id`. Use `@page "/jobs/{id}/edit"`, a plain `{id}` with no constraint such as `{id:guid}`, because `MembershipGateRules` (a guardrail) can't walk a constrained parameter. Read the route value from `RouteData.Values["id"]`, or through a parameter with another name bound with `[FromRoute(Name = "id")]`, parse it with `JobId.TryParse`, and answer 404 if it doesn't parse. Write the link with `job.Id.Value`, never the `JobId` itself, which would print `JobId { Value = ... }`.
- Look up the job before checking the posted fields, so a missing job is 404 even with invalid input. Keep the page handlers thin; the logic goes in an `EditJob` use case in Core that calls #184's shared check.
- Scenario 9 needs the fake repository to remove a job (first case) and to find a job and then report that the update matched no row (second case); nothing in the app can delete a job until #185.
- `AccessApp.SubmitFormAsync` loads the page it posts to and fails the test unless that answers 200, so it can't make the posts in scenarios 8 and 9 (a missing job's edit page answers 404). Add a small helper that takes the anti-forgery token from a page that loads, such as `/`, and posts to another path. Leave `SubmitFormAsync` as it is: `AFormWhosePageAnswers404FailsTheTestAndMakesNoPost` must keep passing.
- The form styles in `_Layout.cshtml` (`form label, form input, ...`) don't reach a link in the list or the "Cancel" link, so "Edit" and "Cancel" each need a rule: at least 44px tall and wide (the `.signout` rule shows the pattern).
- The membership gate and `MembershipGateRules` walk every endpoint as a non-member, so the new page must be covered by that gate.
- Tests: xUnit `Assert`, hand-written fakes, PascalCase sentence names, no arrange/act/assert comments, `TimeProvider` injected. Authenticate through the stub issuer; never skip authentication. Test scenario 11 against the real repository in `HouseTodoList.IntegrationTests`.
- No guardrail file needs to change and no package is needed.
