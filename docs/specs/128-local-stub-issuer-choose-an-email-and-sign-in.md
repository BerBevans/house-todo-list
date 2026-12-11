## Summary

A developer can open the local stub issuer's page, type an email and sign in as that person, then switch to another email later. The stub remembers the choice in its own cookie, and a small cookie reader gives #55's proxy the chosen email in-process. This is the second of three steps to local sign-in: #127 built the stub host, key and signing service, and #55 adds the proxy.

## Acceptance criteria

### 1. The sign-in page shows when nobody is signed in

- **Given** the stub is running and the request has no `stub-email` cookie
- **When** a client sends `GET /`
- **Then** the response is 200 HTML holding a form that posts to `/sign-in`, with one text input named `email` and a submit button.

### 2. Choosing an email signs in

- **Given** the stub is running
- **When** a client posts the form to `/sign-in` with `email=owner1@example.com`
- **Then** the response is a 303 redirect to `/`, and it sets the cookie `stub-email` to `owner1@example.com` (URL-encoded as the framework does) with HttpOnly, SameSite=Lax, no Secure flag and no expiry, so it lasts for the browser session.

### 3. The signed-in page names the email and links to `/switch`

- **Given** a request carries the cookie `stub-email=owner1@example.com`
- **When** a client sends `GET /`
- **Then** the response is 200 HTML saying "Signed in as owner1@example.com" with a link to `/switch`, and no sign-in form.

### 4. The email is trimmed but its case is kept

- **Given** the stub is running
- **When** a client posts `email=%20Owner1@Example.com%20` (leading and trailing spaces) to `/sign-in`
- **Then** the response is the same 303 redirect, and the cookie holds `Owner1@Example.com`.

### 5. An invalid email is refused

- **Given** the stub is running
- **When** a client posts to `/sign-in` an email of: empty, only spaces, `owner1`, `@example.com`, `owner1@`, `a@@example.com`, `a b@example.com` or `Owner <owner1@example.com>`, or posts a form with no `email` field
- **Then** each response is 400 HTML that shows the form again with a short message that the email isn't valid, and sets no cookie.

### 6. A posted request that isn't a form is refused

- **Given** the stub is running
- **When** a client posts to `/sign-in` with a body that isn't form data (for example JSON), or with a JSON body labelled `Content-Type: multipart/form-data` and no boundary
- **Then** each response is 400 and no cookie is set, not a 500.

### 7. `/switch` offers the form, signed in or not

- **Given** a request carries the cookie `stub-email=owner1@example.com`
- **When** a client sends `GET /switch`
- **Then** the response is 200 HTML with the same form as criterion 1; the same holds with no cookie.

### 8. Switching replaces the chosen email

- **Given** the cookie is `stub-email=owner1@example.com`
- **When** a client posts `email=helper@example.com` to `/sign-in`, and then sends `GET /` with the new cookie
- **Then** the new cookie holds `helper@example.com`, and the page says "Signed in as helper@example.com".

### 9. An email is shown safely

- **Given** a request carries a cookie whose value is `a&b@example.com`, which passes the email check (the parsed address equals the input)
- **When** a client sends `GET /`
- **Then** the page shows the email HTML-encoded (`a&amp;b@example.com`), never as markup.

### 10. The cookie reader gives the proxy the chosen email

- **Given** the cookie reader, a small internal class in the stub project, and an `HttpRequest` (or cookie header) for each case below
- **When** the reader is asked for the chosen email
- **Then** it returns `owner1@example.com` for a request with that cookie, `Owner1@Example.com` with its case kept, and null when there is no cookie, when the value is empty, and when the value fails the email check from criterion 5 (for example `owner1`). It never throws on a bad value.

### 11. A bad cookie counts as signed out

- **Given** a request carries the cookie `stub-email=owner1` (not a valid email)
- **When** a client sends `GET /`
- **Then** the response is the sign-in page from criterion 1.

### 12. Nothing else is served and no response carries a token

- **Given** the stub is running
- **When** a client sends `GET` to `/token`, `/cdn-cgi/access/certs/extra` and `/switch/extra`, and also `GET /cdn-cgi/access/certs`
- **Then** the first three are 404, the key set still answers 200 as before, and no response from the stub, including the sign-in redirect and pages, contains a token.

## Out of scope

- The proxy, the Development settings and the README (#55).
- Any HTTP endpoint that returns a token, or any use of `TokenSigner` by a page.
- An anti-forgery token on the form, a signed or encrypted cookie, a Secure flag, or a cookie lifetime (decided in #38 and #54).
- Sign-out, a list of known emails, or checking the email against house members.
- Styling beyond a plain, readable page; the stub is developer-only.
- Behaviour for other methods on these paths (for example `GET /sign-in`), other than keeping every other path a 404.
- Changes to `ARCHITECTURE.md`, `*.ArchitectureTests`, the Dockerfile, `.dockerignore` or anything under `src/`.

## Assumptions

1. The cookie is named `stub-email` and the form field `email`. *(Confirmed by the owner.)*
2. The form posts to `POST /sign-in`, which is the only path added beyond `/` and `/switch`. *(Confirmed by the owner.)*
3. A valid email passes `MailAddress.TryCreate`, the parsed address equals the trimmed input exactly (so a display name such as `Owner <a@b.com>` is refused), and it has no whitespace. *(Confirmed by the owner in #38 and #54: simple check, `MailAddress` or an equivalent.)*
4. The cookie is plain, holds only the email, and is not case-folded. *(Confirmed by the owner in #38 and #54.)*
5. The form needs no anti-forgery token, and `/` when signed in is a plain "Signed in as …" page. *(Confirmed by the owner in #38 and #54.)*
6. Pages are built as HTML strings in the minimal-API style `LocalIssuerApp` already uses, with every inserted value HTML-encoded, not Razor, which keeps the stub small and adds no package. *(Confirmed by the owner.)*
7. The cookie reader is an internal class `EmailCookie` in `HouseTodoList.LocalIssuer`, with the cookie name and the email check kept in it so the sign-in handler and #55's proxy share one rule. *(Confirmed by the owner.)*
8. A successful sign-in redirects with 303 to `/`. *(Confirmed by the owner.)*
9. One PR of up to 400 changed lines is allowed for this issue. *(Confirmed by the owner, who applied `size-approved`.)*

## Open questions

None.

## Size

About 277 changed lines: production 115 (the cookie reader and email check, the pages and three endpoints, wiring, the 400 on a malformed form), tests 135 (every scenario, with theory data for the invalid emails and cookie cases, and the multipart case), test infrastructure 27 (a client in `LocalIssuerHost` that doesn't follow redirects or keep cookies itself, a POST-form helper and a way to send a cookie), configuration and docs 0. The split between the figures is approximate; the total follows the implementer's 267 plus the fix. This is over 250 but within the approved 400.

## Notes for the implementer

- Build on #127's merged code: `tests/HouseTodoList.StubIssuer/LocalIssuerApp.cs` (`BuildApp` maps endpoints after `Build()`; add the new ones there or in a small extension it calls) and `TokenSigner.cs`, which these pages don't use. Keep `KeysPath` and the existing key-set route untouched.
- `tests/HouseTodoList.UnitTests/LocalIssuerTests.cs` has `EveryOtherPathIsNotFoundAndGivesNoToken` with `/` and `/switch` in its `InlineData`; those two now answer 200, so remove them from that theory and add `/switch/extra`. Extend `LocalIssuerHost` rather than writing a second host; give the new requests a client that neither follows redirects nor handles cookies.
- The project is `Microsoft.NET.Sdk.Web`; use `Results.Content(html, "text/html")` and `Request.ReadFormAsync` guarded by `HasFormContentType`. ASP.NET Core URL-encodes the cookie value when appending and decodes it on read, so test against that. Set `HttpOnly = true`, `SameSite = Lax`, `Secure = false` and no `Expires` or `MaxAge`.
- ADR 0007 and `ARCHITECTURE.md`'s Identity boundary: the stub is test code and no setting skips authentication. The email's case is kept because Core compares membership case-insensitively.
- Follow `CLAUDE.md`: tests in `HouseTodoList.UnitTests`, named as PascalCase sentences, no arrange/act/assert comments, no assertion or mocking library.
- Edit project files with the Edit or Write tool, not shell commands (see the note in `docs/specs/127-...`). No project file or package change is expected.
- Sonar S2092 (cookie without the Secure flag): the `.editorconfig` section from #132 turns it off for `tests/HouseTodoList.StubIssuer/EmailCookie.cs` only. Keep `Secure = false` as criterion 2 says, write the cookie only in `EmailCookie.cs` so the exemption covers it, and add no suppression in code (no `#pragma`).
- Review finding on PR #131 (criterion 6): `HasFormContentType` is true for any `multipart/form-data` content type, so a POST with that type but no boundary, or with a body that isn't multipart (JSON, for example), reaches `ReadFormAsync`, which throws `InvalidDataException` or `IOException`, and the stub answers 500. Catch both around `ReadFormAsync` and return 400 with no cookie. Add a test case (to `APostThatIsNotAFormIsABadRequestWithNoCookie` or a sibling) that posts a JSON body labelled `multipart/form-data` without a boundary. Nothing else changes.
- Guardrails: nothing here needs a change to a human-owned path.
