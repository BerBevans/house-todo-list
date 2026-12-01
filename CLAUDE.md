# CLAUDE.md

House Todo List: a small app for one house to share its jobs. Every agent run and owner session gets this file. `docs/product.md` says what to build, `ARCHITECTURE.md` how it fits together and which project may use what, and `docs/adr/` why; read them first. This file adds only the conventions they don't spell out.

## Code

- Inject `TimeProvider` for the time; never read the clock directly.
- Storage registers through extension methods in Adapters that extend `IServiceCollection` and take what they need (such as a database path), never ASP.NET Core types.

## Storage

- `HouseTodoList.Adapters` is the EF Core startup project as well as the migrations project (`.config/factory.json`), so the `IDesignTimeDbContextFactory` lives there, and it is the only project that references `Microsoft.EntityFrameworkCore.Design`, with `PrivateAssets="all"` so EF Core doesn't flow on into Web.

## Tests

- xUnit with its own `Assert`. There is no assertion or mocking library: unit tests use hand-written fakes for the repositories and the clock.
- Identity is always tested through the stub issuer `ARCHITECTURE.md` describes, signing tokens with a test key. Never replace the authentication handler or add a setting that skips authentication.
- Repository tests check that every query stays inside one house (ADR 0005).
- Name a test for the behaviour it proves, as a sentence in PascalCase: `TheHealthEndpointSaysTheAppIsHealthy`. Underscores fail the analysers, and a name that needs the spec to make sense is a bad name.
- Arrange, act and assert are separated by blank lines, with no comments marking them.
