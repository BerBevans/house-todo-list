## Summary

Signed out at the local stub issuer, a developer who requests any path, with any method, gets the sign-in picker with a `200`, and nothing reaches the app. Today only `GET /` and `GET /switch` do; other paths get a `404`, and other methods on `/` get a `405`. This finishes the signed-out half of #55, so a developer who opens a deep link such as `/lists` can pick an email straight away.

## Acceptance criteria

### 1. Signed out, every other path answers the picker

- **Given** there is no `stub-email` cookie, or its value isn't a valid email (such as `owner1`), and a fake app at `AppUrl` records what it receives
- **When** the developer sends `GET /lists`, `GET /token`, `GET /favicon.ico`, `GET /switch/extra` or `GET /cdn-cgi/access/certs/extra`
- **Then** each answers `200` with `text/html` holding the sign-in form, the body contains no token (no `eyJ`), and the app receives nothing

### 2. Signed out, the method doesn't matter

- **Given** there is no `stub-email` cookie and a fake app records what it receives
- **When** the developer sends `POST /`, `PUT /`, `DELETE /lists` or `POST /lists` with a form body, and `POST /switch`
- **Then** each answers `200` with the same sign-in form, and the app receives nothing. One theory takes the method and the path

### 3. Signed out, `/` and `/switch` still show the picker

- **Given** there is no `stub-email` cookie, or a bad one
- **When** the developer requests `GET /` or `GET /switch`
- **Then** both answer `200` with the form, as today

### 4. The stub's own routes are unchanged

- **Given** the developer is signed out
- **When** they request `GET /cdn-cgi/access/certs`, or `POST /sign-in` with a valid email, a bad email, or a body that isn't a form
- **Then** the stub answers as it does today: the key set, a `303` to `/` setting `stub-email`, a `400` with the form and an error, and a `400`. The picker's catch-all doesn't take these over

### 5. Signed in, forwarding is unchanged

- **Given** the stub is signed in as `owner1@example.com`
- **When** the developer requests `GET /`, `GET /lists?x=1` or `POST /lists`, or `GET /switch`
- **Then** the first three are forwarded to the app with a signed token as before, and `GET /switch` still answers the picker itself, with nothing forwarded

### 6. One place decides "signed in, forward"

- **Given** the stub's code after this change
- **When** a reader looks for where a request is forwarded to the app
- **Then** there is one place that reads the cookie and chooses between forwarding and the picker (the catch-all), and `SignInPages` no longer maps `GET /` or takes the forwarder. All the criteria above and the existing forwarding tests still pass

## Out of scope

- The `502` when the app isn't running, and anything in #134 (settings files, launch profiles, README, HTTPS, end-to-end tests).
- Deep links after choosing an email: the `303` from `/sign-in` still always goes to `/`.
- Any change to the picker's content, to `TokenSigner`, to `EmailCookie` or to what `AppForwarder` sends the app.
- Any setting that skips authentication (ADR 0007), and any reference to the stub from `src/`.

## Assumptions

1. Signed out means no `stub-email` cookie or one that isn't a valid email (`EmailCookie.Read` returns null). *(Confirmed by the owner, in the issue and #133.)*
2. The stub's own routes are matched by path and method as now: `GET /switch`, `GET` of the key set, `POST /sign-in`. Any other method on those paths, such as `POST /switch` or `GET /sign-in`, goes to the catch-all: the picker when signed out, forwarded when signed in. *(Unconfirmed: this follows #133's assumption 4 and needs no extra routes.)*
3. The picker answers `200` for every method, including `HEAD` and `OPTIONS`, and doesn't read the request body. *(Unconfirmed: the simplest reading of "whatever the method".)*
4. The picker is the same page as today's, with no error text. *(Unconfirmed: nothing in the issue asks for another.)*

## Open questions

None.

## Size

About 85 changed lines: production 20 (the catch-all returns the picker when signed out, `GET /` and the forwarder dropped from `SignInPages`, the picker made shareable), tests 60 (the 405/404 theory and `NothingIsForwardedWhenNobodyIsSignedIn` rewritten to expect `200`, `EveryOtherPathIsNotFoundAndGivesNoToken` rewritten, one new signed-out theory over paths and methods), test infrastructure 0, configuration and docs 5.

## Notes for the implementer

- Source for names: `tests/HouseTodoList.StubIssuer` (`LocalIssuerApp.BuildApp`, `SignInPages`, `AppForwarder`, `EmailCookie`) and `tests/HouseTodoList.UnitTests` (`LocalIssuerForwardingTests`, `LocalIssuerTests`, `LocalIssuerSignInTests`, `LocalIssuerHost`, `FakeApp`).
- Today `SignInPages.Map` forwards `GET /` itself, and the catch-all in `LocalIssuerApp` forwards everything else and returns `405` for `/` and `404` otherwise. Remove the `GET /` mapping and its forwarder parameter, so the `/{**path}` catch-all, which also matches `/`, is the only code that calls `AppForwarder`. Signed out, it returns the picker page (`SignInPages.Page(Form(null))`, made `internal` or wrapped in an internal method). Keep the catch-all behind the stub's own routes and not `MapFallback`, so `/favicon.ico` gets the picker too.
- Tests to change: `SignedOutTheRootAnswersOtherMethodsWithMethodNotAllowedAndOtherPathsWithNotFound` (now expects `200` and the form; rename it to say so), `NothingIsForwardedWhenNobodyIsSignedIn` (every path expects `200`, so drop its `picker` branch), `EveryOtherPathIsNotFoundAndGivesNoTokenWhenNobodyIsSignedIn` (now `200`, form, no token; rename it). Tests that pin signed-in forwarding, `/switch` and `POST /sign-in` stay as they are. Name tests as sentences, with no underscores and no arrange/act/assert comments.
- Update the `<summary>` comment on `SignInPages` and `LocalIssuerApp` if they stop being true.
- Write and edit every file with the Edit or Write tool, never with Bash redirects or heredocs.
- ADR 0007 (no skip-authentication setting); `ARCHITECTURE.md` (the stub is test code, never in the production image). Earlier specs: `docs/specs/133-local-sign-in-the-stub-issuer-forwards-signed-in-r.md` (criteria 11 and 13 are replaced by this issue) and `docs/specs/128-local-stub-issuer-choose-an-email-and-sign-in.md`.
