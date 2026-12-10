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
- **And** the response has no `Location` header, and the test's client has not followed a redirect: the request it sent is the one that got the 403.
- **And** the body contains none of the member emails (`owner1@example.com`, `helper@example.com`) and no job data.

### 3. A non-member is refused everywhere before any handler runs

- **Given** a valid token for `stranger@example.com`, and a test-only POST endpoint that counts how often it runs
- **When** they send a GET to `/nope`, and a POST to that endpoint
- **Then** each gets 403 with the holding page and no `Location` header, and the endpoint's handler has run zero times.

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

- **Given** the home page (requested as `owner1@example.com`) and the holding page (requested as `stranger@example.com`)
- **When** each is rendered
- **Then** the home page's status is 200 and the holding page's is 403.
- **And** each page shows its own text: the home page shows the member's email, and the holding page shows the stranger's email and "haven't been invited to a house yet".
- **And** each has `<meta name="viewport" content="width=device-width, initial-scale=1">`, and the styles are inline in the shared layout.
- **And** the base font size is set in `rem`: the layout's `body` rule has `font-size: 1rem`.
- **And** the sign-out link itself meets the tap target: the link carries a class (for example `sign-out`) and the stylesheet's rule for that class has `min-height: 44px`, so the 44px rule is tied to the link and not found elsewhere in the stylesheet.

### 7. The holding page's own route is open to a non-member, and shows the same page

- **Given** a valid token for `stranger@example.com`
- **When** they request the holding page's own route, `/not-invited`, directly
- **Then** the response is 403 with the same holding page as scenario 2: their email, "haven't been invited to a house yet", the sign-out link, and none of the member emails or job data, and no `Location` header.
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

### 10. The gate refuses a non-member by itself, not through a redirect

- **Given** the test client does not follow redirects automatically
- **When** a non-member requests `/` and any other gated path
- **Then** the response is 403 straight away, not a 3xx, so a gate that redirected to `/not-invited` would fail the tests instead of passing on the page's own 403.
- **And** the URL stays as requested (there is no `Location` header and no redirect to follow).

### 11. The holding-page branch adds no endpoints of its own

- **Given** the real app built by `Program.BuildApp`, with a test-only endpoint mapped on it before it starts, and a non-member's request to `/` that has been answered with the holding page
- **When** the test lists the endpoints of the `EndpointDataSource` that the app's services expose (the one resolved from DI, with no reflection)
- **Then** each Razor page's route (the home page and `/not-invited`) appears exactly once, the test-only endpoint appears exactly once, and no endpoint is listed twice.
- **And** the holding-page branch therefore adds no data source of its own, so a page added later is not copied into it.
- **And** this test must fail against a build whose branch calls `MapRazorPages()`; the implementer checks that once (assumption 15).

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
3. The gate is middleware after `UseAuthorization`, so it covers every endpoint and unmatched path except those that allow anonymous access (`/healthz`) and the holding page's route, and it runs before any page handler or endpoint. Page filters would miss minimal-API endpoints. The holding page is rendered by re-executing the request to `/not-invited` through a branch built for it that maps no endpoints of its own (assumption 10), called from the gate itself (not from a status-code middleware, see scenario 8), as long as the status is 403 and the URL the browser sees stays as requested. *(Unconfirmed.)*
4. A member requesting an unmatched path still gets 404, and a non-member gets the 403 holding page, because the holding page says nothing about what exists. *(Unconfirmed.)*
5. A lookup that throws is unexpected: the request fails (ASP.NET Core's default 500) and never reaches the home page or a handler. It is not tested here. *(Unconfirmed: fail closed.)*
6. The holding page's exact wording is the implementer's, provided it contains "haven't been invited to a house yet". *(Unconfirmed.)*
7. The test-only endpoints (the POST probe and those at `/not-invited-x` and `/not-invited/anything`) are mapped by the test host onto the real app before it starts, and are not in production code. *(Unconfirmed.)*
8. The gate has one explicit, named exemption for direct requests: the holding page's route, `/not-invited`, held as a constant in the gate. It is matched either against the request's resolved endpoint (the holding page's) or by an exact, case-insensitive comparison of the whole path with `/not-invited`, never a prefix, so `/not-invited/anything` and `/not-invited-x` are gated like any other path. It does not use `IAllowAnonymous`, and the page is not anonymous, so a request without a valid token still gets 401 there from the fallback policy, and `EndpointRules` still passes. The exemption is only for a direct request to `/not-invited`. The re-executed request does not go through the gate at all: it runs only the branch (assumption 10), which starts after the gate. *(Confirmed by the owner.)*
9. The holding page itself sets the 403 status, so a direct request and a re-executed one give the same response. It does no membership lookup and shows only the token's email. A member who types `/not-invited` sees the same 403 page; that is harmless and not handled. *(Unconfirmed: avoids a second branch for a case no one meets.)*
10. The gate re-executes through a pipeline branch built for the holding page, as `UseExceptionHandler` does, and holds no mutable or nullable pipeline reference. The branch contains exactly two things: `UseRouting` and `UseEndpoints` with an empty configuration. It maps no Razor pages and no endpoints of its own. Before routing, the new branch builder is given the app's global endpoint route builder (the `__GlobalEndpointRouteBuilder` entry in the builders' `Properties`, which `WebApplication` sets and which `UseExceptionHandler`'s `RerouteHelper` copies), so the branch matches the endpoints the app already mapped, here `/not-invited`. The branch starts after the gate, so the re-executed request never reaches the gate. This replaces the `PipelineStart` holder and `pipeline.Run!` in the first build, and the `MapRazorPages()` call on the branch in the second. The reasons: the holder depended on a capturing `app.Use` placed before `UseRouting`; and `MapRazorPages()` on the branch mapped every page a second time, in a pipeline with no authentication or authorization, where `EndpointRules` (which reads `app.DataSources`) never sees the copies and every page added later would get another. Rerouting was chosen over mapping only the holding page because `MapRazorPages` cannot map a single page, and a hand-written route for it would drift from the page. The entry is a framework string, not a public API, so scenarios 2, 7 and 11 are the safeguard: they fail (a 404, or pages listed twice) if a framework update stops it working. *(Confirmed by the owner: either approach was acceptable, with the spec saying which and why.)*
11. A re-executed POST is turned into a GET, because the holding page has no POST handler. *(Unconfirmed: carried over from the implementer's first build.)*
12. The page sets its 403 in the `.cshtml`, not a page model, because of analyser CA1515. *(Unconfirmed: carried over from the implementer's first build.)*
13. The tests' client turns off automatic redirects. The two existing authentication tests that now configure an owner to reach a 404 keep their assertions. *(Confirmed by the owner's review of #118.)*
14. The branch is built once, when the app's pipeline is built at start, and never lazily on the first refusal. The gate is registered in the `app.Use(next => ...)` shape that `UseExceptionHandler` uses (or builds the branch in its constructor through `UseMiddleware`; either runs when the pipeline is built), and it takes the finished branch as a plain `RequestDelegate`: no `Lazy`. The pipeline is built at start, after every `Map*` call, including the test host's probes. The branch can't be built where the gate is registered in `BuildApp`, because routing takes its list of endpoints when it is built, so a branch built there would miss any page or endpoint mapped later (every refused request would get a 404). The `Map*` calls are not moved above the gate to get around that, since it would bring back an ordering rule. A broken branch therefore stops the app at start, not as a 500 for the first stranger. *(Confirmed by the owner's review of #118.)*
15. The framework registers the DI `EndpointDataSource` as a composite over `RouteOptions.EndpointDataSources`, so scenario 11 needs only the DI source. *(Unconfirmed.)* The implementer checks this by adding `MapRazorPages()` to the branch temporarily: if the DI-only test then fails (pages listed twice), it stays DI-only with no reflection. If it passes, the DI source doesn't see the copies, and the test keeps reading `RouteOptions.EndpointDataSources` by reflection, with a comment saying why.

## Open questions

None.

## Size

About 330 changed lines: production 118 (logic and wiring), tests 185, test infrastructure 25, configuration and docs 0.

- Production: the gate middleware with its named exemption and re-execution about 48, `Program.BuildApp` wiring with the rerouted branch built at pipeline build about 14, home page about 12, holding page about 14, shared layout with inline styles and the `sign-out` class about 26, view imports and start about 4.
- Tests: the eleven scenarios, with scenario 1 as one theory of three cases, scenario 6 asserting status, text and the specific rules, and scenario 11 about 25 without the reflection helper. Estimated at no less than the production code.
- Test infrastructure: the probe endpoints and counters in `AccessApp`, a helper for reading the body, a helper listing the endpoint data source, and the client with redirects off.
- The owner has approved one PR of up to 400 lines (`size-approved`), and this estimate is within it.

## Notes for the implementer

- This round changes the open PR #118, not new code. Main has none of the gate yet; the branch has it. As last built, the gate takes a `Lazy<RequestDelegate>` and scenario 11 reads `RouteOptions.EndpointDataSources` by reflection. The changes now are: build the branch when the pipeline is built and pass the gate a plain `RequestDelegate` (assumption 14), and prefer the DI `EndpointDataSource` alone in scenario 11 (assumption 15). Keep everything else as built.
- Read [ADR 0007](docs/adr/0007-cloudflare-access-identity-with-a-member-allowlist.md) and [ADR 0005](docs/adr/0005-house-scoped-data-model.md). Web holds no membership logic of its own: call `HouseMembership.FindMemberAsync` with the token's `email` claim (`src/HouseTodoList.Core/HouseMembership.cs`), which does the normalising and the house scoping.
- The branch (assumptions 10 and 14): build it as `UseExceptionHandler` builds its own, from the app builder, and give it the app's global endpoint route builder before `UseRouting` (see `RerouteHelper` in ASP.NET Core), then `UseRouting` and an empty `UseEndpoints`. Build it inside `app.Use(next => ...)` or the gate's constructor, so it runs when the pipeline is built, and drop the `Lazy`. Never call `MapRazorPages()` or map anything on the branch, and don't move `Map*` calls above the gate. Re-execution must still set the 403 from the page and keep the request path as asked (no redirect). If routing in the branch doesn't see the app's endpoints (the re-executed request gets a 404), find out why rather than mapping pages on the branch again; if there is no way to do it, stop and report.
- Scenario 11: the test reads the app's DI `EndpointDataSource` after a non-member's request has run the branch, and counts each route once. Follow assumption 15 for whether reflection can go. It needs no change to `EndpointRules`, which the owner maintains.
- `Program.BuildApp` (`src/HouseTodoList.Web/Program.cs`) calls `UseAuthentication` and `UseAuthorization` and maps `/healthz` with `AllowAnonymous`. The fallback policy in `AccessAuthentication.cs` requires an authenticated user. The gate goes after `UseAuthorization`, skips endpoints with `IAllowAnonymous`, and keeps the health check free of any lookup.
- The exemption is by named route, never `IAllowAnonymous`: `EndpointRules` fails the build on any anonymous page and must keep passing without a change to its list. Match the resolved endpoint or the exact path, never `StartsWith`. It applies to direct requests only; the re-executed request runs the branch, which starts after the gate.
- Don't re-execute with `UseStatusCodePagesWithReExecute`, which would turn a member's 404 into the 403 page (scenario 8).
- `tests/HouseTodoList.UnitTests/AccessApp.cs`: the client has a handler with `AllowAutoRedirect = false`, held in a field and disposed. The non-member tests assert no `Location` header and a 403 on the request as sent. Keep this.
- Scenario 6: assert the status, text and rules as written, with the 44px rule on the class the sign-out link carries and `font-size: 1rem` on `body`. Keep this.
- `ApplicationName` is set to the Web assembly so Razor Pages finds its pages under a test host (see the comment in `BuildApp` and `EndpointRules.TheAppIsNamedAfterTheWebAssembly`). `EndpointRules` sees the page endpoints, so don't use `AllowAnonymous` on any page. Don't add static files or `MapStaticAssets`.
- Tests follow `AccessApp` and `StubIssuer`: real tokens from the stub issuer, the real `Program.BuildApp`, and members through `--Members:0:Email=...` and `--Members:0:Role=...` arguments. Never replace the authentication handler or skip authentication (CLAUDE.md). Probe endpoints are added through a hook in `AccessApp`, before `StartAsync`.
- Test names are PascalCase sentences, with blank lines between arrange, act and assert and no comments marking them.
- Phone rules are in `ARCHITECTURE.md` under Cross-cutting: mobile-first styles, `rem` text, 44px tap targets, a viewport tag on every page.
- No human-owned file needs changing.
