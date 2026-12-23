## Summary

The rules for a job's title and description, and the tidying of the text they apply to, move out of `AddJob` into one type in Core that adding a job uses now and editing (#6) can use later. The three error messages and the mapping from a problem to its message move into one place in Web, and on the add form each message is tied to its field with `aria-describedby`, so a screen reader reads the message with the field. Nothing else about the page or the rules changes.

## Acceptance criteria

The first three rules are unchanged from #5 and #167. The rest are new in this issue.

- A title is trimmed, and is refused if it is empty once trimmed (a missing title counts as empty) or longer than `Job.TitleMaxLength` (200) characters.
- A description has `\r\n` and a lone `\r` turned into `\n`, is trimmed, and is refused if it is longer than `Job.DescriptionMaxLength` (2,000) characters. Empty after trimming, or missing, means no description.
- Both fields are always checked, so a title problem and a description problem can be reported together. A title has at most one problem, so the problems listed are at most one for the title, then at most one for the description, in that order.
- The checks live in one Core type that does not depend on `AddJob` or on the clock, so a later edit can call them. It returns the problems and also the tidied values: the trimmed title, and the description with `\n` line breaks, trimmed, or null when empty. `AddJob` stores those values and does no tidying of its own. Only `AddJob` calls the type in this issue.
- The problem enum `AddJobProblem` is renamed `JobProblem`, because editing will return it too. Its members and their meaning do not change.
- The three messages ("Enter a title.", "The title must be 200 characters or fewer.", "The description must be 2,000 characters or fewer.") are each defined once, in Web, outside `IndexModel`, so a second page can use them. The mapping from a problem to its message (title empty gives the first, title too long the second, description too long the third) sits beside the messages, outside `IndexModel`, so both pages can use it.
- A message about a field has the `id` `Title-error` (title) or `Description-error` (description). A field has `aria-describedby` with its message's id when its message shows, and has no `aria-describedby` attribute when it has no message. Each field points only at its own message.

The page is still `/`, with fields labelled "Title" and "Description (optional)" and a button labelled "Add job". Message text, `role="alert"` and the fields' other attributes stay as they are.

### 1. The shared check reports a title problem and returns the tidied title

- **Given** the shared check in Core
- **When** it is given a title that is missing, empty or only white space, or a trimmed title of 201 characters
- **Then** it reports the title as empty (missing, empty or white space) or as too long (201), and not both. A title of exactly 200 characters after trimming has no problem. Given a title with spaces around it, the title it returns is the trimmed one.

### 2. The shared check reports a description problem and returns the tidied description

- **Given** the shared check in Core
- **When** it is given a description whose trimmed length, after line breaks become `\n`, is 2,001 characters
- **Then** it reports the description as too long. At exactly 2,000 characters it reports none, and a missing, empty or white-space-only description is no problem and comes back as null. Given a description with `\r\n` and `\r` line breaks and spaces around it, the description it returns has `\n` line breaks and is trimmed.

### 3. The shared check reports both problems together

- **Given** the shared check in Core
- **When** it is given an empty title and a 2,001-character description
- **Then** it reports both problems, the title problem first.

### 4. Adding still follows the rules

- **Given** a signed-in member on `/`
- **When** they add a job with a valid title and description, or one that breaks a rule above
- **Then** the result is as before #184: a valid job is added with the tidied title and description and the page redirects to `/`; an invalid one adds nothing, answers 200, keeps both fields as typed and still lists the existing jobs.

### 5. A title message is tied to the Title field

- **Given** a signed-in member on `/`
- **When** they press "Add job" with "Title" empty and "Description (optional)" valid
- **Then** "Enter a title." shows with `id="Title-error"`, the "Title" field has `aria-describedby="Title-error"`, and the "Description (optional)" field has no `aria-describedby` attribute.

### 6. A description message is tied to the Description field

- **Given** a signed-in member on `/`
- **When** they press "Add job" with a valid title and a 2,001-character description
- **Then** "The description must be 2,000 characters or fewer." shows with `id="Description-error"`, the "Description (optional)" field has `aria-describedby="Description-error"`, and the "Title" field has no `aria-describedby` attribute.

### 7. Both messages are tied, each to its own field

- **Given** a signed-in member on `/`
- **When** they press "Add job" with a title of 201 characters and a 2,001-character description
- **Then** "The title must be 200 characters or fewer." and "The description must be 2,000 characters or fewer." both show, "Title" has `aria-describedby="Title-error"` and "Description (optional)" has `aria-describedby="Description-error"`.

### 8. No message, no `aria-describedby`

- **Given** a signed-in member opening `/` with a GET
- **When** the page loads
- **Then** neither field has an `aria-describedby` attribute, and no element has `id="Title-error"` or `id="Description-error"`.

## Out of scope

- Editing a job (#6) and an `EditJob` use case, deleting, and marking done.
- Changing any rule, limit or message wording.
- How a leading blank line in the description is shown.
- Any change to guardrail files.

## Assumptions

1. The message ids are `Title-error` and `Description-error`, on the existing `<p>` elements. *(Confirmed by the owner.)*
2. `AddJobProblem` is renamed `JobProblem` in this issue. In `AddJobTests` only the name changes. *(Confirmed by the owner.)*
3. Choosing which problem becomes which message (a title has at most one message) stays in Web beside the messages, outside `IndexModel`. Core stays free of display text. *(Confirmed by the owner.)*
4. The names of the new Core type, its result type and the Web message type are the implementer's choice, since no scenario relies on them. *(Unconfirmed: they are not visible to users.)*

## Open questions

None.

## Size

About 175 changed lines: production 80 (shared check in Core moved from `AddJob` and returning the tidied values 50, message holder and mapping in Web 15, page model, page and rename edits 15), tests 95 (shared check tests for scenarios 1 to 3 including each tidied value 45, page tests for scenarios 5 to 8 including changes to existing add tests 45, `AddJobTests` rename 5), test infrastructure 0, configuration and docs 0.

## Notes for the implementer

- Existing code: `AddJob.AddAsync` in `src/HouseTodoList.Core/AddJob.cs` (normalises, checks, then stores), `AddJobProblem` and `AddJobResult` in `AddJobResult.cs`, the message constants and the mapping in `Pages/Index.cshtml.cs`, and the form in `Pages/Index.cshtml`. `Job.TitleMaxLength` and `Job.DescriptionMaxLength` stay where they are.
- The specs `docs/specs/5-add-and-see-jobs.md` and `docs/specs/167-add-a-description-to-a-job.md` define the existing rules; they must hold exactly, including the order of problems in `AddJobResult` that `AddJobTests` asserts.
- Core must stay free of ASP.NET Core and of display text; the messages belong in Web (`ARCHITECTURE.md`, dependency rules). Keep the page handler thin.
- Only `AddJob` needs the clock (`TimeProvider`, as it does now); the shared check does not take it.
- Update every use of `AddJobProblem`, including `AddJobTests` and any Web tests, to `JobProblem`. The existing `AddJobTests` and `JobsPageTests` should otherwise pass with little or no change.
- Tests: xUnit `Assert`, hand-written fakes, PascalCase sentence names, no arrange/act/assert comments.
- No guardrail file or new package is needed.
