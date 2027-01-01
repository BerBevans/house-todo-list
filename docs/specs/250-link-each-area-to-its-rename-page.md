## Summary

Each area on the areas page (`/areas`) gets a "Rename" link to its rename page, `/areas/{id}/rename`, which #249 adds. A member can now reach the rename page from the list instead of typing its address.

## Acceptance criteria

The rules behind every scenario:

- Each item of `ul#areas` is `<li>` holding, in this order, `<span class="area-name">` with the area's name and an `<a>` with the text "Rename". The `<li>` itself no longer carries the `area-name` class.
- The link's `href` is `/areas/` followed by the area's GUID (as `Id.Value.ToString()`, lower case with hyphens) and `/rename`.
- The link's accessible name is `aria-label="Rename "` followed by the area's name, exactly as the name is stored.
- The name is HTML-encoded, as all page text is.
- Every "Rename" link is at least 44px high and 44px wide, and a name of any length, including one with no spaces, wraps rather than widening the page.
- The list's order, the add form, the "No areas yet." message and the "Back to the jobs" link are unchanged.

### 1. Each area shows its name and a Rename link

- **Given** the house has areas "Kitchen" and "Garden"
- **When** a member opens `/areas`
- **Then** `ul#areas` has one `<li>` per area, in the order the page already lists them, each holding `<span class="area-name">` with the area's name followed by one link with the text "Rename"
- **And** the `<li>` elements have no `class` attribute

### 2. The link goes to that area's rename page

- **Given** the house has areas "Kitchen" and "Garden", with ids K and G, and another house has an area "Attic"
- **When** a member opens `/areas`
- **Then** the Rename link in Kitchen's item has `href` `/areas/K/rename`, and the one in Garden's item has `href` `/areas/G/rename`
- **And** there are exactly two Rename links on the page, one per area of this house. Another house's area has none.

### 3. Each link has its own accessible name

- **Given** the house has areas "Kitchen" and "Garden"
- **When** a member opens `/areas`
- **Then** the links have `aria-label="Rename Kitchen"` and `aria-label="Rename Garden"`, and the visible text of both is "Rename"

### 4. A name with markup characters is shown as text

- **Given** the house has an area named `Bath & <b>Loo</b>`
- **When** a member opens `/areas`
- **Then** the span holds `Bath &amp; &lt;b&gt;Loo&lt;/b&gt;`, the link's `aria-label` is `Rename Bath &amp; &lt;b&gt;Loo&lt;/b&gt;`, and the link's `href` ends `/rename` after the area's id

### 5. The Rename links are easy to tap

- **Given** the house has an area
- **When** a member opens `/areas`
- **Then** the Rename link has a class that a stylesheet rule in the layout gives `display: inline-flex; align-items: center; min-height: 44px; min-width: 44px;`
- **And** the existing rules `.job-edit, .cancel`, `.areas-link, .back-link` and `.area-name` are unchanged

### 6. A long name with no spaces still wraps

- **Given** the house has an area whose name is 100 `a` characters
- **When** a member opens `/areas`
- **Then** the span `<span class="area-name">` holds the whole name, and the layout's `.area-name { overflow-wrap: anywhere; }` rule applies to it

## Out of scope

- The rename page itself (#249), deleting an area (#226), and any change to the add form.
- Rename links anywhere but `/areas`, such as on the jobs page's area headings.
- Any change to the messages or to how areas are ordered.

## Assumptions

1. The link has a new class `area-rename`, styled by a new rule in `_Layout.cshtml`, placed beside the `.areas-link, .back-link` rule. It isn't added to `.job-edit, .cancel` (pinned whole by `EditJobPageTests`) or to `.areas-link, .back-link` (pinned by `AreasPageTests`). *(Unconfirmed: the issue allows reusing a class or writing a new rule. An existing class would give the size, but its name describes a different link.)*
2. The link carries its accessible name as `aria-label`, as the job list's "Edit" links do. *(Confirmed by the owner, in the issue.)*
3. The area's id is written with `area.Id.Value`, as the jobs page writes job ids. The link is a plain `href`, not `asp-page`, to match `Index.cshtml`. *(Unconfirmed.)*
4. Nothing else on the page changes, so the name and the link sit inline in the `<li>`, the link after the span, with no extra wrapper element. *(The span before the link in the same `<li>` is confirmed by the owner, in the issue. The rest is unconfirmed.)*

## Open questions

None.

## Size

About 135 changed lines: production 10 (logic and wiring), tests 125, test infrastructure 0, configuration and docs 0.

Six scenarios at about 20 lines each is 120, and the `Listed` helper and `ALongAreaNameWithNoSpacesWrapsAnywhere` in `AreasPageTests` need small edits for the new markup. Production is the new `<li>` markup in `Areas.cshtml` and one rule in `_Layout.cshtml`.

## Notes for the implementer

- Depends on #249: the links point at the page it adds (`docs/specs/249-rename-an-area-on-its-own-page.md`). Build this after it has merged.
- Change `src/HouseTodoList.Web/Pages/Areas.cshtml` (the `<li class="area-name">@area.Name</li>` line) and add one rule to the stylesheet in `src/HouseTodoList.Web/Pages/Shared/_Layout.cshtml`. Copy how `Index.cshtml` writes the job "Edit" link: `<a class="job-edit" href="/jobs/@job.Id.Value/edit" aria-label="Edit @job.Title">Edit</a>`.
- In `tests/HouseTodoList.UnitTests/AreasPageTests.cs`, `Listed` reads each `<li>`'s whole text with `<li[^>]*>(.*?)</li>`, so it would read "Kitchen" plus the link, or nothing at all if the `<li>` spans several lines. Make it read the `area-name` span's text alone. `ALongAreaNameWithNoSpacesWrapsAnywhere` expects `<li class="area-name">…</li>`, so update it to the span.
- Check the other whole-page assertions on the list can still fail with the new markup: `TheNameIsTrimmedBeforeItIsSavedAndListed`, `ANameTheHouseHasIsRefusedAndTheAreasStayListed`, `OnlyThisHousesAreasAreListedInTheOrderTheRepositoryGivesThem`, `AddingAnAreaSavesItAndRedirectsToTheListWithAnEmptyField`, `ANameThatExtendsWholeHouseIsAddedAndListedWithNoMessage` and `AnAreaAlreadyNamedWholeHouseIsStillListed` all go through `Listed`. `DoesNotContain("Attic", …)` now also covers the links, and the scenario 2 test should use another house's area in the same way, per ADR 0005.
- The test for scenario 5 should follow `TheLinksBetweenThePagesAreAtLeast44PixelsHighAndWide`, which asserts the exact rule text from the layout.
- `TypedIdRules` doesn't affect this, as the page writes an existing `AreaId`. `MembershipGateRules` is unaffected, since no route is added.
- No guardrail file needs to change.
