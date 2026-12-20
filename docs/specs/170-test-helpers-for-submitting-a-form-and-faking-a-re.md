## Summary

The tests gain three things: a helper that loads a page as a signed-in member, reads the anti-forgery token from its form and posts the form with the field values a test gives; a way to start the app with services the test supplies, such as a fake `IJobRepository`; and a fix to the stub issuer so that its tokens carry a `sub` claim, which a form posted through the local sign-in needs. Nothing a user can see changes and no production code changes. #5 uses all of it for its page tests and its form.

## Acceptance criteria

The helpers and the fake are test code in `HouseTodoList.UnitTests`. The `sub` claim is a change to `StubIssuer.CreateToken` in `tests/HouseTodoList.TestIssuer`, and the local sign-in test needs a small addition to `SignInApp`. Nothing under `src/` changes. The scenarios below are the tests that prove them; scenarios 1 to 8 run against a small test-only form that a test maps through `AccessApp.StartAsync`.

The rule for the form helper: it loads the form's page with a GET carrying the sign-in header for the token it is given, reads the token from that page's markup, and posts the fields the test names, together with that token and the same sign-in header. It never makes a token of its own. If the loaded page has no token, it fails the calling test with a message that says the form has no anti-forgery token. It returns the post's response, which isn't followed if it is a redirect.

The rule for the test handlers: each test form's post handler checks the request with `IAntiforgery.IsRequestValidAsync` and answers `Results.BadRequest()` (400) when it returns false. It never uses `ValidateRequestAsync`, which throws and gives a 500 in a mapped endpoint.

The rule for the `sub` claim: when `StubIssuer.CreateToken` is given an email, the token has a `sub` claim that is the same every time for the same email and different for different emails. When it is given no email, which stands for a service token, the token has no `sub` claim.

### 1. A form posted with the page's own token is accepted

- **Given** the app is running with a test-only page at `/test-form` that shows a form with one text field named `Title`, and a test-only handler for its post that checks the framework's anti-forgery token and answers 200 with the submitted `Title` as its body when the check passes
- **And** the signed-in member `owner1@example.com` is a member of the house
- **When** a test submits the form as that member with `Title` set to `Fix the gutter`
- **Then** the post is accepted with status 200 and the body `Fix the gutter`

### 2. The helper sends the token and sign-in header it was given

- **Given** the form of scenario 1 and a valid token for `owner1@example.com`
- **When** a test submits the form with that token
- **Then** both the page load and the post carry that token in the sign-in header, and the post carries the anti-forgery token read from the loaded page

### 3. A post without a token is refused

- **Given** the form of scenario 1
- **When** a test posts to its handler with the sign-in header but without the anti-forgery token
- **Then** the framework's check refuses the post and the handler answers 400

### 4. A page whose form has no token fails the test

- **Given** a test-only page at `/test-form-without-token` that shows a form with a `Title` field and no anti-forgery token
- **When** a test submits that form with the helper
- **Then** the helper fails with a message saying the form has no anti-forgery token, and it makes no post

### 5. A redirect after the post is not followed

- **Given** a test-only page at `/test-form-redirecting` whose handler, after a passing anti-forgery check, answers 302 with a `Location` of `/`
- **When** a test submits the form with the helper
- **Then** the helper returns the 302 response with its `Location` header of `/`

### 6. The cookie the page sets is kept for the post

- **Given** a test-only page that sets the anti-forgery cookie when it renders its form, as the framework does
- **When** a test submits the form with the helper
- **Then** the post is accepted, because the client sent back the cookie from the page load

### 7. A test can supply its own services

- **Given** a test starts `AccessApp` with a service registration that replaces `IJobRepository` with a fake, and a test-only endpoint that reads `IJobRepository`
- **When** the endpoint is called as a member
- **Then** it receives the fake, not the registered repository

### 8. Existing ways of starting the app still work

- **Given** the existing calls to `AccessApp.StartAsync` and `SignInApp` that don't use the new options
- **When** the unit tests run
- **Then** they compile and pass without any change to them, and `AccessApp`'s client still doesn't follow redirects and still keeps cookies

### 9. The fake repository lists only the given house's jobs

- **Given** the fake repository holds a job in house A and a job in house B
- **When** the jobs of house A are listed
- **Then** only house A's job is returned

### 10. The fake repository lists oldest first, with ties by ID

- **Given** the fake holds three jobs in one house: created at 10:00, created at 09:00, and a second created at 10:00 whose ID sorts before the first 10:00 job's
- **When** the house's jobs are listed
- **Then** the order is the 09:00 job, then the 10:00 job with the smaller ID, then the 10:00 job with the larger ID, and listing does not throw when two jobs share a created time

### 11. The fake repository stores added jobs

- **Given** an empty fake
- **When** a job is added to it and the house's jobs are listed
- **Then** the added job is in the list

### 12. A house with no jobs lists nothing

- **Given** the fake holds jobs only in house A
- **When** the jobs of house B are listed
- **Then** the list is empty

### 13. A token for an email has a stable `sub` claim

- **Given** the stub issuer
- **When** it signs a token for `owner1@example.com` twice, at different times, and one for `owner2@example.com`
- **Then** both tokens for `owner1@example.com` carry the same `sub`, the token for `owner2@example.com` carries a different `sub`, and each `sub` is not empty

### 14. A token with no email has no `sub` claim

- **Given** the stub issuer
- **When** it signs a token with no email, as a service token has
- **Then** the token has no `sub` claim, and no `email` claim either

### 15. A form posted through the local sign-in after the clock moves on is accepted

- **Given** `SignInApp` is running the real app behind the real stub, with a test-only page with a form (as in scenario 1, with the handler of the rule above) mapped on the app, and `owner1@example.com` a member
- **And** a test has signed in at the stub as `owner1@example.com` and loaded that page through the stub, so the app has set the anti-forgery cookie
- **When** the test moves the shared `TestClock` on by 10 seconds, which is less than a token's five-minute life, and posts the form through the stub with the page's anti-forgery token, the stub's sign-in cookie and the anti-forgery cookie the page set
- **Then** the post is accepted with status 200
- **And** this test fails if the `sub` claim is taken out of the stub's tokens

## Out of scope

- The jobs page, the add-job use case, `_ViewImports.cshtml` and every other file under `src/` (all #5).
- The Data Protection keys (#169).
- Any change to production code, to the anti-forgery configuration, or to how the app authenticates.
- A comparer on `JobId`, or any other change to the production types.
- Making `AccessApp` follow redirects, or cleaning its cookies between requests.
- Any other claim on the stub's tokens, or any change to their lifetime, issuer or audience.
- Splitting this issue further (the owner has decided).

## Assumptions

1. The test-only form pages are `/test-form`, `/test-form-without-token` and `/test-form-redirecting`, each with a field named `Title` and a post to the same address. They live in the unit tests only. *(Confirmed by the owner.)*
2. The form helper takes the page's path, the field values as name and value pairs, and the token for the sign-in header; the helper can default the token to the one `AccessApp.Token()` gives for `owner1@example.com`. *(Confirmed by the owner.)*
3. The helper finds the token as the hidden input named `__RequestVerificationToken`, the name Razor Pages and the framework's tag helpers use. *(Confirmed by the owner.)*
4. The fake repository sits in the unit tests, is a plain class implementing `IJobRepository`, and has a way to add jobs of any house and created time before or after the app starts. *(Confirmed by the owner.)*
5. The anti-forgery check in the test endpoints uses `IAntiforgery` directly, which `AddRazorPages` already registers, so no production registration is needed. *(Confirmed by the owner.)*
6. Services supplied by a test are registered after the app's own, because `BuildApp` calls `configureServices` last, so a replacement wins. *(Confirmed by the owner.)*
7. The `sub` is derived from the email alone, for example a hash of it written as text, so it is stable across stub instances and runs and does not reveal anything beyond the email. Emails are compared as given, without changing case. *(Confirmed by the owner.)*
8. The `sub` claim is added on the `StubIssuer.CreateToken` path, so tokens made by `AccessApp.Token()` carry it too, and the stub's `TokenSigner` needs no change. *(Confirmed by the owner.)*
9. `SignInApp` gets an optional action that maps test-only endpoints on the app, passed through its two start methods the way `AccessApp.StartAsync` takes `map`. The stub's own client keeps no cookies, so scenario 15 sends its cookies as one raw `Cookie` header. *(Confirmed by the owner.)*
10. Every test form's handler, scenario 15's included, checks with `IAntiforgery.IsRequestValidAsync` and answers `Results.BadRequest()` when it returns false, because `ValidateRequestAsync` throws and gives a 500 in a mapped endpoint. The page in scenario 15 sets the anti-forgery cookie by calling `IAntiforgery.GetAndStoreTokens`. *(Confirmed by the owner.)*

## Open questions

None.

## Size

About 165 changed lines: production 0 (logic and wiring), tests 85 (form helper and fake repository tests about 55, the `sub` tests and the local sign-in test about 30), test infrastructure 75 (the form helper about 30, the fake repository about 25, the `AccessApp` change about 10, the `SignInApp` change about 10), configuration and docs 5 (the `sub` claim and the method's summary in the test issuer).

## Notes for the implementer

- `tests/HouseTodoList.UnitTests/AccessApp.cs`: `StartAsync(params string[] settings)` and `StartAsync(Action<WebApplication>? map, params string[] settings)` are used by existing tests. Add an optional way to pass a services callback that `AccessApp`'s constructor runs inside the callback it already gives `Program.BuildApp`, after the clock and keys registrations. Watch for overload ambiguity with the existing `null` call. The handler (`AllowAutoRedirect = false`, cookie container) and the client stay as they are.
- The sign-in header name is `AccessAuthentication.TokenHeader`; `AccessApp.Token()` signs a token with the test key. `AccessApp.OwnerSettings` makes `owner1@example.com` a member. Never replace the authentication handler or skip authentication.
- Test handlers call `IAntiforgery.IsRequestValidAsync(context)` and return `Results.BadRequest()` when it is false. Do not use `ValidateRequestAsync`: it throws, which gives a 500 in a mapped endpoint, not the 400 scenario 3 needs. This applies to scenario 15's handler too.
- The real `JobRepository` lists with `Where(HouseId)`, `OrderBy(Created)`, `ThenBy(Id)` in its database query. The fake must give the same order, but `JobId` has no comparer, so sorting in memory with `ThenBy(j => j.Id)` throws when two jobs share a created time. Sort ties by `Id.Value`. Don't add a comparer to `JobId`: nothing under `src/` changes. (`TypedIdRules` applies to any parameter named `...Id`.)
- The `sub` fix: `tests/HouseTodoList.TestIssuer/StubIssuer.cs` builds claims in `CreateToken`, where only `email` is added today. Add `sub` beside it when the email is not null, and update the method's summary to say that a null email gives no `email` and no `sub`. `tests/HouseTodoList.StubIssuer/TokenSigner.cs` calls `CreateToken` with a start of now and an expiry five minutes on, so it needs no change. Check existing tests that compare a token's claims exactly, and the architecture tests that use `HouseTodoList.TestIssuer`, still pass.
- Scenario 15: `SignInApp` (`tests/HouseTodoList.UnitTests/SignInApp.cs`) builds the app with `Program.BuildApp(args, services => ...)` and its stub has `Stub.Clock`, a `LocalIssuerHost.TestClock` with `Advance`. The same clock is the app's `TimeProvider`. `SignInAsync` gives the stub's sign-in cookie, and `LocalIssuerHost.GetAsync(path, cookie)` and `PostAsync(path, content, cookie)` send a raw `Cookie` header without keeping cookies. `AppForwarder` drops only the stub's own email cookie and passes the rest, so the anti-forgery cookie reaches the app, but read the page's `Set-Cookie` header and send both cookies on the post. Map the test page before the app starts, since endpoints can't be added after. Confirm the test fails without `sub` by removing it temporarily; don't commit that.
- The new `SignInApp` option must leave the existing start methods working unchanged, and the app there uses its Development settings, so a test page must not clash with a real route.
- Test names are PascalCase sentences, no underscores, with blank lines between arrange, act and assert and no comments marking them. Use xUnit's `Assert` and hand-written fakes only; add no packages.
- The membership gate runs before test-only endpoints, so the test form is reached only by a signed-in member. Test-only endpoints must stay out of production code.
- `.github/` and the architecture tests are human-owned; nothing here should need them. `src/HouseTodoList.Web/Pages/_ViewImports.cshtml` is #5's. Earlier specs for the stub issuer are `docs/specs/127-*` to `docs/specs/147-*`.
