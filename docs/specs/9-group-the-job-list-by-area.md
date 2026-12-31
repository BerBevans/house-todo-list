## Summary

The job list on `/` is grouped by area, so the house can be read room by room. Open jobs and done jobs are each split under headings: "Whole house" for jobs with no area, then one heading for each area that has jobs in that list.

## Acceptance criteria

The rules these scenarios follow from:

- The open jobs and the done jobs are grouped separately. A job is in the group of its own area (`Job.AreaId`), or in the "Whole house" group if it has none. A job whose area isn't among the areas the page loaded joins the same "Whole house" group, so every job is always shown and no list has two groups for the whole house. (The page reads jobs first and areas second, so once #226 is built an area can be deleted in between. The database clears it from its jobs, so "Whole house" is right.)
- The groups of a list come in this order: "Whole house" first, then the areas, in the order `IAreaRepository.ListAsync` gives (by name, A to Z counting as a to z). A group with no jobs in that list isn't shown, "Whole house" included. A list with no jobs shows no group, and the existing "No open jobs." and "No jobs yet." messages are unchanged.
- Inside a group the order is the one `IJobRepository.ListAsync` already gives: priority (High, Medium, Low), then oldest first, then ID. The groups don't change it, so a High job in an area can come below a Low "Whole house" job in the list as a whole. This is the owner's choice.
- Markup. The open jobs are in `<section id="open-jobs">` and the done jobs in `<section id="done-jobs">`. A section is a wrapper only and is not a list; the `id`s are the ones the lists had, moved from the `<ul>` to the section. Inside a section, each group is an `<h3 class="area-name">` holding the group's heading text, directly followed by its own `<ul class="jobs">` (no `id`) holding one `<li>` per job. The headings are `h3` in both sections. Directly before the open section is a new, visible `<h2 id="open-heading">Open jobs</h2>`, shown only when there are open jobs, so the open groups sit under "Open jobs" as the done groups sit under "Done jobs", and no heading level is skipped. The class is the one names on `/areas` have, so a long name wraps on a phone. No outer list holds the groups, and nothing other than a job is a list item.
- A heading's text is the area's name as stored, or "Whole house".
- A job's row is unchanged: title, priority, description, and its buttons and link, with the names they have now ("Edit " + title, "Mark done " + title, "Delete " + title, "Undo " + title). The row doesn't show the area, as the heading does.
- "Done jobs" (`id="done-heading"`) and the "Clear done jobs" button stay as they are, between the "Done jobs" heading and the done section, once for all the done groups. Clearing still deletes every done job, whatever its area.
- Only the signed-in member's house's jobs and areas are used (ADR 0005). Another house's areas never make a heading.
- Nothing else on `/` changes apart from the "Open jobs" heading above: the add form, the "Areas" link, the messages, and what marking done, undoing, deleting, clearing and editing do. The heading follows a job's area as stored, and a job marked done or undone keeps its area and so its group.

### 1. Open jobs are grouped under "Whole house" and each area

- **Given** a signed-in member whose house has the areas "Shed", "garden" and "Bathroom", and open jobs: "Mend fence" in "garden", "Fit bath" in "Bathroom", "Paint door" in "Shed", "Buy bulbs" in "garden", and "Change fuse" with no area
- **When** they open `/`
- **Then** the page shows the `h2` "Open jobs", directly followed by `open-jobs`, which holds four `h3` headings in this order: "Whole house", "Bathroom", "garden", "Shed", each directly followed by a `ul` holding that group's jobs
- **And** "Whole house" holds "Change fuse", "Bathroom" holds "Fit bath", "garden" holds "Mend fence" and "Buy bulbs", and "Shed" holds "Paint door"
- **And** an add refused for an empty title shows the same groups below the form

### 2. A group with no jobs is not shown

- **Given** a house with the areas "Garden" and "Shed", where only "Shed" has an open job, and no open job without an area
- **When** a member opens `/`
- **Then** `open-jobs` has one heading, "Shed", and no "Whole house" or "Garden" heading
- **And** a house with no areas and one open job with no area shows the single heading "Whole house"
- **And** with an open job with no area and another whose area ID isn't one of the house's areas, `open-jobs` has one "Whole house" heading holding both jobs, in the existing order, and a done job with such an area ID is under "Whole house" in `done-jobs` (this needs the fake repositories: the database refuses an area that doesn't exist)

### 3. Inside a group the existing order holds

- **Given** a house with the areas "Bathroom" and "bathroom-2", and open jobs created in this order: Low "Sweep yard" with no area, Medium "Fix tap" in "Bathroom", High "Fit bath" in "Bathroom", Medium "Tile floor" in "Bathroom" created after "Fix tap", and High "Remodel the bathroom" in "bathroom-2"
- **When** a member opens `/`
- **Then** "Whole house" holds "Sweep yard"; "Bathroom" holds "Fit bath", "Fix tap", "Tile floor" in that order; and "bathroom-2" holds "Remodel the bathroom"
- **And** "Sweep yard" (Low, whole house) is listed above "Remodel the bathroom" (High, an area), because the groups are in a fixed order and don't follow priority

### 4. Done jobs are grouped the same way, under the one clear button

- **Given** a house with the areas "Garden" and "Shed", an open job in "Shed", and done jobs: "Old fence" in "Garden", "Old bulbs" in "Garden", "Old tap" with no area
- **When** a member opens `/`
- **Then** the page shows `h2` "Done jobs", then one "Clear done jobs" button, then `done-jobs` with the headings "Whole house" ("Old tap") and "Garden" ("Old fence", "Old bulbs", in the repository's order), and no "Shed" heading in it
- **And** `open-jobs` has only the heading "Shed", so a group is chosen by its list: an area with only open jobs makes no heading under "Done jobs", and one with only done jobs makes none among the open jobs
- **And** posting "Clear done jobs" deletes all three done jobs, the open job stays, and `done-jobs` and the "Done jobs" heading are gone

### 5. A job's buttons still act on that job within its group

- **Given** an open job "Mend fence" in "Garden", an open job "Change fuse" with no area, and a done job "Old tap" in "Garden"
- **When** a member sees `/`, then posts the "Mark done Mend fence" form, then the "Undo Mend fence" form
- **Then** each row has the buttons and link it has today, named by its own title, in the group of its job's area
- **And** after "Mark done Mend fence", "Mend fence" is in the "Garden" group of `done-jobs` (with "Old tap") and no longer in `open-jobs`; after "Undo Mend fence" it is back under "Garden" in `open-jobs`

### 6. Another house's areas and jobs make no group

- **Given** a signed-in member whose house has the area "Garden" and one open job with no area, and another house with the area "Attic" and an open job in "Attic"
- **When** the member opens `/`
- **Then** `open-jobs` has only the heading "Whole house", holding the member's job, with no "Attic" or "Garden" heading

### 7. The page's structure

- **Given** a house with open and done jobs in an area and in the whole house
- **When** a member opens `/`
- **Then** every group heading in `open-jobs` and `done-jobs` is an `h3` with the class `area-name`, "Whole house" included, and the only `h2`s are "Open jobs" (`id="open-heading"`), directly before `open-jobs`, and "Done jobs", in that order
- **And** `open-jobs` and `done-jobs` are not `ul` elements, every `ul` in them holds only `li` job rows, no `li` holds another list, and `id="open-jobs"` appears once and `id="done-jobs"` appears once
- **And** with no open jobs the page shows "No open jobs." (`id="no-open-jobs"`), no `open-heading` and no `open-jobs`; with no jobs at all it shows "No jobs yet." and neither section nor `h2`

## Out of scope

- Showing the area on a job's row, collapsing groups, or counts in headings.
- Renaming or deleting areas (#226), and anything on `/areas`.
- Any change to ordering, stored data, migrations, the repositories or `Core`.
- Refusing "Whole house" as an area's name (#226).
- Changes to the add form, the edit page or the `/areas` page.

## Assumptions

1. The "Open jobs" heading's ID is `open-heading`, to match `done-heading`. *(Unconfirmed: the owner asked for the heading, not the ID.)*
2. The wrapper is a `section` with the old list `id`, and the `ul` keeps `class="jobs"`. *(Unconfirmed: keeps the existing helpers' `id`s meaningful with the least markup, and fits "nothing else becomes a list".)*
3. The whole-house group has no `id` of its own, and groups are found by their heading text. *(Unconfirmed: the spec may state no ids beyond what scenarios rely on.)*
4. Grouping is done in `IndexModel` from the jobs and areas it already loads, so there is no new query. *(Unconfirmed: both are already read in `LoadAsync`.)*

## Open questions

None. The owner decided both on 2026-12-31: a visible "Open jobs" heading, and refusing "Whole house" as an area's name in #226. An area that already has that name gets its own group, under its own heading like any other.

## Size

About 250 changed lines: production 60 (logic and wiring), tests 160, test infrastructure 30, configuration and docs 0.

Production: a group type and grouping method in `Index.cshtml.cs` (about 20 lines), and `Index.cshtml` rewritten to wrap and loop over the groups for both lists (about 40 added and removed). Tests: seven scenarios at about 20 lines each, with scenarios 2 and 7 each holding more than one case. Infrastructure: `JobLists.cs`, `Row` in `JobsPageTests.cs`, and the adjacency checks in the existing tests listed below, a line or two each.

## Notes for the implementer

- ADR 0005: only the member's house's jobs and areas. `IndexModel.LoadAsync` already loads both lists; group `Jobs` by `AreaId` and use `Areas` for the order and the names. Read `docs/specs/220-order-the-job-list-by-priority.md`, `210-show-each-job-s-priority-in-the-list.md` and `186-clear-completed-jobs.md`, whose rules stay, with two exceptions: where any older spec calls `open-jobs` or `done-jobs` a list, it is now a section holding one list per group, and the order in 220 now holds within each group.
- `JobsThatAre(done)` is called from `Index.cshtml`; those calls change. Jobs keep the repository's order within a group.
- Tests and helpers that read `<ul class="jobs" id="open-jobs">` or `done-jobs` must change. Make `JobLists.ListWithId` read `<section id="{id}">…</section>`, so `TitlesIn` still returns the titles of a whole section, top to bottom, across its groups, and change `Row` in `JobsPageTests.cs` the same way. The "Open jobs" heading now sits between the "Areas" link and the open section. Then update these assertions that expect the old `<ul>` or place it next to the "Areas" link or the "Clear done jobs" form: `UndoJobPageTests.cs` (lines 52, 144), `DeleteJobPageTests.cs` (51), `DoneJobPageTests.cs` (54, 70), `ClearDoneJobsPageTests.cs` (46, 79, 184), and the `InlineData` in `AreasPageTests.cs` (39; it is escaped, so use the "Open jobs" heading alone). `AJobAddedWithADescriptionShowsItUnderItsTitle` in `JobsPageTests.cs` (188) matches the row's exact indentation, which changes: match `\s*` between the `div`s instead, and still require the title, the priority and the description directly after one another. Other tests that call `TitlesIn`, `ListWithId` or `Row` keep working through the helpers, but check the whole run, as `DoneJobPageTests.cs` line 115 and the `DoesNotContain("done-jobs")` checks expect an absent section.
- A heading is found in tests by `<h3 class="area-name">Name</h3>\s*<ul class="jobs">(.*?)</ul>`; add a small helper in `JobLists.cs` for a group's titles rather than repeating it. It takes the section's ID and looks only inside that section, since the same area can have a group in both.
- The `.jobs` and `.area-name` styles in `_Layout.cshtml` stay as they are; no guardrail file needs to change.
