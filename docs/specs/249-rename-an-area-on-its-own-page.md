## Summary

A member can open a page for one area, at `/areas/{id}/rename`, change its name and save it. The name follows the same rules as adding an area. The area keeps its id, so its jobs stay in it under the new name. Nothing links to the page yet: #250 adds the links, so for now it's reached by its address.

## Acceptance criteria

The rules behind every scenario:

- The page is `/areas/{id}/rename`. The `id` is the area's GUID.
- The area is looked up in the signed-in member's house only (ADR 0005). An area the house doesn't have, another house's area, and an `id` that isn't a GUID all answer 404, both when the page is opened (GET) and when it's saved (POST), whatever name was posted.
- The 404 above is for a post with a valid anti-forgery token. A post with a missing or wrong token answers 400 whatever the `id`, as on the job edit page.
- The name is checked by `RenameArea`: trimmed, 1 to 100 characters after trimming, not "Whole house" in any mix of case, and not the name of another area of the house (A to Z count as a to z). The page adds no rule of its own. An area's own name, or its name in another case, is accepted.
- A saved rename stores the trimmed name and redirects to `/areas`.
- A refused rename saves nothing, answers 200 with the page, keeps in the field exactly what was posted (untrimmed, and empty if no `Name` field was posted), and shows one message about the field.
- The messages are those of `AreaMessages.ForName`: `NameEmpty` "Enter a name.", `NameTooLong` "The name must be 100 characters or fewer.", `NameTaken` "There is already an area with that name.", `NameKeptForNoArea` "Whole house is kept for jobs with no area. Choose another name."
- The message is `<p id="Name-error" class="error" role="alert">` straight after the field, and the field has `aria-describedby="Name-error"` only while the message is shown.

### 1. Opening the page

- **Given** the house has an area "Kitchen"
- **When** a member opens `/areas/{id}/rename` with that area's id
- **Then** the page has the heading "Rename area" (`h1`), a text field labelled "Name" (`<label for="Name">Name</label>`, `<input id="Name" name="Name" type="text" autocomplete="off">`) whose value is "Kitchen", a button "Save name", and a link "Cancel" to `/areas`
- **And** there is no message and the field has no `aria-describedby`

### 2. Renaming an area

- **Given** the house has areas "Kitchen" and "Garden"
- **When** a member changes "Name" on the Kitchen page to "  Pantry  " and presses "Save name"
- **Then** the area is stored as "Pantry" under its own id, and the response redirects to `/areas`
- **And** "Garden" is unchanged

### 3. An area may keep its own name or change only its case

- **Given** the house has an area "Garden"
- **When** a member saves its page with "Garden", "garden" or " Garden "
- **Then** the response redirects to `/areas` and the area is stored as "Garden", "garden" and "Garden" respectively

### 4. A name that breaks the rules is refused

- **Given** the house has areas "Kitchen" and "Garden"
- **When** a member saves the Kitchen page with a name that is empty, only spaces, 101 characters after trimming, "whole HOUSE", " Garden " or "GARDEN", or with no `Name` field at all
- **Then** nothing is stored, and the page answers 200 with the message for that problem, in `Name-error`: "Enter a name." for empty, spaces and no field, "The name must be 100 characters or fewer.", "Whole house is kept for jobs with no area. Choose another name.", and "There is already an area with that name." for the last two
- **And** the field holds what was posted (an empty value when no field was posted) and has `aria-describedby="Name-error"`
- **And** a name of exactly 100 characters, with or without spaces around it, is saved

### 5. A name taken after the page was opened is a message, not an error

- **Given** a member opened the Kitchen page, and then the house gained another area "Garden"
- **When** they save "Garden"
- **Then** the response is the page (status 200) showing "There is already an area with that name." in `Name-error`, the field holds "Garden", and the area is still "Kitchen"

### 6. An area the house doesn't have is a 404 when the page is opened

- **Given** the house has no area with a certain GUID, and another house has an area "Shed"
- **When** a member opens `/areas/{id}/rename` with that GUID, with the id of "Shed", or with an id that isn't a GUID such as `not-a-guid`
- **Then** each answers 404

### 7. An area the house doesn't have is a 404 when it's saved

- **Given** the same three ids as in scenario 6, and a valid anti-forgery token
- **When** a member posts to `/areas/{id}/rename` with a good name, an empty name, or no `Name` field
- **Then** each answers 404, and nothing is stored, including on "Shed"

### 8. A post without a valid token is a 400

- **Given** the house has an area "Kitchen"
- **When** a post to `/areas/{id}/rename` has no anti-forgery token or a wrong one, for Kitchen's id, for an unknown GUID or for `not-a-guid`
- **Then** each answers 400 and nothing is stored

### 9. The leftovers from #246's review are fixed

- **Given** the code as it is after #246
- **When** this change is built
- **Then** `AreaProblem.NameTaken`'s summary reads "Another area of the house already has this name."
- **And** the class summary of `FakeAreaRepository` covers renaming too: a rename ignores `TakenNames` and is refused when another area of the house has the name
- **And** the storage test `AnAreaMayChangeTheCaseOfItsOwnStoredName`, renamed `AnAreaMayKeepItsOwnStoredNameOrChangeItsCase`, also tries the area's exact own name ("Garden" for an area "Garden"), which is renamed with no clash

## Out of scope

- Any change to `/areas` itself, including links to the rename page (#250), and deleting an area (#226).
- Any change to the add form or to the message texts.
- A special case for an existing area called "Whole house".
- A migration: the schema doesn't change.

## Assumptions

1. The page has `@page "/areas/{id}/rename"` with no `:guid` constraint, and reads the id from `RouteData.Values["id"]`. *(Confirmed by the owner, in the issue.)*
2. `AreaId` gets `TryParse(string?, out AreaId)` modelled on `JobId.TryParse`. *(Confirmed by the owner, in the issue.)*
3. `RenameArea` is registered as scoped in `Program.BuildApp`, beside `AddArea`. *(Confirmed by the owner, in the issue.)*
4. The refusal messages are the ones in `AreaMessages.ForName`, with no new text. *(Confirmed by the owner, in the issue.)*
5. A `NotFound` result from `RenameArea` (an area lost between lookup and save) answers 404, as `EditJobModel` does. *(Unconfirmed: follows the job edit page.)*
6. The field, button and link use the names in scenario 1. The form is `<form method="post">` with no `action`, and the link has class `cancel`, which the layout already styles at 44px. *(Confirmed by the owner for the names, in the issue. Unconfirmed: the form markup, which copies `Areas.cshtml`.)*
7. The area's current name is shown by the model loading the area from `IAreaRepository.ListAsync`, as `RenameArea` does. The page needs no new repository method. *(Unconfirmed: the smallest change.)*

## Open questions

None.

## Size

About 260 changed lines: production 85 (logic and wiring), tests 165, test infrastructure 10, configuration and docs 0.

Eight page and page-model scenarios at 20 lines each is 160, plus about 5 for the extra row in the storage test (scenario 9). Production covers `RenameArea.cshtml`, its model, `AreaId.TryParse`, the registration and the summary fix. Test infrastructure is a small change to `FakeAreaRepository`. This is over 250. The owner approved one PR of up to 400 lines, because a page that can't save isn't worth shipping alone.

## Notes for the implementer

- Follow `EditJob.cshtml` and `EditJob.cshtml.cs` for the 404s, the message under the field and keeping what was typed. For a post with no `Name` field, follow `Areas.cshtml.cs`: `Name ??= ""`, with `[DisplayFormat(ConvertEmptyStringToNull = false)]`.
- Name the page model so the file is `Pages/RenameArea.cshtml`. `RenameArea` is already a Core class, so call the model `RenameAreaModel`, as `EditJobModel` is for `EditJob`.
- `TypedIdRules` forbids a `string` or `Guid` parameter or property named `id`. Read the route value as `EditJobModel.TryReadJobId` does. A `:guid` constraint in the route would break `MembershipGateRules`, which can't walk a constrained one.
- `RenameArea.RenameAsync` looks the area up first, returns `Found` false for an unknown or another house's area, then checks the name, then asks the repository. `RenameAreaResult.Area` carries the renamed area, so a successful post needs only the redirect.
- To show the current name on GET, list the house's areas with `IAreaRepository.ListAsync` and pick the one with the id. No id match is a 404.
- `FakeAreaRepository.RenameAsync` ignores `TakenNames` and compares the new name with the house's other areas, so scenario 5's test adds a second area "Garden" after loading the page and before posting. It can't use `SubmitFormAsync`, which loads the page and posts straight away; build the request by hand as `AreasPageTests.ANameTakenAfterThePageLoadedIsAMessageOnThePage` does.
- For the 404 posts in scenario 7 use `PostWithTokenFromAsync` with the token of `/areas`, as `EditJobPageTests` does with `/`. `SubmitFormAsync` loads the page it posts to first and fails the test when that isn't a 200. For scenario 8, build the post by hand, as `EditJobPageTests.APostWithoutAValidAntiForgeryTokenIsABadRequestWhateverTheId` does, and add the unknown GUID, which that test doesn't try. `SubmitFormAsync`'s `token` parameter is the sign-in token, and it always posts a valid anti-forgery one.
- Repository and page tests must show that a rename stays inside one house (ADR 0005): scenarios 6 and 7 use another house's area.
- Tests: model on `AreasPageTests` and `EditJobPageTests`. Blank lines between arrange, act and assert, no comments marking them, and PascalCase sentence names.
- `AreaStorageTests.Rename.cs`: add `"Garden"` as an `[InlineData]` row of `AnAreaMayChangeTheCaseOfItsOwnStoredName` (the seeded area is "Garden"), and rename the test to `AnAreaMayKeepItsOwnStoredNameOrChangeItsCase`.
- No guardrail file needs to change.
