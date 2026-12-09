## Summary

A signed-in house member sees the home page, with their email and a sign-out link. Anyone else with a valid Access token gets a 403 holding page that shows their email, says they haven't been invited to a house yet, and offers sign-out, but shows nothing about the house. This is the third of three slices of #4's sign-in: Access lets any Google account through on purpose, so this gate is the only thing between a stranger and the house's data.

## Acceptance criteria

### 1. A member gets the home page

- **Given** a house whose members are `owner1@example.com` (Owner) and `helper@example.com` (Helper), and a valid token for each of the cases below
- **When** the member requests `/` with the token in `Cf-Access-Jwt-Assertion`
- **Then** the response is 200 and the page shows the email the token carries and a link to `/cdn-cgi/access/logout`.
- Cases, as one theory: the token email is `owner1@example.com`; the token email is `  Owner1@Example.COM ` (case and padding don't matter); the token email is `helper@example.com` (the Helper role gets in as well as the Owner).

### 2. A non-member gets a holding page and a 403

- **Given** the same house and a valid token for `stranger@example.com`
- **When** they request `/`
- **Then** the response is 403, and the page shows `stranger@example.com`, says they haven't been invited to a house yet, and has a link to `/cdn-cgi/access/logout`.
- **And** the body contains none of the member emails (`owner1@example.com`, `helper@example.com`) and no job data.

### 3. A non-member is refused everywhere before any handler runs

- **Given** a valid token for `stranger@example.com`, and a test-only POST endpoint that counts how often it runs
- **When** they send a GET to `/nope`, and a POST to that endpoint
- **Then** each gets 403 with the holding page, and the endpoint's handler has run zero times.

### 4. A member's writes get through the gate

- **Given** the same test-only POST endpoint and a valid token for `owner1@example.com`
- **When** they POST to it
- **Then** the handler runs once and the response is its own, so the gate refuses non-members rather than all writes.

### 5. No token, and the health check, are as before

- **Given** a request with no `Cf-Access-Jwt-Assertion` header
- **When** it is sent to `/`
- **Then** the response is 401, and the body has no email, house or job data.
- **And when** it is sent to `/healthz`, **then** it is 200 `Healthy`, with no membership lookup.

### 6. Both pages work on a phone

- **Given** the home page (as a member) and the holding page (as a non-member)
- **When** each is rendered
- **Then** each has `<meta name="viewport" content="width=device-width, initial-scale=1">`, sizes its text in `rem`, and its sign-out link has a tap target of at least 44px (`min-height: 44px`), with the styles inline in the shared layout.

### 7. The holding page's own route is open to a non-member, and shows the same page

- **Given** a valid token for `stranger@example.com`
- **When** they request the holding page's own route, `/not-invited`, directly
- **Then** the response is 403 with the same holding page as scenario 2: their email, "haven't been invited to a house yet", the sign-out link, and none of the member emails or job data.
- **And** it is the only route the gate lets a non-member reach. Every other path is refused as in scenario 3.

### 8. A member's unknown path is still a 404

- **Given** a valid token for `owner1@example.com`
- **When** they request `/nope`
- **Then** the response is 404, and the body is not the holding page: it doesn't say they haven't been invited and has no 403.
- **And** the holding page is shown only when the gate refuses a non-member, never in reply to a status code such as 404 that a member's request gets (so no `UseStatusCodePagesWithReExecute` on every status).

### 9. The exemption is exact, never a prefix

- **Given** valid tokens for `stranger@example.com` and for `owner1@example.com`, and a test host with a test-only endpoint mapped at `/not-invited-x` and another at `/not-invited/anything`, each counting how often it runs
- **When** the non-member requests `/not-invited-x` and `/not-invited/anything`
- **Then** each is gated like any other path: 403 with the holding page, and neither handler has run.
- **And when** the member requests the same two paths, **then** each handler runs once and the response is its own, showing the gate has no prefix exemption.
- **And when** the non-member requests `/NOT-INVITED`, **then** the response is the 403 holding page, as the exemption is case-insensitive.

## Out of scope

- Jobs and any job data, house names, member lists, the invite page (#14), and different rights for different roles.
- Static files, a stylesheet file or any script: the page styles are inline, so nothing is served ahead of authentication.
- Any app-issued cookie or session, and verifying the sign-out link against a real Access. It only has to point at `/cdn-cgi/access/logout`.
- A custom error page for unexpected failures, and the Playwright UI tests.
- The local-run stub issuer (#54) and the black-box suite (#55).
- The architecture tests, including the existing anonymous-endpoint rules in `EndpointRules` and the owner's planned test that requests every endpoint as a non-member. The owner maintains them.
- Editing guardrail files, `ARCHITECTURE.md` or the architecture tests.
- Any special handling of a member who requests `/not-invited`.

## Assumptions

1. #4 (token validation) and #102 (`HouseMembership` in Core) are on main, and `WebPlaceholder` and `PlaceholderTests` are already gone. *(Confirmed from the code.)*
2. The email shown is the `email` claim from the verified token, as Access sent it, not the stored normalised one; Razor's default encoding applies. *(Unconfirmed: it is what the person recognises as theirs.)*
3. The gate is middleware after `UseAuthorization`, so it covers every endpoint and unmatched path except those that allow anonymous access (`/healthz`) and the holding page's route, and it runs before any page handler or endpoint. Page filters would miss minimal-API endpoints. The holding page is rendered by re-executing the request to `/not-invited` from the gate itself (not from a status-code middleware, see scenario 8), as long as the status is 403 and the URL the browser sees stays as requested. *(Unconfirmed.)*
4. A member requesting an unmatched path still gets 404, and a non-member gets the 403 holding page, because the holding page says nothing about what exists. *(Unconfirmed.)*
5. A lookup that throws is unexpected: the request fails (ASP.NET Core's default 500) and never reaches the home page or a handler. It is not tested here. *(Unconfirmed: fail closed.)*
6. The holding page's exact wording is the implementer's, provided it contains "haven't been invited to a house yet". *(Unconfirmed.)*
7. The test-only endpoints (the POST probe and those at `/not-invited-x` and `/not-invited/anything`) are mapped by the test host onto the real app before it starts, and are not in production code. *(Unconfirmed.)*
8. *(Confirmed by the owner.)* The gate has one explicit, named exemption: the holding page's route, `/not-invited`, held as a constant in the gate. It is matched either against the request's resolved endpoint (the holding page's) or by an exact, case-insensitive comparison of the whole path with `/not-invited`, never a prefix, so `/not-invited/anything` and `/not-invited-x` are gated like any other path. It does not use `IAllowAnonymous`, and the page is not anonymous, so a request without a valid token still gets 401 there from the fallback policy, and `EndpointRules` still passes. The re-executed request passes through the gate by this exemption, so the gate never gates its own holding page.
9. The holding page itself sets the 403 status, so a direct request and a re-executed one give the same response. It does no membership lookup and shows only the token's email. A member who types `/not-invited` sees the same 403 page; that is harmless and not handled. *(Unconfirmed: avoids a second branch for a case no one meets.)*

## Open questions

None.

## Size

About 282 changed lines: production 112 (logic and wiring), tests 150, test infrastructure 20, configuration and docs 0.

- Production: the gate middleware with its named exemption and re-execution about 40, `Program.BuildApp` wiring (Razor Pages, `HouseMembership` registration, middleware, `MapRazorPages`) about 12, home page about 12, holding page about 14 (route and 403 status), shared layout with inline styles about 30, view imports and start about 4.
- Tests: the nine scenarios, with scenario 1 as one theory of three cases. Estimated at no less than the production code.
- Test infrastructure: the probe endpoints and their counters in `AccessApp`, and a helper for reading the body.
- The owner has approved one PR of up to 400 lines (`size-approved`).

## Notes for the implementer

- Read [ADR 0007](docs/adr/0007-cloudflare-access-identity-with-a-member-allowlist.md) and [ADR 0005](docs/adr/0005-house-scoped-data-model.md). Web holds no membership logic of its own: call `HouseMembership.FindMemberAsync` with the token's `email` claim (`src/HouseTodoList.Core/HouseMembership.cs`), which does the normalising and the house scoping. Register it in `Program.BuildApp` with a lifetime that fits the repositories it uses.
- `Program.BuildApp` (`src/HouseTodoList.Web/Program.cs`) already calls `UseAuthentication` and `UseAuthorization` and maps `/healthz` with `AllowAnonymous`. The fallback policy in `AccessAuthentication.cs` requires an authenticated user. Place the gate after `UseAuthorization`, skip it for endpoints with `IAllowAnonymous`, and keep the health check free of any lookup.
- The holding page is the one exemption (scenarios 7 and 9, assumption 8). The re-executed request goes back through the pipeline and the gate again, so the gate must let `/not-invited` through by that named route, never by `IAllowAnonymous`: `EndpointRules` fails the build on any anonymous page, and it must keep passing without a change to its list. Match the resolved endpoint or the exact path, never `StartsWith`. The page needs a signed-in user like any other, so the exemption is open only to someone with a valid token.
- Re-execute from the gate (for example `IHttpContext` path re-execution with `IStatusCodeReExecuteFeature` set up as `UseExceptionHandler` does, or a small helper in the gate), not through `UseStatusCodePagesWithReExecute`, which would turn a member's 404 into the 403 page (scenario 8). The 403 status comes from the holding page.
- `ApplicationName` is set to the Web assembly so Razor Pages finds its pages under a test host (see the comment in `BuildApp` and `EndpointRules.TheAppIsNamedAfterTheWebAssembly`). `EndpointRules` will now see the page endpoints, so don't use `AllowAnonymous` on any page. Don't add static files or `MapStaticAssets`.
- Tests follow `AccessApp` (`tests/HouseTodoList.UnitTests/AccessApp.cs`) and `StubIssuer`: real tokens from the stub issuer, the real `Program.BuildApp`, and members through `--Members:0:Email=...` and `--Members:0:Role=...` arguments. Never replace the authentication handler or skip authentication (CLAUDE.md). Add the probe endpoints through a hook in `AccessApp`, before `StartAsync`.
- Test names are PascalCase sentences, with blank lines between arrange, act and assert and no comments marking them.
- Phone rules are in `ARCHITECTURE.md` under Cross-cutting: mobile-first styles, `rem` text, 44px tap targets, a viewport tag on every page.
- The Razor pages go under `src/HouseTodoList.Web/Pages/`. No human-owned file needs changing.
