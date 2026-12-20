## Summary

A signed-in house member can add a job to the house's list by its title on the home page, and see every job the house has, oldest first. A job one owner adds shows for the other the next time they load the page. This is the second slice of the original request: #166 stored jobs, and #167 adds the description later. It depends on #169, which keeps the Data Protection keys on the data volume so that a form opened before a restart still works after it, and on #170, which adds the shared page-test helpers (starting `AccessApp` with services a test supplies, a fake `IJobRepository`, and posting a page's form with the token from the loaded page).

## Acceptance criteria

The rules these scenarios follow from:

- A job's title is trimmed of leading and trailing white space, must not be empty after that, and is at most 200 characters, counted after trimming (`Job.TitleMaxLength`, from #166).
- A job belongs to the house of the member who adds it, and the list shows only that house's jobs.
- The list is ordered oldest first, with ties settled by ID. That order is the one `IJobRepository.ListAsync` already returns.
- A job's created time is the clock's current time when it is added, from the injected `TimeProvider`.
- A job that has been added is still in the list after the app restarts. (#166 tests that stored jobs survive reopening the file, so this issue adds no test for it.)
- Titles are shown as plain text, never as markup.
- Whenever the page is shown, including after a refused add, it shows the member's house's jobs.
- A title is allowed to break across lines at any character, so a long title with no spaces wraps instead of widening the page.
- The form is protected by an anti-forgery token, and a post without a valid one is refused.

The jobs page is the home page, at `/`. It shows the heading "Jobs", the list, and a form with a field labelled "Title" and a button labelled "Add job". The existing "Signed in as" line and "Sign out" link stay.

### 1. Add a job

- **Given** a signed-in member, and a list with no jobs
- **When** they open `/`, type "Fix the leaking tap" in "Title" and press "Add job"
- **Then** they are back on `/` (a redirect, so a refresh doesn't add the job twice), and the list shows one job titled "Fix the leaking tap".

### 2. The title is trimmed

- **Given** a signed-in member
- **When** they add a job with the title "  Clear gutters  "
- **Then** the job is titled "Clear gutters".

### 3. An empty title is refused

- **Given** a signed-in member on `/`, and a house that already has the job "Fix the leaking tap"
- **When** they press "Add job" with "Title" empty, or containing only spaces
- **Then** no job is added, the page answers 200 and shows the message "Enter a title." beside the form, "Title" holds what they typed, and the list still shows "Fix the leaking tap".

### 4. A title that is too long is refused

- **Given** a signed-in member on `/`, and a house that already has the job "Fix the leaking tap"
- **When** they add a job whose trimmed title is 201 characters
- **Then** no job is added, the page answers 200 and shows "The title must be 200 characters or fewer.", "Title" keeps what they typed, and the list still shows "Fix the leaking tap".

### 5. A title of the longest length is added

- **Given** a signed-in member on `/`
- **When** they add a job whose trimmed title is exactly 200 characters
- **Then** the job is added, and the list shows its whole title.

### 6. See the whole list, oldest first

- **Given** a house with three jobs, created at three different times
- **When** a member opens `/`
- **Then** all three show, each with its title, the oldest first. With no jobs, the page shows "No jobs yet."

### 7. The other owner sees a job on their next load

- **Given** owner A has added "Buy new bath", and owner B already has `/` open
- **When** owner B reloads `/`
- **Then** "Buy new bath" is in the list.

### 8. Markup is shown as text

- **Given** a signed-in member
- **When** they add a job titled `<b>Tap</b>`
- **Then** the list shows those characters as written, and nothing in it is bold or runs.

### 9. A job is added to the member's house, and the list shows only that house's jobs

- **Given** a signed-in member of a house, and a job that belongs to another house
- **When** the member adds a job, and opens `/`
- **Then** the new job is stored with the member's house and the clock's time, and the list shows only the member's house's jobs, never the other house's.

### 10. A stranger gets no access

- **Given** someone signed in through Access who isn't a member
- **When** they request `/` or post the form
- **Then** they get the holding page with a 403, and no job is added. This is the existing gate; the new page needs no code for it, and `MembershipGateRules` walks it.

### 11. The page works on a phone

- **Given** a phone-width screen and the text size turned up
- **When** a member opens `/`
- **Then** the form and list fit without sideways scrolling, text is in `rem`, and the "Title" field and the "Add job" button are each at least 44px tall.
- **And** a 200-character title with no spaces wraps within the list instead of causing sideways scrolling.

### 12. The form carries an anti-forgery token

- **Given** a signed-in member who has loaded `/`
- **When** they post "Add job" with the anti-forgery token the loaded page gave them
- **Then** the job is added. A post to `/` from a signed-in member without that token is refused with a 400, and no job is added.

## Out of scope

- The description: its field, its limit, its messages and its display (#167).
- Keeping the Data Protection keys on the data volume (#169). This issue only depends on it.
- The shared page-test helpers (#170): starting `AccessApp` with supplied services, the fake `IJobRepository`, and posting a form with the token from the loaded page.
- Editing, deleting, and marking a job done or undone.
- Rooms, areas, sub-tasks, statuses, priorities, links and assignment.
- Showing who added a job or when.
- Live updates, paging, search or filtering.
- A page for one job, and so `IParsable` on `JobId`.
- A scenario that jobs survive a restart (#166 tests it).
- Tests that drive a browser, and any timing check against the 2-second bar.
- Changes to the repository, the table or the migrations from #166.

## Assumptions

1. The jobs page is the existing home page at `/`, replacing the "Welcome home." text and its "House Todo List" heading with "Jobs". No new route. *(Confirmed by the owner.)*
2. A successful add redirects back to `/` (post, redirect, get). A failed add shows the page again with status 200, and anti-forgery protects the form. *(Confirmed by the owner.)*
3. The 200-character limit on a title. *(Confirmed by the owner.)*
4. The order of the list is oldest first, ties by ID. *(Confirmed by the owner.)*
5. The message texts "Enter a title." and "The title must be 200 characters or fewer.", the heading "Jobs", the empty-list text "No jobs yet.", the field label "Title" and the button label "Add job". *(Confirmed by the owner.)*
6. Characters are counted as .NET counts a string's length (UTF-16 code units), and trimming removes what `string.Trim()` removes. A missing "Title" is treated as empty. *(Confirmed by the owner.)*
7. The form has no `maxlength` attribute, so the server's message is what a member sees for a title that is too long. *(Confirmed by the owner.)*
8. The use case is a Core class that takes the house ID and the raw title, trims and checks it, creates the job with `JobId.New()` and the injected `TimeProvider`, stores it through `IJobRepository`, and returns a result naming the problem (empty or too long) or the added job. The page finds the member's house through `HouseMembership.FindMemberAsync` and keeps the handler thin. *(Confirmed by the owner.)*
9. To make the form carry an anti-forgery token, `Pages/_ViewImports.cshtml` also imports the tag helpers in `Microsoft.AspNetCore.Mvc.TagHelpers`. *(Confirmed by the owner, who asked for this file to change.)*
10. The page tests set up jobs with different created times (scenario 6) and in another house (scenario 9) by seeding a fake `IJobRepository` that the test registers in place of the real one, through `AccessApp`. The fake and the `AccessApp` change come from #170, not this issue. The test clock stays fixed. *(Confirmed by the owner.)*
11. A title break rule of "may wrap at any character" is done with a CSS `overflow-wrap: anywhere` on the list's titles. *(Confirmed by the owner.)*

## Open questions

None.

## Size

About 270 changed lines: production 125 (the use case and its result 35, the page model 40, the page 35, styles 12, the `_ViewImports` line and the registration 3), tests 135 (the use case tests, one for each title rule and for the job it creates, about 45, and the page tests for what the page adds, about 90), test infrastructure 10 (a fixed clock for the use case tests), configuration and docs 0. The shared page-test helpers are #170's and are not counted. This is over 250 and the owner has approved up to 400 with `size-approved`.

## Notes for the implementer

- Read ADR 0005 (house scope), ADR 0007 (the gate) and `docs/specs/166-store-jobs.md`. Use the merged code for names: `Job(JobId Id, HouseId HouseId, string Title, DateTimeOffset Created)`, `Job.TitleMaxLength`, `JobId.New()`, and `IJobRepository` with `AddAsync(Job, CancellationToken)` and `ListAsync(HouseId, CancellationToken)`. Don't change them. `AddStorage` already registers `IJobRepository`.
- Register the use case in `Program.BuildApp` beside `HouseMembership`, as scoped. Web must not reference EF Core. Never use a raw `Guid` for an ID, even in a page handler or bound property (`TypedIdRules`).
- **Anti-forgery:** `Pages/_ViewImports.cshtml` imports only `Microsoft.AspNetCore.Mvc.Razor`, so a plain `<form method="post">` gets no token and every post is refused with a 400. Change that file to add `@addTagHelper *, Microsoft.AspNetCore.Mvc.TagHelpers` (the form tag helper then adds the token). The page test must take the token from the page it loaded, using #170's helper, so a form without a token fails the test.
- Existing code to keep working: `Pages/Index.cshtml` (currently static text), `Pages/Shared/_Layout.cshtml` (viewport tag, `rem` text, 44px sign-out link, inline styles; add the form and list styles there or in the page), `Program.BuildApp`, `MembershipGate` (which refuses a non-member before any handler runs, so the page needs no check of its own), and `MembershipGateRules`, which asserts `/` answers a member with 200, has no holding text, and posts to `/` as a stranger without an anti-forgery token. The page has no route parameter, so `PathFor` needs no change. No existing test reads the text "Welcome home."
- The member's house: the handler finds the signed-in member with `HouseMembership.FindMemberAsync(AccessAuthentication.EmailOf(User))` and uses `Member.HouseId`. Every job query takes that `HouseId` (ADR 0005). On a refused add, load the list again before showing the page.
- Inject `TimeProvider`; never read the clock directly. `AccessApp` already registers a fixed one (`AccessApp.Now`). The use case tests need a small fixed clock of their own.
- #169 (Data Protection keys on the volume) is a dependency; don't add key storage here.
- #170 is a dependency and must be merged first. Use its merged code for the names of the `AccessApp` start method that takes services, the fake `IJobRepository` and its seeding, and the helper that loads a page and posts its form with the token it carried. Don't add or change those here.
- Tests: xUnit `Assert`, hand-written fakes, no mocking library, PascalCase sentence names, no comments marking arrange, act and assert. Test the use case in `HouseTodoList.UnitTests` with #170's fake `IJobRepository` and a fixed clock (Core coverage counts only from there). Test the page with `AccessApp`, signing in with its stub issuer token; read `AccessApp` and #170's helpers first. Never skip authentication.
- **Where each rule is tested:** test each title rule (trimming, empty, only spaces, 201 and 200 characters) once, in the use case tests. The page tests cover only what the page adds: the token, the redirect, each message beside the form, what "Title" keeps after a refused add, the list and its order, and the encoding. Scenario 10 needs no new test, as `MembershipGateRules` already walks `/`.
- Scenario 9: the use case test checks the stored job's house and time with the fake repository; for the page, seed a job under another `HouseId` in the fake and check it isn't listed, and that the new job is stored under the member's house.
- Scenario 11 can't be driven in a browser; check what the markup and styles state (a viewport tag, `rem` sizes, a 44px minimum height on the field and button, and the wrapping rule on the titles), as the layout's sign-out link does.
- No guardrail file needs to change, and no new package.
