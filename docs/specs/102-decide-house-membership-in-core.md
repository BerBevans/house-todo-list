## Summary

Core can say whether a verified email belongs to a member of the house, and if so who. This is the second of three slices of #4's sign-in: nothing calls it until the member gate (#103) does, so no user-visible behaviour changes yet.

## Acceptance criteria

### 1. A member's email finds the member

- **Given** a house with a member `alex@example.com` whose role is Owner
- **When** the use case is asked about `alex@example.com`
- **Then** it returns that member, with their `HouseId` and role.

### 2. Case and padding don't matter

- **Given** the same house and member, stored with the normalised email `alex@example.com`
- **When** the use case is asked about `  Alex@Example.COM `
- **Then** it returns the same member, because the use case normalises the email with `Member.NormaliseEmail` before the lookup.

### 3. A stranger gets nothing

- **Given** a house whose only member is `alex@example.com`
- **When** the use case is asked about `stranger@example.com`
- **Then** it returns nothing (null), and does not throw.

### 4. A blank email gets nothing

- **Given** a house with members
- **When** the use case is asked about an empty string or whitespace
- **Then** it returns nothing, and does not throw.

### 5. Only the house's own members count

- **Given** a member stored under a different house id, and the house from `IHouseRepository.GetHouseAsync()` has none with that email
- **When** the use case is asked about that email
- **Then** it returns nothing, because the lookup is made with the house's id (ADR 0005).

### 6. A missing email is a programming error

- **Given** any house
- **When** the use case is called with a null email
- **Then** it throws `ArgumentNullException`.

## Out of scope

- Any caller: the member gate, the 403 for non-members and the home page are #103.
- Registering the use case in `Program.BuildApp`; #103 does that when it first needs it.
- Reading the token or its `email` claim, and anything touching `HttpClient` or token types.
- Changes to `IMemberRepository` (including its doc comment), `IHouseRepository`, the adapters or the database.
- Checking an email's shape. A malformed address simply matches no member.
- Roles beyond returning the member's own `Role`.

## Assumptions

1. The use case is a sealed class in Core, `HouseMembership`, taking `IHouseRepository` and `IMemberRepository` in its primary constructor, with `Task<Member?> FindMemberAsync(string email, CancellationToken cancellationToken = default)`. *(Unconfirmed: the name is my choice, matching `MemberSeeder`'s style.)*
2. The use case normalises the email with `Member.NormaliseEmail` before calling `FindByEmailAsync`, as `MemberSeeder` does. Membership is Core's rule, and the `IMemberRepository` port promises only "ignoring case", so Core can't rely on an adapter to trim. *(Confirmed by the owner. This replaces the earlier pass-through assumption.)*
3. A blank or whitespace email normalises to empty and finds no member, so it returns null without error. The use case may skip the lookup for it. *(Unconfirmed: a token with an empty `email` should read as "not a member", not crash the gate.)*
4. It returns the `Member` (not a bool) so #103 can use `HouseId` and `Role`. *(Confirmed by the owner.)*
5. It does not cache the house or the member; each call asks the repositories. *(Unconfirmed: one tiny SQLite file, and members seeded at startup can change on restart only.)*
6. The tests' fake member repository stores already-normalised emails and compares them exactly (ordinal), as the real adapter does. *(Confirmed by the owner.)*

## Open questions

None.

## Size

About 125 changed lines: production 22 (the class and its doc comments; no wiring), tests 60 (the six scenarios, with the case and blank-email scenarios as theories), test infrastructure 35 (hand-written fakes for the house and member repositories), configuration and docs 5.

## Notes for the implementer

- Follow [ADR 0005](docs/adr/0005-house-scoped-data-model.md) and [ADR 0007](docs/adr/0007-cloudflare-access-identity-with-a-member-allowlist.md); the membership decision lives in Core.
- Mirror `src/HouseTodoList.Core/MemberSeeder.cs` for style: sealed class, primary constructor, `ConfigureAwait(false)`, doc comments on public members. Core references nothing in the solution and sees no token types or `HttpClient`.
- Call `Member.NormaliseEmail(email)` first, so a null email throws `ArgumentNullException` (scenario 6) and a padded or mixed-case one matches (scenario 2). Pass the normalised value to `IMemberRepository.FindByEmailAsync(house.Id, normalised)`.
- Existing ports: `IHouseRepository.GetHouseAsync()` returns the one `House`; `IMemberRepository.FindByEmailAsync(houseId, email)` returns `Member?`. The SQLite adapter normalises again, which is harmless.
- Tests go in `tests/HouseTodoList.UnitTests`, with a hand-written fake beside the new tests. The nested private `FakeMemberRepository` in `MemberSeederTests.cs` compares ignoring case, so don't reuse it as is: the new fake must store normalised emails (tests add members with already-normalised emails) and compare with `StringComparison.Ordinal`, so scenario 2 fails if the use case doesn't normalise. Leave `MemberSeederTests` alone unless sharing a fake keeps the diff smaller without changing its behaviour.
- Test names are PascalCase sentences, with blank lines between arrange, act and assert and no comments marking them (CLAUDE.md). No assertion or mocking library.
- Don't add a project reference or package. No human-owned file needs changing.
- Delete nothing: the placeholder types in Core were already removed by #36.
