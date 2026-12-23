Status: paused: work in progress

Stopped as too-big: 466 changed lines against an approved 400.

Done: every scenario of the spec is built and tested, and `factory test` passed on the last commit of code.
`JobId.TryParse`, repository find and update, the `EditJob` use case, the edit page, the "Edit" and "Cancel" links.

Left: nothing functional. The change has to be split (or cut below 400) before it can merge.
Proposed split:
1. Find and update a job within its house: `JobId.TryParse`, `IJobRepository.FindAsync`/`UpdateAsync`, the adapter,
   the fake, `IdTests` and `JobStorageTests` (about 110 lines).
2. Edit a job page: `EditJob`, the page, links, style, `EditJobPageTests` and the post helper (about 355 lines).
