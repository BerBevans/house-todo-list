## Summary

Once this ships, a developer can start the local stub issuer and then run `dotnet run` in the Web project, and the app is ready to validate the stub's tokens with no extra settings. The stub serves its key set over HTTPS with the ASP.NET Core development certificate, because the app's key fetch requires HTTPS, and the browser keeps using plain HTTP. This is the first half of #134.

## Acceptance criteria

### 1. Development settings point at the stub

- **Given** the app is built in the `Development` environment with no `Authentication:*` setting passed, and with the Web project's directory as its content root
- **When** its configuration is read
- **Then** `Authentication:Issuer` is `https://stub-issuer.localhost`, `Authentication:Audience` is `house-todo-list-local`, and `Authentication:KeysUrl` is `https://localhost:5101/cdn-cgi/access/certs`. The test builds the expected values from `LocalIssuerApp`'s constants (`DefaultIssuer`, `DefaultAudience`, the default HTTPS address and `KeysPath`), so the two cannot drift apart.

### 2. A Development launch profile exists

- **Given** `src/HouseTodoList.Web/Properties/launchSettings.json`
- **When** a test reads it
- **Then** it has a profile that sets `ASPNETCORE_ENVIRONMENT` to `Development` and an `applicationUrl` equal to the stub's `DefaultAppUrl`, `http://127.0.0.1:5200`, so `dotnet run` starts the app where the stub forwards to.

### 3. The stub serves its keys over HTTPS

- **Given** the stub is started with an HTTPS address and a test certificate for `localhost`, and a client that trusts exactly that certificate
- **When** the client requests `GET https://localhost:<port>/cdn-cgi/access/certs`
- **Then** it gets `200` and the same key set the stub publishes over HTTP.

### 4. The stub's default addresses

- **Given** the stub is started with no `urls` setting
- **When** its resolved default addresses are read
- **Then** they are `http://127.0.0.1:5100` for the browser and `https://localhost:5101` for the keys, as internal constants a test asserts, with no listening on those ports. The `TheStubListensOnLoopbackPort5100ByDefault` test is updated to match.

### 5. Tests never need a certificate unless they ask for one

- **Given** a test starts the stub with `--urls http://127.0.0.1:0` only
- **When** it starts
- **Then** it listens on that HTTP address alone and starts without any certificate, as the existing tests do.

### 6. The app still starts and answers its health check

- **Given** the app is built with the Development settings, `--contentRoot` at the Web project and `--Storage:DatabasePath` at a temporary file
- **When** `GET /healthz` is requested
- **Then** it answers `200`, and no database file is created in the source tree.

## Out of scope

- The end-to-end tests and the README (#147), including the instructions to trust the development certificate.
- The signed-out picker (#136).
- Any relaxing of `RequireHttps` on the key fetch, in any environment.
- Seeding a member from a settings file in the repo.
- Any change to `appsettings.Production.json`, any `appsettings.json`, `Program.SeedMembers`, the Dockerfile, `deploy/` or `.github/`.

## Assumptions

1. `Program.Main` still only calls `BuildApp(args).RunAsync()`. *(Confirmed by the owner.)*
2. The Web project gets a `UserSecretsId` in `HouseTodoList.Web.csproj`, so a developer can keep a local member list outside the repo. Nothing reads or seeds it beyond the standard configuration. *(Confirmed by the owner, in the issue's scope.)*
3. Kestrel picks up the ASP.NET Core development certificate for the stub's HTTPS address without extra code, so the stub needs no certificate setting. The implementer should check this holds in the stub's default environment, and if it doesn't, ask rather than add a new setting. *(Unconfirmed: the stub is not run in `Development` by default, and I couldn't run the stub to check.)*
4. The developer has run `dotnet dev-certs https --trust` once, so the app's key fetch trusts the certificate. Documenting it is #147's job. *(Unconfirmed: needed for the app to accept the certificate; nothing in this issue tests it.)*
5. The stub's two default addresses are separate internal constants joined with `;` into the `urls` default, so criterion 4 asserts each one. *(Unconfirmed: the simplest way to make both asserted.)*
6. The test certificate helper creates a self-signed certificate for `localhost` in memory at test time, so no key file is committed. *(Unconfirmed: avoids committing a private key.)*

## Open questions

None.

## Size

About 155 changed lines: production 30 (the stub's default addresses and constants about 12, `appsettings.Development.json` about 6, `launchSettings.json` about 11, `UserSecretsId` 1), tests 75, test infrastructure 45 (the certificate helper and HTTPS support in `LocalIssuerHost`), configuration and docs 5.

## Notes for the implementer

- Source for names: `tests/HouseTodoList.StubIssuer/LocalIssuerApp.cs` (`DefaultUrl`, `DefaultAppUrl`, `KeysPath`, `DefaultIssuer`, `DefaultAudience`; `BuildApp` sets `urls` only when absent), `src/HouseTodoList.Web/AccessAuthentication.cs` (`IssuerKey`, `KeysUrlKey`, `AudienceKey`, `KeysHttpClientName`, and `RequireHttps = true`, which stays), `Program.BuildApp(args, configureServices)` in Web, and `tests/HouseTodoList.UnitTests/LocalIssuerHost.cs`. `DefaultUrl` is internal to the stub; UnitTests already has access to it and to the constants.
- `appsettings.Development.json` today holds only `Storage:DatabasePath`; add the `Authentication` section beside it. There is no `appsettings.json`; don't add one.
- Make the stub's default `urls` both addresses, and keep tests passing `--urls`. `LocalIssuerHost.StartAsync` already does. It will need a variant that takes an HTTPS address and a certificate for criterion 3.
- In a test the app's content root is not the Web project, so pass `--contentRoot` pointing at `src/HouseTodoList.Web` (found by walking up from `AppContext.BaseDirectory` to the solution file), and pass `--Storage:DatabasePath` for a temporary file.
- Certificate callbacks may trip Sonar (S4830 and similar) in test code. Compare against the single test certificate rather than returning `true`. If an `.editorconfig` exemption is needed, ask the owner; `.editorconfig` is human-owned, so don't edit it.
- Earlier specs to fit: `docs/specs/127`, `128` and `133`. See ADR 0007 and the Identity paragraph of `ARCHITECTURE.md`: the stub is test code, no setting skips authentication, and the authentication handler is never replaced.
- Follow `CLAUDE.md`: PascalCase sentence test names, no arrange/act/assert comments, hand-written fakes.
- Write and edit every file with the Edit or Write tool, never with Bash redirects or heredocs.
- Guardrails: nothing here needs a change to a human-owned path.
