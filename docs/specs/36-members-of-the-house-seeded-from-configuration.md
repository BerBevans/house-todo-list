## Summary

When the app starts, it reads the house's members (an email and a role each) from configuration and makes sure they are stored against the house. Sign-in (#4) can then check a verified email against a real member list. Nothing in this issue lets anyone sign in or see a page.

## Acceptance criteria

### 1. First start seeds the configured members

- **Given** an empty database with the house seeded (#35) and configuration listing `alex@example.com` as an owner and `sam@example.com` as a helper
- **When** the app starts
- **Then** the house has exactly two members, with those emails and roles

### 2. Restarting does not duplicate members

- **Given** the members from scenario 1 are already stored
- **When** the app starts again with the same configuration
- **Then** the house still has exactly two members

### 3. A member added to configuration is added on the next start

- **Given** `alex@example.com` is stored as a member and configuration now also lists `jo@example.com` as an owner
- **When** the app starts
- **Then** the house has both members

### 4. A member removed from configuration stays

- **Given** `alex@example.com` and `sam@example.com` are stored and configuration now lists only `alex@example.com`
- **When** the app starts
- **Then** `sam@example.com` is still a member (see assumption 2)

### 5. Emails compare case-insensitively

- **Given** `alex@example.com` is stored as a member
- **When** configuration lists `Alex@Example.com` and the app starts, or the repository is asked whether `ALEX@EXAMPLE.COM` is a member of the house
- **Then** no second member is added, and the lookup finds the existing member

### 6. Member queries are scoped to a house

- **Given** two houses, each with a member, one of them `alex@example.com` in the first house only
- **When** the repository is asked for `alex@example.com` or for the member list in the second house
- **Then** the first house's member is never returned

### 7. Production with no members configured refuses to start

- **Given** the environment is Production and configuration lists no members
- **When** the app starts
- **Then** it fails at startup with a log message saying that no members are configured, and serves nothing

### 8. Development with no members configured starts

- **Given** a non-Production environment and no members configured
- **When** the app starts
- **Then** it starts normally and the house has no members

### 9. Invalid configuration refuses to start

- **Given** a configured member whose email, once trimmed, is empty or does not have exactly one `@` with at least one character on each side (for example `alex`, `@example.com`, `alex@`, `a@@b`); or a member with an unknown role; or the same email twice (ignoring case)
- **When** the app starts
- **Then** it fails at startup with a message naming the problem, and stores nothing

### 10. Email checks go no further than that

- **Given** a configured member with the email `a@b` (one `@`, a character each side, no dot)
- **When** the app starts
- **Then** the member is accepted and stored; nothing stricter than the rule in scenario 9 is checked

### 11. The migration creates the table

- **Given** a database at the state #35 leaves it in
- **When** the new migration is applied
- **Then** a `Members` table exists with a GUID id, `HouseId` (a foreign key to `Houses`), email and role, and the same email cannot be stored twice for one house (case-insensitively)

## Out of scope

- Checking tokens, the 403 for non-members, or any use of the member list at request time (#4).
- An invite page or any way to add, change or remove members while the app runs (#14).
- Showing members anywhere in the UI.
- Changing `deploy/compose.yaml` (see the notes).
- Creating houses; the single house comes from #35.
- Email validation beyond the rule in scenario 9 (no dot check, no RFC parsing).

## Assumptions

1. Roles are `Owner` and `Helper`, stored as text. Roles carry no different rights yet. *(Confirmed by the owner.)*
2. Seeding only adds missing members. It never removes a member and never changes a stored member's role. *(Confirmed by the owner.)*
3. Members are configured as a list under a `Members` section, each with `Email` and `Role`, so they can be given as environment variables such as `Members__0__Email`. *(Confirmed by the owner.)*
4. Emails are trimmed and stored in a normalised (lower-case) form, and compared case-insensitively. *(Confirmed by the owner.)*
5. Seeding runs after migrations and after the house is seeded, in the same startup step #35 provides, and targets that one house. *(Confirmed by the owner. #35 isn't in the repo yet, so its exact shape is assumed.)*
6. The `Member` type, `MemberRole`, and the repository port (add, find by email within a house, list for a house) live in `HouseTodoList.Core`. A small seeding use case in Core decides what to add. The EF Core repository lives in `HouseTodoList.Adapters`. *(Confirmed by the owner.)*
7. In Production with no members configured, the app refuses to start with a clear log message; other environments start with none. *(Confirmed by the owner.)*
8. A malformed email is one that, once trimmed, is empty or does not have exactly one `@` with at least one character on each side. Nothing stricter. *(Confirmed by the owner.)*
9. Role names are matched case-insensitively when read from configuration (`owner` and `Owner` both work) and stored as `Owner` or `Helper`. *(Unconfirmed: environment variables are easy to mistype in case, and the role set is closed either way.)*

## Open questions

None.

## Size

About 235 changed lines: Core types, port, seeding use case and validation (~60), EF Core configuration, repository and startup wiring (~55), migration file (~50), unit tests for seeding and validation (~40), integration tests for the repository and migration (~30). If #35's shape forces more, the estimate may rise; the implementer should flag it before passing 250.

## Notes for the implementer

- Read ADR 0005 (house scope on every query; repository tests must prove it) and ADR 0007 (case-insensitive emails; members seeded from configuration).
- ARCHITECTURE.md's dependency rules: Core has no EF Core or ASP.NET Core; Web reaches Adapters only from `Program`; the Adapters project exposes extension methods to register and migrate storage.
- Today `src/HouseTodoList.Web/Program.cs` only registers health checks at `/healthz` (`Program.HealthPath`), which the deploy calls, so it must keep working. In particular, a startup failure in scenario 7 must not affect non-Production runs of the unit tests that call `Program.BuildApp`; use fakes for the repositories as the architecture says.
- #35 must be merged first. The repo currently has no `DbContext`, `Houses` table or EF Core package; build on whatever #35 adds. Delete the placeholder types and tests in Core and Adapters when real code lands there (see ARCHITECTURE.md).
- Integration tests use a real SQLite file in a temporary folder, not Testcontainers.
- Guardrail change for the owner, not in the size estimate: `deploy/compose.yaml` needs the production members passed to the app container, for example `Members__0__Email`, `Members__0__Role`, `Members__1__Email`, `Members__1__Role` under `environment`, with values from the host's environment file. Without them, production will refuse to start under scenario 7. The PR description should list this.
- No new package should be needed; if one is, stop and ask.
