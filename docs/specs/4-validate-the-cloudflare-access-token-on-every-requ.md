## Summary

Every request to the app, except the anonymous `/healthz` liveness check, must carry a valid Cloudflare Access token in `Cf-Access-Jwt-Assertion`, or it gets a 401. This is the first of three slices of the sign-in work: it proves who is calling, and #102 (membership check in Core) and #103 (member gate and home page) build on it. There are no pages yet, so a valid token gets a 404 on any path but `/healthz`.

## Acceptance criteria

### 1. A valid token gets past authentication

- **Given** a token signed with the key the configured keys URL publishes, with the configured issuer and audience, not expired, and with an `email` claim
- **When** it is sent in `Cf-Access-Jwt-Assertion` to a path that doesn't exist, such as `/nope`
- **Then** the response is 404, not 401.

### 2. No token is refused

- **Given** a request with no `Cf-Access-Jwt-Assertion` header
- **When** it is sent to any path other than `/healthz`, such as `/` or `/nope`
- **Then** the response is 401 and the body contains no job data and no member emails.

### 3. A bad token is refused

- **Given** a token that fails one check: signed with a different key, wrong issuer, wrong audience, expired, lacking an `email` claim (as a service token does), not valid yet (`nbf` in the future), lacking `nbf`, or lacking `exp`
- **When** it is sent in `Cf-Access-Jwt-Assertion` to any path other than `/healthz`
- **Then** each case gets 401. Each is its own theory case, with its token built inside the test, so a failure names the case.

### 4. The plain email header and the cookie are ignored

- **Given** a request with `Cf-Access-Authenticated-User-Email: owner1@example.com` or a `CF_Authorization` cookie holding an otherwise valid token, and no valid `Cf-Access-Jwt-Assertion` header
- **When** it is sent to any path other than `/healthz`
- **Then** the response is 401.

### 5. A token in the Authorization header is ignored

- **Given** an otherwise valid token sent in `Authorization: Bearer <token>`, and no `Cf-Access-Jwt-Assertion` header
- **When** it is sent to any path other than `/healthz`
- **Then** the response is 401.

### 6. Only the health check is exempt

- **Given** a request with no token
- **When** it is sent to `/healthz`
- **Then** the response is 200 with the body `Healthy`.
- **And when** it is sent to `/healthz/anything`, to a path that doesn't exist, or as a POST to `/nope`, **then** each gets 401.

### 7. The health check does not need a valid token either

- **Given** a request to `/healthz` carrying an expired or wrongly signed token
- **When** it is sent
- **Then** the response is 200, because the deploy's health check must never depend on authentication.

### 8. Configuration drives validation

- **Given** the issuer, keys URL and audience are set in configuration
- **When** the app starts with different values
- **Then** tokens are accepted only for the configured values.

### 9. Missing configuration stops the app starting

- **Given** one of the issuer, keys URL or audience is not configured, or is present but empty (such as `--Authentication:Issuer=`), in any environment
- **When** the app is built
- **Then** it throws an `InvalidOperationException` that names the missing configuration key, and no setting turns authentication off.

### 10. Unit tests use a stub issuer from a separate test library

- **Given** a new class library, `tests/HouseTodoList.TestIssuer`, referenced by `HouseTodoList.UnitTests`, which holds only a test key, the key set it publishes as a JSON Web Key Set, and the signing of tokens for any email
- **When** the unit tests point the configuration at it
- **Then** requests with its tokens are validated by the same code path as production, including the fetching of the keys from the configured keys URL, and `TestIssuer` is referenced by no project under `src/` and is not in the production image.

## Out of scope

- The membership check (#102) and the 403 for non-members, the home page, sign-out link and phone layout (#103). Until #103, any Google account with a valid token gets a 404, not data; Access lets any Google account through on purpose.
- Jobs, and any other page or endpoint.
- Any app-issued cookie or session, and any sign-in screen.
- A stub issuer for local runs of the app (#54), and the black-box suite (#55); both will reuse `TestIssuer`. This ticket's stub serves the unit tests only.
- Configuring Cloudflare Access, the Google OAuth client or the Access policy, and how the deploy's health check is allowed through Access.
- Any change to what `/healthz` returns, and any other anonymous endpoint.
- Editing `ARCHITECTURE.md` or the architecture tests (the owner does both).

## Assumptions

1. #35 and #36 are built on main, and `Program.BuildApp` already seeds members and maps `/healthz` with `MapHealthChecks`. *(Confirmed by the owner, and checked against the code on 7 December.)*
2. Sign-in is ADR 0007 (Cloudflare Access plus JwtBearer), not Google sign-in in the app. *(Confirmed: ADR 0007 supersedes ADR 0004.)*
3. A missing or invalid token gives a plain 401, with no redirect or challenge page, because Access handles sign-in in front of the app. *(Confirmed by the owner.)*
4. Authentication is required by a fallback authorization policy (an authenticated user), so any endpoint added later is protected by default, and `/healthz` opts out explicitly with `AllowAnonymous`. Unmatched paths need no special handling: with the fallback policy, they get 401 without a token and 404 with one. *(Confirmed by the owner.)*
5. `TestIssuer` and the key fetching use only packages already in `Directory.Packages.props`: the JwtBearer package brings `Microsoft.IdentityModel.Tokens` (including `JsonWebKeySet`) and the JWT handler. *(Unconfirmed: the implementer should confirm the signing and key-publishing code needs nothing else; if it does, stop and ask.)*
6. Access's keys URL serves a bare JSON Web Key Set, not an OpenID Connect discovery document, so the app fetches and caches the keys itself, refreshed on a schedule and when a token's key id is unknown, through an `HttpClient` the tests can point at `TestIssuer`. *(Confirmed by the owner in the issue notes.)*
7. The three settings are `Authentication:Issuer`, `Authentication:KeysUrl` and `Authentication:Audience`, required (present and non-empty) in every environment, so the existing `ProgramTests` that build the app need to supply them. Values for production are not put in `appsettings.Production.json` or the repo's deploy files by this ticket. *(Unconfirmed: the key names are my choice; failing at startup follows ADR 0007's "no setting turns it off".)*
8. The token's `email` claim is required but not used for anything yet; #102 reads it. *(Unconfirmed: follows from the split.)*
9. The owner applied `size-approved` on 8 December for one PR of up to 400 changed lines, and has said that if the count passes 400 the implementer stops as `too-big` and the owner decides on `size-override`. *(Confirmed by the owner.)*
10. `context.Principal` can't be null once the token is validated, so `RequireEmail` doesn't test for it. *(Confirmed by the owner, 8 December.)*

## Open questions

None.

## Size

About 435 changed lines, over the 400 the owner approved for this issue, so the round's outcome was `split`. The owner chose one PR with `size-override` instead, so the tests ship with the logic, and the round's changes were finished by hand on the branch. The implementer's branch stood at 400 before this round. This round adds about 40 (the bad-token theory with one case per token, built inside the test, and the new `nbf`, `exp` and empty-setting cases) and removes about 5 (the `?.` and the `HealthPath` check). The owner has said not to compact tests to fit. I couldn't measure the branch myself.

- Production code, about 125 (logic and wiring): JwtBearer setup, the header source, key fetching and configuration checks, the `BuildApp` hook for the keys `HttpClient`, the fallback policy and `/healthz` exemption, less the deleted `WebPlaceholder`.
- Tests, about 200: all 10 scenarios, with the eight bad-token cases in one theory and the three ignored-source cases in another, plus the changes to the existing `ProgramTests`.
- Test infrastructure, about 80: `TestIssuer` with its project file and signing helper, and the test app host (`AccessApp`).
- Configuration and docs, about 30.
- Not counted: `packages.lock.json` for the new project.

## Notes for the implementer

- Round 9 instructions from the owner (8 December, from the review of #104):
  1. Make `ATokenThatFailsAnyCheckIsRefused` a theory with one case per bad token, each token built inside the test. Don't loop over cases inside a fact. Keep the ignored-source cases (plain email header, `CF_Authorization` cookie, `Authorization: Bearer`) in their own theory.
  2. Cover the untested branches. In `IsCurrent`: a token not valid yet (`nbf` in the future), a token with no `nbf`, and a token with no `exp` (the doc comment says it is refused). In `Required`: a setting present but empty, added to the missing-setting theory. Drop the `?.` on `context.Principal` in `RequireEmail` rather than test it. The harness can't show coverage, so check other branches by reading the code.
  3. Remove the `Program.HealthPath` check from `ReadAccessHeader` if `TheHealthCheckAnswersEvenWithABadToken` still passes without it: `AllowAnonymous` on the health endpoint should be enough, and `AccessAuthentication` then doesn't depend on `Program`.
  4. Don't compact tests to fit. If the change is past 400 changed lines, stop as `too-big`.
- Follow [ADR 0007](docs/adr/0007-cloudflare-access-identity-with-a-member-allowlist.md) closely: the token is read from `Cf-Access-Jwt-Assertion`, not `Authorization`, and `email` is required. Validate signature, issuer, audience and expiry. The JwtBearer package is already approved in `Directory.Packages.props` and referenced by `HouseTodoList.Web.csproj`; no human-owned file needs changing for it.
- This is the first slice of the sixth-round spec, whose scenarios 5, 6, 7, 9, 10, 12 and 13 map here as 2, 3, 4, 8, 10, 6 and 6. Scenarios 1 to 4, 8 and 11 belong to #102 and #103.
- `Program.BuildApp` (`src/HouseTodoList.Web/Program.cs`) adds health checks and storage, seeds, and maps `/healthz` with `Program.HealthPath`. Register everything there. `Program` is `internal`, with `InternalsVisibleTo` for the unit tests. `BuildApp(string[] args)` gives tests no way to swap the key-fetching `HttpClient`; add the smallest hook that does, and keep production on the same code path. Core must not see `HttpClient` or any token type.
- The existing `ProgramTests` build the app with `Program.BuildApp`, a temporary SQLite file (`--Storage:DatabasePath=...`) and `--Members:0:Email=...` arguments, then call it over a loopback address. Do the same here, with no replaced repositories, and no replaced authentication handler (CLAUDE.md). Keep the test that `/healthz` answers 200 with no token, so it fails if it starts to require one.
- Test names are PascalCase sentences, with blank lines between arrange, act and assert and no comments marking them. Inject `TimeProvider` where the app needs the time, and sign test tokens relative to a time the test controls rather than reading the clock.
- `TestIssuer`: create `tests/HouseTodoList.TestIssuer/HouseTodoList.TestIssuer.csproj` (a class library, `IsPackable` false, central package versions) with its generated `packages.lock.json`, add it to the `/tests/` folder in `HouseTodoList.slnx`, and add a project reference from `HouseTodoList.UnitTests`. It holds only the test key, the key set and token signing. Never reference it from `src/`. The `.dockerignore` and Dockerfile already keep `tests/` out of the image.
- `WebPlaceholder` and `PlaceholderTests` are still in the repo; delete them with this ticket's first real Web code.
- Don't add a "skip authentication" switch, and don't read the plain email header or the cookie anywhere.
- Follow-ups for the owner, to list in the PR description and not to edit: the `ARCHITECTURE.md` table row and the architecture-test rule for `TestIssuer`; and `deploy/compose.yaml` (human-owned) needs `Authentication__Issuer`, `Authentication__KeysUrl` and `Authentication__Audience` set before this deploys, or the app will refuse to start. Neither is in the size estimate.
- Dependency rules in ARCHITECTURE.md: Core has no token libraries; Web must not reference EF Core; Adapters only from `Program`. ADR 0005 isn't touched yet, as nothing here reads house data.
