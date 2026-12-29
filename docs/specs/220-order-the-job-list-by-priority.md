## Summary

The list on `/` shows a house's jobs in priority order: High first, then Medium, then Low. Within one priority, the oldest job comes first. This puts the most pressing jobs at the top, now that members can choose a priority when adding a job (#215). The same PR makes three small tidy-ups from #218's review, with no change in behaviour.

## Acceptance criteria

The rules these scenarios follow from:

- `IJobRepository.ListAsync` returns the house's jobs ordered by priority (High, then Medium, then Low), then by `Created`, oldest first, then by job ID. The ID decides only when priority and `Created` are both equal.
- The order doesn't look at whether a job is done. The page already shows open jobs and done jobs apart, and each of the two lists keeps the order of the repository's list. So the open jobs are in priority order, and so are the done jobs.
- Only the house's own jobs are listed (ADR 0005). Another house's jobs never appear in the list and never change the order.
- The real repository and the unit tests' `FakeJobRepository` order jobs the same way.
- No page text, address, field, button or message changes, and no migration is needed: priorities are stored as High -1, Medium 0, Low 1, so sorting by the stored number puts High first.

### 1. Open jobs are listed High, then Medium, then Low

- **Given** a house with open jobs added in this order: Low "Paint shed", High "Fix gutter", Medium "Buy bath"
- **When** a member opens `/`
- **Then** the open jobs show in the order "Fix gutter", "Buy bath", "Paint shed".

### 2. Done jobs are listed in priority order too

- **Given** a house with done jobs added in this order: Low "Old shed", High "Old gutter", Medium "Old bath"
- **When** a member opens `/`
- **Then** the done jobs show in the order "Old gutter", "Old bath", "Old shed", and the open jobs, if any, are still listed separately.

### 3. Jobs of the same priority are listed oldest first, then by ID

- **Given** a house with three Medium jobs, the first created later than the other two, and the other two created at exactly the same time
- **When** the house's jobs are listed
- **Then** the two jobs with the same time come first, ordered by job ID, and the later one comes last. Reversing the order they were stored in doesn't change this.

### 4. A newer job of a higher priority comes before an older one of a lower priority

- **Given** an older Low job and a newer High job in the same house
- **When** the house's jobs are listed
- **Then** the High job comes first.

### 5. Another house's jobs are neither listed nor change the order

- **Given** two houses, where the other house has High, Medium and Low jobs, some older than this house's jobs
- **When** this house's jobs are listed
- **Then** only this house's jobs are returned, in priority order, and none of the other house's jobs appear.

### 6. Done jobs don't change the order the repository returns

- **Given** an older done Medium job and a newer open Medium job in the same house
- **When** the house's jobs are listed
- **Then** the older done job comes before the newer open one. The existing test that expects this, `ADoneJobCanBeDeletedAndTheOtherJobsAreUnchanged` in `JobStorageTests`, passes unchanged.

### 7. The tidy-ups change no behaviour

- **Given** the wording and code touched by the tidy-ups
- **When** the existing tests run
- **Then** they all pass with no change to their setup or assertions, a refused add shows the same messages as before, and adding a job with a valid priority still stores that priority.

## Out of scope

- The edit page, and changing a job's priority (#209).
- Filtering or grouping by priority.
- A different order for done jobs.
- Any change to storage, the stored numbers or a migration.
- Any change to guardrail files.

## Assumptions

1. Page checks read the order of the titles in the existing open list (`#open-jobs`) and done list (`#done-jobs`), so no new `id` or accessible name is needed. *(Unconfirmed: the issue changes no page markup.)*
2. The repository sorts by `Priority` as the stored number, then `Created`, then `Id`, in the database query. *(Confirmed by the owner.)*
3. Tidy-up one: in `JobMessages.cs`, the summary "The message about the title, or null" regains its missing space, and the blank line between the message constants is removed. *(Confirmed by the owner.)*
4. Tidy-up two: in `AddJob.cs`, `chosen!.Value` is replaced by a check the compiler can follow, such as a pattern match that returns early when the priority is null. The problems reported and their order are unchanged. *(Confirmed by the owner.)*
5. Summary comments saying "oldest first" are widened where they would now be untrue: `IJobRepository.ListAsync`, `IndexModel.Jobs`, and the `FakeJobRepository`. The test `JobsAreListedOldestFirst` in `JobStorageTests` is renamed to say that it holds within one priority, and its body doesn't change. That rename is the only edit to an existing test. *(Confirmed by the owner.)*

## Open questions

None.

## Size

About 135 changed lines: production 25 (the new ordering in the real repository 3, widened comments on the interface, page model and fake 12, the two `JobMessages.cs` tidy-ups 3, the `AddJob.cs` rewrite 7), tests 100 (scenarios 1 to 7 at about 14 lines each, since most are small additions to existing page and storage tests, and scenario 7 is covered by existing tests), test infrastructure 10 (the `FakeJobRepository` ordering), configuration and docs 0.

## Notes for the implementer

- Read ADR 0005 (house scope), `docs/specs/12-prioritise-jobs.md` (`JobPriority`, High -1, Medium 0, Low 1), and `docs/specs/215-choose-a-job-s-priority-when-adding-it.md` (the add form and `AddJob`).
- Existing code: `src/HouseTodoList.Adapters/JobRepository.cs` (`ListAsync` currently orders by `Created` then `Id`; add the priority key first), `src/HouseTodoList.Core/IJobRepository.cs` (the "oldest first" summary), `src/HouseTodoList.Web/Pages/Index.cshtml.cs` (`Jobs` says "oldest first"; `JobsThatAre` keeps the order) and `src/HouseTodoList.Core/AddJob.cs` (`chosen!.Value`).
- `JobMessages.cs` is at `src/HouseTodoList.Web/JobMessages.cs`.
- The unit tests' `FakeJobRepository` must sort exactly like the real one, so page tests fail if the page re-sorts or drops the order.
- The database test should include ties on priority and on created time, and another house's jobs, so a query that drops the house filter or any sort key fails. Follow `JobStorageTests` and ADR 0005.
- No existing test's setup or assertions change, including the one that expects an older done job before a newer open one of the same priority. The rename in assumption 5 is the only edit to an existing test.
- `Created` is stored as UTC ticks, so ordering by it already works on SQLite. Don't change it.
- Tests: xUnit `Assert`, hand-written fakes, PascalCase sentence names, no arrange/act/assert comments.
- No guardrail file or package needs to change.
