## Summary

A member can choose a job's priority, High, Medium or Low, from a dropdown on the add form at `/`. The new job shows that priority in the list, which #210 already does. Anything else posted as a priority is refused with a message and nothing is saved. The priority line in the list is also made smaller and muted, so the job's title stands out.

## Acceptance criteria

The rules these scenarios follow from:

- The add form on `/` has a dropdown labelled "Priority" (`<label for="Priority">Priority</label>`, a `<select>` with `id="Priority"` and `name="Priority"`), placed between the "Description (optional)" field, with its message if any, and the "Add job" button.
- Its options are "High", "Medium" and "Low", in that order. Each option's posted value is its own name, exactly: `High`, `Medium`, `Low`.
- A job takes the priority posted, and the list shows it as #210 does ("High priority", "Medium priority", "Low priority").
- A posted priority is accepted only when it is exactly `High`, `Medium` or `Low`, compared with the case and every character as given. Anything else is refused and nothing is saved. That includes an empty value, white space, `Urgent`, `1`, `-1`, `0`, `high`, `HIGH` and `Medium ` with a trailing space. The framework's enum parsing would accept some of these, so it must not decide.
- A form posted with no `Priority` field at all (not an empty one) adds a Medium job. Existing tests post forms that way.
- Title, description and priority are always all checked, so a refusal can report a title problem, a description problem and a priority problem together. A title is at most 200 characters and a description at most 2,000 (after trimming, as now); one character over is refused.
- Core decides whether the posted text is a valid priority and returns that problem together with the title and description problems. The message text stays in Web. The priority check is not part of `JobText.Check`, which `EditJob` shares, so editing a job is unchanged.
- A refused priority shows the message "Choose High, Medium or Low." in an element with `id="Priority-error"` and `role="alert"` (the same markup as the other messages), and the dropdown has `aria-describedby="Priority-error"`. With no priority message, no element has `id="Priority-error"` and the dropdown has no `aria-describedby` attribute.
- When an add is refused, the page answers 200, the title and description keep what was typed, and the dropdown has the posted priority selected if it was valid, or "Medium" selected if it wasn't.
- After a successful add the page redirects to `/`, where "Medium" is selected. "Medium" is also selected when `/` is first shown.
- A job's priority doesn't change when its title or description is edited, when it is marked done, or when that is undone.
- The page styles in `_Layout.cshtml` treat the dropdown like the text fields: `form select` comes first in both selector lists, the one that now begins `form label, form input, ...` and the one that is `form input, form textarea`, so the rest of each list's text is kept. The result is a block under its label, full width, at least 44px high, 1rem text, the same padding.
- The page styles have one rule for `.job-priority` with `font-size: 0.875rem` and `color: #595959`. It applies to the priority line of open and done jobs, and the text of that line doesn't change.

### 1. The form shows the dropdown

- **Given** a signed-in member
- **When** they open `/`
- **Then** the form has a dropdown labelled "Priority" with `id="Priority"` and `name="Priority"`, after "Description (optional)" and before the "Add job" button. Its options are "High", "Medium" and "Low" in that order, with the values `High`, `Medium` and `Low`, and "Medium" is selected. No element has `id="Priority-error"` and the dropdown has no `aria-describedby`.

### 2. A job is added with the chosen priority

- **Given** a signed-in member on `/`
- **When** they add a job with a valid title and "Priority" set to `High`, then another with `Low`, then another with `Medium`
- **Then** each add redirects to `/`, and the list shows each job with its own text, "High priority", "Low priority" and "Medium priority".

### 3. The dropdown goes back to Medium after an add

- **Given** a member who has just added a job with "Priority" set to `High`
- **When** the page shown after the redirect is read
- **Then** "Medium" is selected in the dropdown.

### 4. A form with no priority adds a Medium job

- **Given** a signed-in member
- **When** a form is posted with a valid title and no `Priority` field
- **Then** the job is added, redirects to `/` and shows "Medium priority".

### 5. A priority that isn't exactly High, Medium or Low is refused

- **Given** a signed-in member and a house with one existing job
- **When** a form with a valid title is posted with `Priority` set to each of: an empty value, `Urgent`, `1`, `high`, `HIGH` and `Medium ` (with a trailing space)
- **Then** each answers 200 and adds nothing, so the list still shows only the existing job.

### 6. A refused priority is explained and the form keeps the rest

- **Given** a signed-in member on `/`
- **When** they post a title "Fix gutter", a description "Back wall" and `Priority` set to `Urgent`
- **Then** "Choose High, Medium or Low." shows with `id="Priority-error"`, the dropdown has `aria-describedby="Priority-error"` and "Medium" selected, "Title" holds "Fix gutter" and "Description (optional)" holds "Back wall". The "Title" and "Description (optional)" fields have no `aria-describedby`.

### 7. A refusal for another reason keeps the chosen priority

- **Given** a signed-in member on `/`
- **When** they post an empty title with `Priority` set to `High`
- **Then** "Enter a title." shows as before, "High" is selected in the dropdown, no element has `id="Priority-error"`, and the dropdown has no `aria-describedby`.

### 8. Title, description and priority problems are all reported

- **Given** a signed-in member on `/`
- **When** they post an empty title, a description of 2,001 characters and `Priority` set to `Urgent`
- **Then** "Enter a title.", "The description must be 2,000 characters or fewer." and "Choose High, Medium or Low." all show, "Title" has `aria-describedby="Title-error"`, "Description (optional)" has `aria-describedby="Description-error"` and the dropdown has `aria-describedby="Priority-error"`, and nothing is added.

### 9. The priority survives editing, done and undo

- **Given** a job added through the page with `Priority` set to `High`
- **When** its title and description are edited, then it is marked done, then undone
- **Then** after each step the list shows "High priority" for it.

### 10. The dropdown is styled like the text fields

- **Given** the page styles in `_Layout.cshtml`
- **When** the page is read
- **Then** both the rule that makes form fields block-level with 1rem text, and the rule that gives them full width, 44px minimum height and padding, include `form select`, listed first.

### 11. The priority line is smaller and muted

- **Given** the page styles in `_Layout.cshtml`
- **When** the page is read
- **Then** it has one `.job-priority` rule with `font-size: 0.875rem` and `color: #595959`, and the priority line of an open job and of a done job each has the class `job-priority`.

## Out of scope

- The order of the list, and the edit page. Neither changes in this issue.
- Showing the priority in the list: #210 did that. Only its look changes here.
- Filtering or grouping by priority, icons, more than three levels.
- Any change to storage or the stored numbers (#12).
- Any change to `EditJob`, `JobText.Check` or the edit page.
- Any change to guardrail files.

## Assumptions

1. The refused-priority message is "Choose High, Medium or Low." with `id="Priority-error"` and `role="alert"`, like the other messages. *(Confirmed by the owner, apart from `role="alert"`: Unconfirmed, it matches the other messages.)*
2. A form with no `Priority` field adds a Medium job, but one with an empty `Priority` is refused. *(Confirmed by the owner.)*
3. A bad priority is shown as "Medium" selected and a good one is kept selected on refusal. *(Confirmed by the owner.)*
4. The styles go in `_Layout.cshtml`, with `form select` first in both lists, so existing tests that match the current list text keep passing. *(Confirmed by the owner.)*
5. Core checks the priority text and returns the problem with the title and description problems; Web holds the message text. Names are the implementer's. *(Confirmed by the owner.)*
6. The `.job-priority` rule is `font-size: 0.875rem; color: #595959;` and the class is already on the list's priority lines. *(Confirmed by the owner.)*
7. Core takes the posted priority as a nullable string: null means Medium, anything else must be an exact name. *(Unconfirmed: it is the simplest way to tell "no field" from "empty".)*

## Open questions

None.

## Size

About 300 changed lines: production 80 (priority passed through `AddJob` and stored on the new job 10, the exact-name check and a new `JobProblem` value in Core 15, the message in `JobMessages` 5, page model property, message and keeping the selection 15, the dropdown in `Index.cshtml` 12, the style rules 5, widened comments on `JobProblem`, `AddJobResult`, `AddJob`, `JobMessages` and the page model 18), tests 210 (eleven scenarios at about 19 lines each, scenarios 2, 5 and 8 holding several cases, plus a few lines of changes to existing tests), test infrastructure 10 (a helper for posting a priority and reading the selected option), configuration and docs 0.

## Notes for the implementer

- This is over 250 lines, and is allowed because the owner approved up to 400 for this issue.
- Read ADR 0005 (house scope), `docs/specs/210-show-each-job-s-priority-in-the-list.md` (the text shown in the list), `docs/specs/12-prioritise-jobs.md` (`JobPriority`, High -1, Medium 0, Low 1) and `docs/specs/184-share-the-job-checks-and-tie-each-error-to-its-fie.md` (how a message is tied to its field).
- Existing code: `Pages/Index.cshtml` and `Index.cshtml.cs` (the `Title` and `Description` properties and messages are the pattern to copy; `ConvertEmptyStringToNull = false` keeps an empty value empty so it is refused), `JobMessages` (add the new message and a lookup for the problem; `ForPriority(JobPriority)` already exists for the list text, so name the new one differently), `AddJob.AddAsync` in Core (takes no priority yet; `Job` already has a trailing `Priority` parameter), `JobText`, `JobProblem`, and the styles in `Pages/Shared/_Layout.cshtml`. The `.job-priority` class is already on the list lines in `Index.cshtml` but has no style rule yet.
- Do not bind the posted value straight to `JobPriority`: model binding accepts `1`, `-1`, `0` and other casings, and may trim `Medium `. Bind it as a string with `ConvertEmptyStringToNull = false`, and tell "no field" (null, Medium) from "empty" (refused). Check the name exactly in Core, then map to `JobPriority`.
- Keep the priority check out of `JobText.Check` and `EditJob`. `AddJob` combines the problems in the order title, description, priority. `JobMessages.ForTitle` and `ForDescription` must ignore the new problem, and existing `AddJobTests` and `JobText` tests must keep passing.
- Widen the summary comments that now say only title and description: `JobProblem`, `AddJobResult` (including "at most one title problem and one description problem"), `AddJob`, `JobMessages` and the page model's summary where it applies.
- Styles: put `form select` first in both lists, because `JobsPageTests`, `EditJobPageTests`, `ClearDoneJobsPageTests` and `DeleteJobPageTests` match the text of the current lists and must keep passing unchanged. Add the `.job-priority` rule once.
- Use the signed-in stub issuer for page tests, as the existing page tests do. Test scenario 9 by adding the job through the page with High.
- Tests: xUnit `Assert`, hand-written fakes, PascalCase sentence names, no arrange/act/assert comments.
- No guardrail file or package needs to change; `_Layout.cshtml` is not one.
