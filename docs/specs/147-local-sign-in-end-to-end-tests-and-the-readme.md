## Summary

A developer can run the app with `dotnet run`, browse to the stub issuer over plain HTTP, pick an email and be signed in, with the app's real token validation running unchanged against keys it fetched over HTTPS. End-to-end tests prove this against the real app and the real stub, and the README explains the one-time setup. This is the second half of #134, which was split at its first spec round; the HTTPS keys, the Development settings and the launch profile are #146, which has merged.

## Acceptance criteria

### 1. A member is signed in end to end

- **Given** the real app (Development environment and settings, a temporary database, `Members:0` set to `owner1@example.com` as an owner) is listening on a port the system picks, and the stub is forwarding to it, with the stub's key set served over HTTPS with a self-signed test certificate that the app's key-fetching client is given to trust, and the app's `Authentication:KeysUrl` set to that HTTPS address plus the key-set path
- **When** a client posts `owner1@example.com` to the stub's `/sign-in`, then requests `GET /` through the stub with the cookie it was given
- **Then** the answer is `200` and its body is the app's home page ("House Todo List"). The app validated the stub's token against keys it fetched over HTTPS.

### 2. A non-member gets the holding page through the proxy

- **Given** the same setup, with `owner1@example.com` the only member
- **When** a client signs in as `stranger@example.com` and requests `GET /` and `GET /not-invited` through the stub
- **Then** each answer is `403` with the app's holding page.

### 3. The app never fetches keys over plain HTTP

- **Given** the real app set up as in scenario 1, except that there is one stub only, a plain HTTP one started with `StartAsync`, which is both the forwarder and the host of the keys, and the app's `Authentication:KeysUrl` is that stub's plain HTTP address plus the key-set path. No certificate is involved.
- **When** a member signed in at the stub requests `GET /` through it
- **Then** the answer is `401`, not the home page. The keys the app would read are the very ones that signed the token, so only the refusal to fetch over plain HTTP (`RequireHttps` stays on and no setting relaxes it) can explain the `401`.

### 4. The health check works without signing in

- **Given** the real app with the Development settings and no members
- **When** a client requests `GET /healthz` directly, with no token
- **Then** the answer is `200`.

### 5. The README gets a developer running

- **Given** the README
- **When** a developer reads it from the top
- **Then** it states, in this order:
  1. the one-time certificate setup: `dotnet dev-certs https`, then `dotnet dev-certs https --trust`, and what that does and doesn't cover on Linux (below);
  2. how to make yourself a member, because members are read at start-up and adding one afterwards would need a restart: either on the command line (`--Members:0:Email=you@example.com --Members:0:Role=Owner`, run from `src/HouseTodoList.Web`) or with user secrets (`dotnet user-secrets set` in the Web project);
  3. how to start the app (`dotnet run` in the Web project, which uses its only launch profile, `HouseTodoList.Web`, and so runs in the Development environment at `http://127.0.0.1:5200`), then the stub (`dotnet run --project tests/HouseTodoList.StubIssuer`). It doesn't name a "Development" launch profile or use `--launch-profile Development`, which would fail;
  4. that the browser goes to `http://127.0.0.1:5100`, which needs no certificate, and that only the app's key fetch uses HTTPS (to `https://localhost:5101`);
  5. how to switch emails at `/switch`.
- The statement that there is no setting that skips authentication may stay in the README's introduction.
- **Linux certificate trust (tested by the owner on WSL Ubuntu, SDK 10.0.405, 2026-12-19).** On Linux, `dotnet dev-certs https --trust` adds the certificate to .NET's own per-user trust store, and that is all the app's key fetch needs. The command also prints a note about `SSL_CERT_DIR` and "There was an error trusting the HTTPS developer certificate". That concerns OpenSSL tools such as `curl` and browser certificate stores, which this setup doesn't need because the browser uses plain HTTP, so the error can be ignored. The README says so, says the same applies on WSL, says it was tested on WSL Ubuntu with SDK 10.0.405 (not "documented, not tested here"), and links https://aka.ms/dev-certs-trust. The README doesn't claim the `SSL_CERT_DIR` route is required.
- No file in the repo seeds a member.

## Out of scope

- Everything in #146, now merged: the stub's default URLs (`DefaultHttpUrl`, `DefaultHttpsUrl`), the Development settings, the launch profile and the HTTPS key fetch itself. Don't change the stub's defaults.
- The signed-out picker for every path (#136).
- Changes to `Program`, `AccessAuthentication`, `LocalIssuerApp`, `appsettings.Production.json`, the Dockerfile, `deploy/` and `.github/`. Do not add an `appsettings.json` or seed a member in any settings file.
- Any setting or test hook that relaxes `RequireHttps` or skips authentication.
- A test of the README, or of the Linux certificate route.

## Assumptions

1. `#146` is merged (PR #150). The stub's defaults are `http://127.0.0.1:5100` and `https://localhost:5101`, and `appsettings.Development.json` has the `Authentication:Issuer`, `KeysUrl` and `Audience` that match the stub's defaults. *(Confirmed by the owner.)*
2. The tests keep `--urls` on the stub, so they never need a certificate unless they ask for one. *(Confirmed by the owner, in #134.)*
3. The tests take `Issuer` and `Audience` from `appsettings.Development.json`, found by passing `--contentRoot` `SourceTree.WebProject` with `--environment Development`, as `DevelopmentSettingsTests` does. They override only `Authentication:KeysUrl`, because the test stub's port is picked by the system, and `Storage:DatabasePath` and `Members:0:*`. *(Confirmed by the owner: Development has the stub's default issuer and audience.)*
4. The app's key fetch trusts the test certificate through the `AccessKeys` named `HttpClient` (`AccessAuthentication.KeysHttpClientName`), as `AccessApp` already replaces its primary handler. The handler compares the presented certificate's thumbprint with the one test certificate, and never returns `true` for everything. *(Confirmed by the owner, in #134.)*
5. The stub's HTTPS endpoint in the tests is the forwarding stub itself, started with `LocalIssuerHost.StartHttpsAsync`, so the key set the app fetches is the one the forwarding stub signs with. *(Confirmed by the owner: each stub instance has its own key.)*
6. The README is the repo's root `README.md`. *(Unconfirmed: nothing else in the repo is a README for developers.)*
7. The tests go in `HouseTodoList.UnitTests`, which already references Web, the stub and `TestIssuer`. *(Confirmed by the owner, in #134.)*
8. The README links to https://aka.ms/dev-certs-trust for the Linux trust route rather than copying Microsoft's steps. *(Confirmed by the owner, 2026-12-19.)*

## Open questions

None.

## Size

About 170 changed lines: production 0 (no code in `src/` changes), tests 70, test infrastructure 45 (the host that starts the app with the Development settings and the stub together, the small `LocalIssuerHost` member that points the stub at the app, and the handler that trusts the one certificate; the certificate and the HTTPS stub host already exist), configuration and docs 55 (the README). `packages.lock.json` is not counted.

## Notes for the implementer

- Write and edit every file with the Edit or Write tool, never with Bash redirects or heredocs.
- This spec is being revised after a first implementation (PR #153). Fix that PR rather than starting again:
  - Replace the README's Ubuntu paragraph with the Linux certificate trust text in scenario 5, and put the README sections in the order given there.
  - Delete the test host's `StartAloneAsync` (its name and summary don't match what it does), and have the health-check test call `StartWithPlainKeysAsync()` directly.
  - The PR description's assumption about the README's Linux trust route must be updated to match the new text.
- Source for names: `tests/HouseTodoList.StubIssuer/LocalIssuerApp.cs` (`DefaultHttpUrl`, `DefaultHttpsUrl`, `DefaultAppUrl`, `KeysPath`, `AppUrlKey`, `DefaultIssuer`, `DefaultAudience`), `src/HouseTodoList.Web/AccessAuthentication.cs` (`KeysHttpClientName`, `KeysUrlKey`, `RequireHttps = true`), `Program.BuildApp(args, configureServices)`, `tests/HouseTodoList.UnitTests/AccessApp.cs` (how a test replaces the key client's handler and starts the app with a temporary database), `DevelopmentSettingsTests.cs` (the Development arguments, `--contentRoot` and the temporary database) and `SourceTree.cs`. Earlier specs: `docs/specs/127`, `128`, `133` (the forwarder and the `AppUrl` setting), `146`.
- Reuse what #146 added: `LocalIssuerHost.StartHttpsAsync(url, certificate, trusted)` starts a stub serving HTTPS with a given certificate (its own clients trust that certificate by thumbprint), and `TestCertificate.Create()` makes the self-signed `localhost` certificate. Don't write another HTTPS host or certificate.
- The ordering is circular: the app's `KeysUrl` is read when the app is built and needs the stub's HTTPS port, while the stub forwards to the app's port. Start the stub first with `StartHttpsAsync("https://127.0.0.1:0", certificate)` (Kestrel doesn't support dynamic ports on `localhost`, as `LocalIssuerTests` already does), read its `Address`, then start the app on `--urls http://127.0.0.1:0` with `KeysUrl` set from it, then give the stub the app's address. The certificate's name (`localhost`) won't match the `127.0.0.1` address, which is fine: the key client compares thumbprints, so don't add a name check. The stub reads `AppUrl` from its configuration when `AppForwarder` is first resolved, so it can be set after both have started.
- Use a client with no cookie jar and no redirect following (as `LocalIssuerHost` does) and send the `stub-email` cookie by hand. `POST /sign-in` answers `303` with `Location: /`.
- Scenario 3 must use one plain stub, started with `LocalIssuerHost.StartAsync`, as both the forwarder and the `KeysUrl` host. Don't use a second stub for the keys: each `StubIssuer` has its own key, so the app would answer `401` for a key mismatch even without `RequireHttps`, and the test couldn't fail.
- `Program.SeedMembers` refuses an empty member list only in Production, so Development starts with none. Don't change that. Scenario 4 needs no member.
- Certificate callbacks may trip Sonar (S4830 and similar) in test code. Compare against the single test certificate (by thumbprint, as `LocalIssuerHost` does) rather than returning `true`. If a rule still fires, ask the owner for an `.editorconfig` exemption, as for `EmailCookie.cs` (#132); `.editorconfig` is human-owned, so don't edit it.
- `CLAUDE.md`: PascalCase sentence test names, no arrange/act/assert comments, hand-written fakes, and identity only through the stub issuer. Don't replace the authentication handler. Use `TimeProvider` for the time.
- ADR 0007 (no skip-authentication setting) and `ARCHITECTURE.md` (the stub is test code, never in the production image).
- Guardrails: nothing here needs a change to a human-owned path.
