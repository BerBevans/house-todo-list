## Summary

A signed-in house member can delete an area that is no longer needed, from the areas page (`/areas`), by pressing the "Delete" button after its "Rename" link. Deleting an area never deletes jobs: its jobs, open and done, go back to belonging to the whole house. Deleting is immediate, with no confirmation and no undo, as for a job.

## Acceptance criteria

The rules these scenarios follow from:

- Each `<li>` of `ul#areas` holds, in this order: `<span class="area-name">` with the name, the "Rename" link (unchanged), and a `<form>` with one button. The `<li>` keeps no `class`.
- The button shows "Delete". Its accessible name (`aria-label`) is "Delete " followed by the area's name exactly as stored, for example "Delete Kitchen". Area names are unique within a house, so no two buttons on the page share a name. The button has the class `area-delete`.
- The form posts to `/areas` with the page handler `delete` (`/areas?handler=delete`), and carries the area's ID in a hidden field named `area`, whose value is `area.Id.Value`, plus the anti-forgery token. The add form always posts to the default handler, even when the page is open at `/areas?handler=delete`, which is the address a refused delete leaves behind.
- A delete removes the one area whose ID is the posted one and whose house is the signed-in member's house. The ID and the house are matched in the same statement, and the repository reports whether a row matched.
- Deleting an area changes nothing else: every job of the area, open or done, has no area afterwards (it shows under "Whole house"), with its title, description, priority, done flag and created time as they were. No job is deleted, and no other area or job changes. This is the one way a done job changes without being undone first (#195). The database already does this (`ON DELETE SET NULL`, #233); the delete adds no code for it.
- A post with a valid anti-forgery token whose area no longer exists, belongs to another house, or whose `area` field is missing, empty or not a valid GUID answers 404, the same in every case, and nothing changes.
- A successful delete redirects to `/areas` with no message, and the list then no longer shows the area.
- A post without a valid anti-forgery token answers 400 and deletes nothing, whatever the ID is. The 404 rule above applies only once the token is valid.
- Either member of the house can delete any area of the house.
- On each item the "Delete" button sits below the "Rename" link, on its own line, with at least 1rem of space between the two. The button keeps the 44px tap target the existing `form button` rule gives it.

### 1. Delete an area

- **Given** a signed-in member and a house with the areas "Kitchen" and "Garden"
- **When** they open `/areas` and press the button named "Delete Kitchen"
- **Then** they are redirected to `/areas` with no message, and the list shows only "Garden". "Kitchen" is no longer stored, and "Garden" is.
- **And** the house's other member can delete "Garden" in the same way.

### 2. Each item's button deletes its own area

- **Given** a house with the areas "Kitchen", "Garden" and "Bathroom 2", and another house with an area "Attic"
- **When** a member opens `/areas`
- **Then** each item has its own form with its own "Delete" button, named "Delete" followed by that area's name, and each form carries that item's area ID in `area`. The page has exactly three Delete buttons, and the other house's area has none.
- **And** pressing one deletes that area only, using the ID its form carries.

### 3. The area's jobs stay, in no area

- **Given** a real database with house A's areas "Garden" and "Kitchen", an open and a done job in "Garden", an open job in "Kitchen", a job with no area, and a job of house B in an area of house B
- **When** "Garden" is deleted through the area repository's delete with house A's ID
- **Then** the delete reports a row matched, the open and done jobs formerly in "Garden" are still stored with no area and every other field unchanged, and the other three jobs are unchanged, including their areas.

### 4. An area that is already gone

- **Given** a signed-in member, and an area ID that is not stored (for example deleted in another tab since the page loaded), while one of the house's areas is on the page
- **When** they post a delete for that ID with a valid anti-forgery token
- **Then** the answer is 404, and the house's areas are all still stored.

### 5. Another house's area

- **Given** an area that belongs to another house, and a signed-in member of a different house whose list has an area on the page
- **When** the member posts a delete with that area's ID and a valid anti-forgery token
- **Then** the answer is 404, and the area is still stored.

### 6. A missing or malformed ID

- **Given** a signed-in member, and one of the house's areas on the page
- **When** they post a delete with a valid anti-forgery token and no `area` field, an empty one, or one that is not a GUID (such as "abc")
- **Then** the answer is 404, and the house's area is still stored.

### 7. No valid anti-forgery token

- **Given** a signed-in member and a stored area
- **When** a delete is posted for it, or for any other ID, without a valid anti-forgery token
- **Then** the answer is 400, and the area is still stored.

### 8. The repository deletes only inside one house

- **Given** a real database with an area in house A, and two areas in house B (B1 and B2)
- **When** the repository is asked to delete B1 by its ID with house A's ID, then with house B's ID
- **Then** the first call reports no row matched, and B1, B2 and house A's area are all still stored. The second reports a row matched, B1 is gone, and B2 and house A's area are still stored.

### 9. A stranger gets no access

- **Given** someone signed in through Access who isn't a member
- **When** they post a delete
- **Then** they get the holding page with a 403, and nothing is deleted. This is the existing gate; `MembershipGateRules` walks `/areas` with POST.

### 10. The button sits clear of "Rename"

- **Given** an area's item on `/areas`
- **When** a member looks at it
- **Then** the "Delete" button is on its own line below the "Rename" link, with at least 1rem between them: the layout has the rule `.area-delete { margin-top: 1rem; }`. A test can prove only that the stylesheet states this space, not how a browser lays it out.

### 11. Each link and button is named on its own item

- **Given** the house has areas "Kitchen" and "Garden"
- **When** a member opens `/areas`
- **Then** the "Rename Kitchen" link and the "Delete Kitchen" button are inside Kitchen's item, after its name, and "Rename Garden" and "Delete Garden" are inside Garden's, so that swapped names would fail the tests.

### 12. Adding still works at the delete address

- **Given** a signed-in member who has opened `/areas?handler=delete`, as after a delete answered 404
- **When** they add an area "Cellar" with the form there
- **Then** they are redirected to `/areas`, and "Cellar" is stored and listed.

## Out of scope

- Saving a job into an area that has just gone (#255, merged), undoing a delete, moving an area's jobs to another area, deleting several areas at once, and a confirmation step.
- A message after a delete, and soft deletion or an archive.
- Any change to the add form other than the address it posts to, and any change to the rename page, the jobs page or the order of the list.
- Pressing "Delete" twice quickly: the second post can show the 404 page although the area was deleted. That is accepted, as for jobs.
- Any change to guardrail files.

## Assumptions

1. The handler parameter is a string named `area`, which satisfies `TypedIdRules`. It is turned into an `AreaId` with `AreaId.TryParse`, which the rename page already uses. *(Unconfirmed: it mirrors the job delete's `job` field.)*
2. `IAreaRepository` gets `Task<bool> DeleteAsync(HouseId houseId, AreaId areaId, CancellationToken)`, which deletes with one statement matching both (`ExecuteDeleteAsync`) and returns whether a row matched. *(Unconfirmed: it mirrors `IJobRepository.DeleteAsync`.)*
3. The handler calls the repository directly, as the job delete does; no new use case is added. *(Unconfirmed: there is no rule to put in Core.)*
4. The 404 for every failing case is `NotFound()`, with nothing that differs between cases. *(Confirmed by the owner, in the issue.)*
5. The spacing rule is a new `.area-delete { margin-top: 1rem; }` in the layout, beside `.job-done, .job-delete`, which stays as it is because tests pin it. It beats `form button` because a class outranks an element selector. *(Unconfirmed: the existing rule's text is pinned by `DoneJobPageTests`.)*
6. The delete redirects with `RedirectToPage()`, which goes to `/areas`. *(Unconfirmed: follows the job delete.)*

## Open questions

None.

## Size

About 245 changed lines: production 32 (the add form's address 2, repository port and adapter 10, handler 10, item form 7, spacing rule 1, doc comments 2), tests 195, test infrastructure 18, configuration and docs 0.

Tests start from 20 lines for each of the first 11 scenarios, less 20 because scenario 9 is covered by the existing gate walk, less a little because scenario 11 only tightens `EachRenameLinkIsNamedAfterItsArea`, and more for the several cases in scenarios 6 and 7. Scenario 12 adds about 15. Test infrastructure is the fake's `DeleteAsync` and a page path for `PressAsync` and `LoadButtonAsync`.

## Notes for the implementer

- Read ADR 0005 and the specs `185-delete-a-job.md` (the model for this one), `250-link-each-area-to-its-rename-page.md` and `233-store-a-job-s-area.md`. #255 is merged, so saving a job into a vanished area already shows the usual message.
- Copy the job delete: the form in `src/HouseTodoList.Web/Pages/Index.cshtml` (`<form method="post" asp-page-handler="delete">`, a hidden input, a button with a class and an `aria-label`) and `OnPostDeleteAsync([FromForm] string? job, ...)` in `Index.cshtml.cs`. Add `OnPostDeleteAsync([FromForm] string? area, CancellationToken)` to `AreasModel` in `Areas.cshtml.cs`: `AreaId.TryParse` else `NotFound()`, find the house with `HouseOfMemberAsync`, call `DeleteAsync`, `NotFound()` if no row matched, otherwise `RedirectToPage()`. The handler's parameter is `area`, so it doesn't clash with `Name`. Razor Pages' anti-forgery answers 400 before the handler runs.
- Add `DeleteAsync` to `IAreaRepository` (parameter `areaId`), documenting it beside the house-scoping rule, implement it in `AreaRepository` with `ExecuteDeleteAsync` filtered by house and ID, and add it to `FakeAreaRepository`, matching both the house and the ID (it keeps its areas in `added`). ADR 0005 applies.
- Areas page markup: `Areas.cshtml` has `<li><span class="area-name">…</span><a class="area-rename" …>Rename</a></li>`. Put the form after the link. `EachAreaIsListedAsItsNameFollowedByARenameLink` expects `</a>\s*</li>`, so update it for the form.
- Scenario 11: `EachRenameLinkIsNamedAfterItsArea` in `AreasPageTests.cs` only checks each `aria-label` is somewhere on the page. Start each pattern at the name's span, as `EachRenameLinkGoesToTheRenamePageOfItsAreaAndOnlyThisHousesAreasHaveOne` does, and check the Delete buttons' names the same way. `AreasPageTests.cs` is 338 lines, so the new tests may need a partial file to stay under the analyser's 500-line limit.
- Page tests: follow `DeleteJobPageTests` (`app.PressAsync("Delete Kitchen", …)`, `TestForms.FormsWithButton` for the form and its hidden `area`, `SubmitFormAsync` to `/areas?handler=delete` for scenarios 4 to 6, and a hand-built post without a token for scenario 7). The page test must not supply the ID itself for scenarios 1 and 2, so that it fails if an item carries the wrong ID.
- `AccessApp.PressAsync` and `LoadButtonAsync` always load `/`, so they can't find a button on `/areas` yet. Give both an optional page path that defaults to `/`. `AreasPageTests` sets up one member, so scenario 1's other member needs a second, as in `DeleteJobPageTests`.
- Scenario 12: the add form is a bare `<form method="post">`, which posts to the address the page is open at, its query included, so at `/areas?handler=delete` it would reach the delete handler and answer 404. Give it `asp-page="/Areas"`, as the jobs page's add form has `asp-page="/Index"`, and follow `TheAddFormStillAddsAJobWhenTheListIsOpenAtTheDeleteAddress`.
- Scenario 3 is a storage test in `HouseTodoList.IntegrationTests`. `DeletingAnAreaLeavesItsOpenAndDoneJobsWithNoAreaAndOtherJobsAlone` in `JobStorageTests.Area.cs` covers the database rule; add a test that goes through `AreaRepository.DeleteAsync` instead. Scenario 8 needs two areas in house B, because a test with one area per house passes even when the ID is left out of the statement. Repository tests must show every query stays inside one house (ADR 0005).
- No new endpoint is mapped (the handler is on `/areas`), so `MembershipGateRules` covers the gate unchanged.
- Tests use the stub issuer through `AccessApp` and the fakes, with no assertion library, and are named as sentences. Don't touch `.github/`, `Directory.*`, `.editorconfig` or the `*.ArchitectureTests` projects. No guardrail file needs to change and no package is needed.
- **Fixes to make on PR #259, from its review.** These change no scenario, rule or assumption, and nothing else in the PR should change. No production code needs to change.
  1. *Should-fix: the list-structure test hangs instead of failing, and allows a second button.* `EachAreaIsListedAsItsNameThenARenameLinkThenADeleteForm` in `AreasPageTests.cs` repeats `(?:.|\s)`, where a space matches both halves. When the page is wrong, for example with an element after the form or no Delete button, the regex backtracks almost without end and the run stalls with no message. The part after the Delete button also accepts another `<button>`, although the rule is a form with one button. Use `(?:(?!</form>|<button)[\s\S])*` both before and after the Delete button, in place of the two repeated groups there now (backslashes doubled in the C# string). The owner tried this: the test passes on the page as built, and fails at once with a second button in the form or an element after it.
  2. *Nit: nothing proves the area's ID is read only from the form.* Add `AnAreaIdInTheAddressDoesNotStandInForTheMissingField` to `AreasPageTests.Delete.cs`, modelled on `AnIdInTheAddressDoesNotStandInForTheMissingField` in `DeleteJobPageTests.cs`. With an area stored, post no fields to `$"{DeletePath}&area={kitchen.Id.Value}"` with `PostWithTokenFromAsync(AreasPath, ...)`, then assert a 404 and that the area is still stored. It fails if `[FromForm]` is removed from `OnPostDeleteAsync`.
  3. *Nit: a comment is no longer true.* In `FakeAreaRepository.cs`, the summary of `Added` should say "The areas added and not deleted since, of every house, in the order they were added."
