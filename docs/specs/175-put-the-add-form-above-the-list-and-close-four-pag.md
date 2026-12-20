## Summary

On the jobs page at `/`, the add form moves above the list, so a member sees the field, the button and any error message without scrolling past the jobs. The page tests also gain four checks, so that four breaks that leave all the tests passing today each fail at least one. Nothing else about the page changes.

## Acceptance criteria

The rules these scenarios follow from:

- The page shows, from top to bottom: the heading "Jobs", the form (the field labelled "Title", any message about the title, and the button "Add job"), then the list, or "No jobs yet." when there are no jobs. This holds whenever the page is shown, including after a refused add.
- A successful add still answers with a redirect to `/` exactly, with no anchor and no message. The list stays oldest first, ties by ID. The "Signed in as" line and "Sign out" link stay after the page's content.
- A test that checks the page for a job's title uses a title that Razor doesn't change when it encodes (no `&`, `<`, `>`, `'`, `"` or `+`), so that finding or missing the title in the markup means what it says.
- The form's text is sized in `rem`, and that is checked on the style rule that applies to the form's label, field and button, not on any `font-size` elsewhere in the page.
- `AccessApp.SubmitFormAsync` posts only fields that the form it loaded has. A field is the name of an input, text area or select in the loaded page's markup. If a field to post isn't one of them, the helper fails the calling test, with a message that gives the field name and the path, and makes no post.
- The form has a submit button labelled "Add job", inside the form.

### 1. The form is above the list

- **Given** a signed-in member and a house with three jobs
- **When** they open `/`
- **Then** the "Title" field and the "Add job" button come before every job's title in the page, after the heading "Jobs", and the three jobs are still listed, oldest first.

### 2. The form is above "No jobs yet."

- **Given** a signed-in member and a house with no jobs
- **When** they open `/`
- **Then** the form comes before the text "No jobs yet."

### 3. A refused add shows its message above the list

- **Given** a signed-in member on `/`, and a house that has the job "Fix the leaking tap"
- **When** they press "Add job" with "Title" empty
- **Then** the page answers 200, the message "Enter a title." and the "Title" field come before "Fix the leaking tap", and "Title" holds what they typed.

### 4. A successful add redirects to `/` and nothing more

- **Given** a signed-in member on `/`
- **When** they add a job titled "Fix the leaking tap"
- **Then** the answer is a redirect whose location is exactly `/`, and the list on the next load shows the job.

### 5. Another house's job is never listed, and the test can tell

- **Given** a job titled "Neighbours job" that belongs to another house, and a signed-in member of a different house who adds "Our job"
- **When** the member opens `/`
- **Then** the page shows "Our job" and does not contain "Neighbours job".
- **And** if the page listed another house's jobs, this test fails, because the title is one Razor leaves as written.

### 6. The form's text is in `rem`, and the test checks the form's own rule

- **Given** the page's styles
- **When** the page is loaded
- **Then** the style rule for the form's label, field and button gives `font-size: 1rem`.
- **And** if that rule's size were changed to a unit that isn't `rem` while the `body` rule still says `1rem`, this test fails.

### 7. A form field that the page doesn't have fails the helper

- **Given** a loaded form that has the fields `Title` and the anti-forgery token
- **When** a test submits it with a field named `Titel`
- **Then** the helper fails the test with a message that contains `Titel` and the form's path, and no post is made.
- **And** if the page's field `Title` were renamed, the jobs page tests that add a job fail, because the helper no longer finds the field they post.

### 8. A field that the form has is posted

- **Given** a loaded form that has the fields `Title` and the anti-forgery token
- **When** a test submits it with `Title`
- **Then** the post is made and accepted, as it is today.

### 9. The form has its submit button

- **Given** a signed-in member
- **When** they open `/`
- **Then** the form contains a submit button labelled "Add job".
- **And** if the button were removed from the form, this test fails.

## Out of scope

- The description field, its limit, messages and display (#167).
- Moving the styles to a stylesheet file (#174).
- A confirmation message, an anchor, scrolling to the new job or any other change to what happens after a successful add. A new job may be out of sight at the bottom of a long list, and the owner accepts that for now.
- Changing the list's order, the page's wording, or any production code other than the order of the form and the list on the page.
- Any change to the guardrail files (`.github/`, `Directory.Build.props` and the like) or the architecture tests.
- A test that drives a browser.

## Assumptions

1. The heading "Jobs" stays at the top, above the form. Only the form and the list swap places. *(Unconfirmed: the issue asks for the form above the list and nothing more.)*
2. The title for scenario 5 is "Neighbours job", and the page tests use it in place of "Another house's job". Any title Razor doesn't change is as good. *(Unconfirmed: the choice is arbitrary.)*
3. The form's own style rule is the existing one that styles `form label, form input, form button`, which sets `font-size: 1rem`. Its selector and place in the layout stay as they are, so the test can name it. *(Unconfirmed: the styles move in #174, not here.)*
4. A "field" in the helper's check is any `name` attribute on an `input`, `textarea` or `select` in the loaded page. The helper doesn't tell several forms on one page apart, as no page has more than one. *(Unconfirmed: the simplest rule that catches a renamed field.)*
5. The helper checks for the anti-forgery token first, as it does now, then the fields. It names the first posted field the form doesn't have in its message. *(Unconfirmed: the order only matters when both are wrong.)*
6. The tests for the four gaps are changes to `JobsPageTests` (scenarios 1 to 6 and 9), `AccessApp.SubmitFormAsync` with a helper in `TestForms` (the markup read), and a new test in `FormHelperTests` (scenarios 7 and 8). *(Unconfirmed: it follows where each lives today.)*

## Open questions

None.

## Size

About 110 changed lines: production 18 (the form moved above the list in `Index.cshtml`: 9 lines removed and 9 added), tests 65 (page tests for the order, the refused add, the form's own rule and the button about 50, the new `FormHelperTests` tests about 15), test infrastructure 27 (the field check in `AccessApp.SubmitFormAsync` and the markup reader that finds the field names in `TestForms`), configuration and docs 0.

## Notes for the implementer

- Read `docs/specs/5-add-and-see-jobs.md` and `docs/specs/170-test-helpers-for-submitting-a-form-and-faking-a-re.md`, and the merged code: `src/HouseTodoList.Web/Pages/Index.cshtml`, `Pages/Shared/_Layout.cshtml` (the styles stay inline there), `tests/HouseTodoList.UnitTests/JobsPageTests.cs`, `AccessApp.cs` (`SubmitFormAsync`), `TestForms.cs` and `FormHelperTests.cs`.
- The production change is the order in `Index.cshtml`. Don't change the markup of the form, the field's name, or the styles. `ThePageStatesAPhoneLayoutWithRemTextAndBigTapTargets` is the test that finds `font-size: 1rem` anywhere in the page today; tie its check to the form's rule, and keep its other checks.
- Test the order in `JobsPageTests` by the position of the form against the first job's title and against "No jobs yet.", not by markup details the layout may change.
- **Prove each break.** After the tests are written, make each of these breaks alone, run the unit tests, see at least one fail, and undo it. Don't commit any break. The breaks: (a) list another house's jobs on the page; (b) change the unit of the font size in the form's own style rule to something other than `rem`; (c) rename the "Title" field in the form, in the markup only; (d) remove the "Add job" button. Also check that putting the form back below the list fails a test. Say in the PR description which test failed for each.
- `SubmitFormAsync` keeps its signature, so existing callers need no change. It still fails with `Assert.Fail`, and it makes no post when a field is missing. The new `FormHelperTests` test sits beside the ones for a page that doesn't load and a form with no token, and uses `TestForms.Map` with a log, as they do, to show that only the GET was made. Add a second test that a field the form has is posted (scenario 8) only if the existing tests don't already prove it; they do (`AFormPostedWithThePagesOwnTokenIsAccepted`), so it may be skipped.
- Test names are PascalCase sentences with no underscores, with blank lines between arrange, act and assert and no comments marking them. Use xUnit's `Assert` and hand-written fakes only. Never replace the authentication handler or skip authentication.
- No guardrail file needs to change, and no package is added.
