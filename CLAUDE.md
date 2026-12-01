# CLAUDE.md

House Todo List: a small app for one house to share its jobs. Every agent run (spec, implementer, reviewer) and every owner session gets this file. It holds the conventions the code follows; `docs/product.md` says what to build, `ARCHITECTURE.md` how it fits together, and `docs/adr/` why. Read those first: where they and this file disagree, they win.

## Code

- Three projects, with the dependency rules in `ARCHITECTURE.md`, enforced by `HouseTodoList.ArchitectureTests`: domain, use cases and ports in `HouseTodoList.Core`; EF Core and SQLite in `HouseTodoList.Adapters`; Razor Pages, token validation and the composition root in `HouseTodoList.Web`.
- Logic lives in Core's use cases. Page handlers stay thin: they call a use case and show its result.
- Expected failures, such as validation, come back from Core as results, not exceptions.
- Every row carries a `HouseId`, and every query is scoped to the signed-in member's house (ADR 0005).
- Inject `TimeProvider` for the time; never read the clock directly.
- Registration happens in `Program.BuildApp`; `Program.Main` only runs it. Storage registers through extension methods in Adapters that take what they need (such as a path), not ASP.NET Core types.
- Each project has a placeholder type and test, there only for the harness. Delete them in the first change that adds real code to that project.

## Storage

- The `DbContext`, repositories and migrations are in `HouseTodoList.Adapters`, under `Migrations/`. Migrations apply at startup.
- `HouseTodoList.Adapters` is also the EF Core startup project (`.config/factory.json`), so it holds the `IDesignTimeDbContextFactory`, and it is the only project that references `Microsoft.EntityFrameworkCore.Design`. Web stays free of EF Core.
- Schema changes are additive (expand, then contract): a new version starts against the old database and the old version may still be running.

## Tests

- xUnit. Unit tests are sociable: they test Core and Web through their public surface, with hand-written fakes for the repositories and the clock. There's no mocking library.
- Integration tests run Adapters against a real SQLite file in a temporary folder.
- Name a test for the behaviour it proves, as a sentence in PascalCase: `TheHealthEndpointSaysTheAppIsHealthy`. Underscores fail the analysers, and a name that needs the spec to make sense is a bad name.
- Arrange, act and assert are separated by blank lines, with no comments marking them.
- Web counts as core code: it is unit-tested and mutation-tested, so test its behaviour, not only that it runs.
