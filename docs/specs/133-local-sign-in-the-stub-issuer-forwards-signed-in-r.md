## Summary

A developer signed in at the local stub issuer has every request that isn't one of the stub's own paths forwarded to the app, carrying a freshly signed `Cf-Access-Jwt-Assertion` token for the chosen email. If the app isn't running, the developer gets the forwarder's 502. This is the first slice of the proxy half of #55, so that local sign-in works without a real Cloudflare Access in front of the app; the signed-out picker for every path is #136.

## Acceptance criteria

### 1. A signed-in request is forwarded with a token for the chosen email

- **Given** the stub is signed in as `owner1@example.com` through the `stub-email` cookie, and a fake app at `AppUrl` records what it receives
- **When** the developer requests `GET /lists?x=1`, and separately `GET /favicon.ico`
- **Then** the app receives each request with its path and query unchanged and one `Cf-Access-Jwt-Assertion` header, the token validates against the key set the stub publishes, with the stub's issuer and audience, and an `email` claim of `owner1@example.com`, and the app sees the same `Host` header the developer sent (the stub's own address, not the app's)

### 2. The root path is forwarded too

- **Given** the stub is signed in
- **When** the developer requests `GET /`
- **Then** the app receives `GET /`, and the stub's own "Signed in as" page is gone

### 3. Each forwarded request gets its own token that lasts 5 minutes

- **Given** the stub is signed in and its clock is settable, starting at a known time
- **When** one request is forwarded, the clock is advanced (by 1 minute, say), and a second request is forwarded
- **Then** the two tokens differ, and each token's `nbf` is the clock's time at its own request and its `exp` is 5 minutes later (`TokenSigner.Lifetime`). There is no `iat` claim, so the test checks `nbf` and `exp`, not an issue time

### 4. The stub's own paths are kept

- **Given** the stub is signed in
- **When** the developer requests `GET /switch`, `GET /cdn-cgi/access/certs` or `POST /sign-in`
- **Then** the stub answers them itself (the picker, the key set, the sign-in) and the app receives nothing

### 5. The method, body and other headers are forwarded

- **Given** the stub is signed in
- **When** the developer sends `POST /lists` with a form body and a custom header `X-Test: 1`
- **Then** the app receives a POST with the same body and the same header

### 6. The stub's cookie is stripped, other cookies kept

- **Given** the stub is signed in and the request carries `stub-email=owner1%40example.com; theme=dark`
- **When** it is forwarded
- **Then** the app receives `theme=dark` and no `stub-email` cookie, and when `stub-email` is the only cookie the app receives no `Cookie` header

### 7. An incoming token is overwritten, never passed on

- **Given** the stub is signed in as `owner1@example.com`
- **When** the request already carries `Cf-Access-Jwt-Assertion: forged`, or two such headers
- **Then** the app receives exactly one such header, the stub's signed token for `owner1@example.com`

### 8. The app's response comes back unchanged

- **Given** the stub is signed in and the app answers `302` with `Location: /elsewhere`, a `Set-Cookie` and a body
- **When** the request is forwarded
- **Then** the developer gets the same status, `Location`, `Set-Cookie` and body, and the stub doesn't follow the redirect

### 9. The app isn't running

- **Given** the stub is signed in and nothing listens at `AppUrl`
- **When** the developer requests `GET /`
- **Then** the stub answers with the forwarder's `502`, and the response shows no token

### 10. The app's address is a setting

- **Given** the stub is started with no `AppUrl` setting
- **When** a signed-in request is forwarded
- **Then** it goes to `http://127.0.0.1:5200`; with `AppUrl` set to another address, it goes there

### 11. Signed out, nothing is forwarded and today's behaviour stays

- **Given** there is no `stub-email` cookie, or its value isn't a valid email
- **When** the developer requests `GET /` or `GET /switch`, or any other path such as `GET /lists` or `GET /token`
- **Then** `/` and `/switch` still answer `200` with the picker, every other path still answers `404`, and the app receives nothing; the existing tests that pin these signed-out results stay unchanged

### 12. Switching the email takes effect on the next forwarded request

- **Given** the stub is signed in as `owner1@example.com` and a fake app at `AppUrl` records what it receives
- **When** the developer posts `helper@example.com` to `/sign-in`, then requests `GET /lists` carrying the `stub-email` cookie that the sign-in response set
- **Then** the sign-in answers `303` with `Location: /` and `stub-email=helper%40example.com`, and the app receives a token whose `email` claim is `helper@example.com`, validated against the stub's key set. One test proves all of this; checking the `Set-Cookie` value alone isn't enough

### 13. Signed out, `/` answers other methods with 405 and other paths with 404

- **Given** there is no `stub-email` cookie
- **When** the developer sends `POST /`, `PUT /` or `POST /lists`
- **Then** `POST /` and `PUT /` answer `405` as they do today, `POST /lists` answers `404`, and in every case the app receives nothing. One theory takes the method, the path and the expected status, with exactly these three cases. The `GET` cases in `NothingIsForwardedWhenNobodyIsSignedIn` stay as they are

## Out of scope

- Signed out, the picker for every path whatever the method (#136 replaces today's signed-out 404s).
- `appsettings.Development.json`, launch profiles, HTTPS for the stub, the README, and the end-to-end tests against the real app (#134).
- Deep links after picking an email: the 303 from `/sign-in` still always lands on `/`.
- Following redirects, rewriting `Location`, a page of the stub's own for the 502, or any change to the app's response.
- Any setting that skips authentication (ADR 0007), and any reference to the stub from `src/`.

## Assumptions

1. The app's address is the stub setting `AppUrl`, defaulting to `http://127.0.0.1:5200`. *(Confirmed by the owner, in the issue.)*
2. Signed out, a request to any path other than the stub's own keeps today's result: `GET /` and `GET /switch` the picker, everything else 404. *(Confirmed by the owner.)*
3. The 502 comes from the forwarder as it is; the stub adds no page of its own. *(Confirmed by the owner.)*
4. The stub's own routes are matched by path and method as now (`GET /switch`, `GET` of the key set, `POST /sign-in`). Any other method on those paths, such as `POST /switch`, is forwarded when signed in. *(Confirmed by the owner.)*
5. Signed in, every method on `/` is forwarded, not only `GET`. Signed out, `/` behaves as today: `GET` the picker, any other method `405`. *(Confirmed by the owner.)*
6. The forwarded request keeps the developer's `Host` header, set explicitly, because YARP suppresses the incoming `Host` by default and would use the app's. This matches Cloudflare passing the visitor's host through, and means absolute URLs the app builds point back at the stub. *(Confirmed by the owner.)*
7. With the "Signed in as" page gone, a signed-in developer reaches the picker at `/switch`, which still shows the form. *(Confirmed by the owner.)*

## Open questions

None.

## Size

About 345 changed lines: production 75 (logic and wiring, including the explicit `Host`, removing the signed-in page at `/` and the signed-out `405` on `/`), tests 190 (about 160 new, about 30 removed or rewritten from the #127 and #128 tests; merging the two switch tests into one saves a little), test infrastructure 65 (the fake downstream host, the settable test clock replacing `FixedTimeProvider`, and `LocalIssuerHost` changes), configuration and docs 15. `packages.lock.json` is not counted.

This is over 250 but under 400, and the owner has approved one PR of up to 400 lines for this issue. The first implementation came to 320 lines, so keep the added tests compact, with theories.

## Notes for the implementer

- Write and edit every file with the Edit or Write tool, never with Bash: no heredocs, `sed -i`, `tee` or `echo >` redirects. That covers source files, test files and project files alike, `LocalIssuerHost.cs` and `FakeApp.cs` included. The guardrail hook reads command words such as `env` inside heredoc bodies on purpose and stays as it is. If a run resumes from `.factory/progress.md`, carry on from there.
- Order and dependencies: #136 and #134 depend on this issue. It depends on #127 and #128, both merged.
- Source for names: `tests/HouseTodoList.StubIssuer` (`LocalIssuerApp.BuildApp`, `TokenSigner`, `EmailCookie`, `SignInPages`), and tests in `tests/HouseTodoList.UnitTests` (`LocalIssuerHost`, `LocalIssuerTests`, `LocalIssuerSignInTests`).
- `SignInPages` maps `GET /` today, showing the "Signed in as" page or the form. Signed in, `/` must now be forwarded for every method; signed out, `GET /` must still show the picker and any other method on `/` must still answer `405` (criteria 11 and 13). A catch-all `{**path}` also matches `/` and every method, so make sure signed-out `POST /` reaches a `405` and not the catch-all's `404`, while signed-out `POST /lists` still gets the `404`.
- Route the forwarding with a catch-all `{**path}` behind the stub's own routes, not `MapFallback`, whose default `{*path:nonfile}` pattern would give paths with a file extension such as `/favicon.ico` the stub's 404. Signed out, the catch-all must still answer 404 (and `/` the picker).
- Set the forwarded `Host` explicitly to the developer's, in the request transform: YARP's default is to suppress it and use the destination's host.
- Criterion 3: replace `LocalIssuerHost`'s `FixedTimeProvider` with a small hand-written settable `TimeProvider` (no new package) that the test advances between requests. `StubIssuer.CreateToken` emits no `jti` and no `iat` and RS256 is deterministic, so with a fixed clock a token minted once and cached would pass; assert `nbf` and `exp` follow the clock at each request.
- Tests to update or remove: `EveryOtherPathIsNotFoundAndGivesNoToken` (`/token` stays 404 signed out, so keep it as signed out and check `/switch/extra` and the key-set sub-path still give no token), `ThePageNamesTheSignedInEmailAndLinksToSwitch` and `TheEmailIsShownHtmlEncoded` (remove: the page is gone), `TheSignInPagesAndRedirectCarryNoToken` (drop the signed-in `/` response, or point it at a stub-owned page). Tests that pin signed-out results (`TheSignInFormShowsWhenNobodyIsSignedInAndOnSwitch`, `ABadCookieCountsAsSignedOut`) stay unchanged.
- Criterion 12 is one test. `SwitchingReplacesTheChosenEmail` is rewritten to post the switch, check the `303`, `Location: /` and `stub-email=helper%40example.com`, then send a request with the returned cookie through to a `FakeApp` and check the forwarded token's `email` claim is `helper@example.com`, validated with `LocalIssuerHost.ValidateAsync`. It replaces both `SwitchingReplacesTheChosenEmail` and `SwitchingTheEmailChangesTheTokenOfTheNextForwardedRequest`: delete the latter, and don't reduce the first to the `Set-Cookie` check.
- Criterion 13 is one theory taking the method, the path and the expected status, with the cases `POST /` (405), `PUT /` (405) and `POST /lists` (404), each asserting the `FakeApp` received nothing. The `/lists` case of `NothingIsForwardedWhenNobodyIsSignedIn` sends `GET`, so it doesn't count for the `POST /lists` case; leave those `GET` cases as they are.
- `tests/HouseTodoList.UnitTests/LocalIssuerHost.cs` must have a single blank line after `GetAsync(string path)`, as on main. If your change leaves two, make it one.
- `Yarp.ReverseProxy` 2.3.0 is approved for the stub project only and its `PackageVersion` is already in `Directory.Packages.props` (#135). Use `IHttpForwarder` with one request transform. Reference the package in `HouseTodoList.StubIssuer.csproj`. Expect both `packages.lock.json` files to change, the stub's and `HouseTodoList.UnitTests`' through its project reference, and commit both.
- Mint one token per forwarded request through `TokenSigner`, and read the email through `EmailCookie.Read`. Take the clock from `TimeProvider`, as `BuildApp` already does. Don't follow redirects.
- Tests use a fake downstream host that records what it receives. Check tokens against the stub's own key set with `LocalIssuerHost.ValidateAsync`. For the default address in criterion 10, assert the resolved setting or an internal constant, as `TheStubListensOnLoopbackPort5100ByDefault` does for the stub's own URL, rather than listening on port 5200. For the 502, point `AppUrl` at a port nothing listens on. Use theories for criteria 4, 6, 7, 10 and 13.
- ADR 0007 (no skip-authentication setting); `ARCHITECTURE.md` (the stub is test code, never in the production image).
