## Summary

A developer can start a local stub issuer, `tests/HouseTodoList.StubIssuer`, which publishes the test key from `HouseTodoList.TestIssuer` as a JSON Web Key Set at `/cdn-cgi/access/certs` and holds a signing service that signs a token for any email. There is no page and no HTTP way to get a token yet. This is the first of three steps to local sign-in; the sign-in page and cookie come next, and #55 adds the proxy.

## Acceptance criteria

### 1. The stub publishes its key set

- **Given** the stub is running
- **When** a client sends `GET /cdn-cgi/access/certs`
- **Then** the response is 200 with a JSON Web Key Set holding one RSA signing key with the id `test-key`, the same document `StubIssuer.KeySetJson` gives, and no private key parameters.

### 2. A token validates against the published key

- **Given** the stub is running with its default issuer and audience, and the key set has been read from `/cdn-cgi/access/certs`
- **When** the signing service signs a token for `owner1@example.com`
- **Then** validating that token against the published key, with the stub's issuer and audience, succeeds, and the token carries the `email` claim `owner1@example.com`.

### 3. The key and the signing service are one instance

- **Given** two stubs are running, each in its own process or host
- **When** a token from the first is validated against the key set of the second
- **Then** validation fails on the signature, because each stub holds its own key, while a token from a stub always validates against that same stub's key set.

### 4. A token expires 5 minutes after it is issued

- **Given** the signing service has a `TimeProvider` fixed at 2026-12-07 12:00:00 UTC
- **When** it signs a token
- **Then** the token's expiry is 12:05:00 UTC, its start is 12:00:00 UTC, and validating it with a clock at 12:04:59 succeeds and at 12:05:00 fails as expired.

### 5. Signing needs no page

- **Given** the stub is running
- **When** code in the same process asks the signing service, from the container, for a token for `helper@example.com`
- **Then** it gets a signed token with that email, and no request to the stub was needed.

### 6. Issuer and audience come from configuration

- **Given** the stub is started with `Authentication:Issuer` and `Authentication:Audience` set to other values
- **When** the signing service signs a token
- **Then** the token's issuer and audience are those values; with neither set, they are the stub's local-only defaults.

### 7. Every other path is a 404 and no endpoint returns a token

- **Given** the stub is running
- **When** a client sends `GET` to `/`, `/token`, `/switch` and `/cdn-cgi/access/certs/extra`
- **Then** each response is 404, and no response from the stub contains a token.

### 8. It listens on loopback, port 5100 by default

- **Given** no URL setting is supplied, and the app is built with `BuildApp` but not started
- **When** a test reads the address from the built app (its server addresses or its `urls` configuration value)
- **Then** the address is `http://127.0.0.1:5100`, and nothing is bound to port 5100.

### 9. The URL can be overridden

- **Given** the stub is started with `--urls http://127.0.0.1:0`
- **When** it starts
- **Then** it listens on the loopback address and port that setting gives, so a test can start it in-process. Every test that actually starts the stub uses this setting.

## Out of scope

- The sign-in page, `/switch`, email validation, the cookie and the cookie reader (the next issue).
- The proxy, the Development settings and the README (#55).
- Any HTTP endpoint that returns a token.
- Methods other than GET on `/cdn-cgi/access/certs`.
- A second key or a second signing helper: `HouseTodoList.TestIssuer`'s `StubIssuer` is reused.
- A check that refuses a non-loopback address. The stub listens on loopback by default and stays overridable by the standard URL settings (`--urls`, `ASPNETCORE_URLS`, `Urls`); the implementer adds no validation of the address.
- A test that binds port 5100.
- Edits to `ARCHITECTURE.md`, `*.ArchitectureTests`, the Dockerfile or `.dockerignore`.

## Assumptions

1. The entry type is `LocalIssuerApp` (internal, static, in `HouseTodoList.LocalIssuer`) with `Main` and `BuildApp(string[] args, Action<IServiceCollection>? configureServices = null)`, and the signing service is `TokenSigner`. *(Confirmed by the owner.)*
2. The configuration keys are `Authentication:Issuer` and `Authentication:Audience`, the names Web uses, with defaults `https://stub-issuer.localhost` and `house-todo-list-local`. *(Confirmed by the owner.)*
3. The default port 5100 is set in code as the default URL, which the standard `--urls`, `ASPNETCORE_URLS` and `Urls` settings override. *(Confirmed by the owner.)*
4. The signing service is registered as a singleton, along with the one `StubIssuer`, and falls back to `TimeProvider.System` when no `TimeProvider` is registered. *(Confirmed by the owner.)*
5. The signed token's start (`nbf`) is the issue time, because Web's validator refuses a token with no start. *(Confirmed by the owner.)*
6. The stub is test code, so it is listed under `/tests/` and not in the production image. *(Confirmed by the owner.)*
7. The `ProjectReference` from `HouseTodoList.UnitTests` to `..\HouseTodoList.StubIssuer\HouseTodoList.StubIssuer.csproj` is permitted, and the owner won't add it by hand. *(Confirmed by the owner, in answer to the implementer's question on PR #129.)*

## Open questions

None.

## Size

About 215 changed lines: production 75 (entry type and wiring, signing service, project file), tests 100, test infrastructure 35 (a helper that starts the stub in-process on `127.0.0.1:0` with a fixed clock and validates a token against its key set), configuration and docs 5 (solution entry, the unit test project's reference). The new `packages.lock.json` isn't counted.

## Notes for the implementer

- Follow `ARCHITECTURE.md`'s Identity boundary and ADR 0007. The stub never reaches `src/`, and no setting skips authentication.
- Reuse `tests/HouseTodoList.TestIssuer/StubIssuer.cs`: `KeySetJson` and `CreateToken(issuer, audience, email, notBefore, expires)`. Its key is generated per instance, so the stub creates one instance, disposes it at shutdown, and shares it between the endpoint and the signing service. Nothing needs to change in `HouseTodoList.TestIssuer`.
- Mirror `src/HouseTodoList.Web/Program.cs`: `Main` only calls `BuildApp(args).RunAsync()`, and `BuildApp` applies `configureServices` before `Build()`. Don't use top-level statements or a global `Program`, and declare nothing in a namespace called `HouseTodoList.StubIssuer` (CS0118). Use the root namespace `HouseTodoList.LocalIssuer` and leave the assembly name as `HouseTodoList.StubIssuer`.
- The project is `Microsoft.NET.Sdk.Web`, references only `HouseTodoList.TestIssuer`, and adds no package (JwtBearer flows through that reference). Add an `InternalsVisibleTo` for `HouseTodoList.UnitTests`, as Web does, and commit the generated `packages.lock.json`, since CI restores in locked mode.
- Set the default URL so that `--urls`, `ASPNETCORE_URLS` and `Urls` still override it (check that `--urls http://127.0.0.1:0` wins over the default). Criterion 8's test reads the default from the built app without starting it, so CI never binds port 5100. Every test that starts the stub passes `--urls http://127.0.0.1:0`.
- Map only `GET /cdn-cgi/access/certs`, returning the JSON with content type `application/json`. Add no fallback, static files, Razor or health endpoints, so everything else is 404.
- Take the time from the injected `TimeProvider`, and keep the 5-minute lifetime as a constant in the signing service.
- Tests go in `HouseTodoList.UnitTests`, with a project reference to the stub, and follow `AccessApp.cs`: start in-process on `127.0.0.1:0`, with a fixed `TimeProvider`. Validate tokens with `JsonWebTokenHandler` against keys read from the served JWKS, not from the `StubIssuer` instance. Tests are named as PascalCase sentences, without comments marking arrange, act and assert.
- Add `tests/HouseTodoList.StubIssuer/HouseTodoList.StubIssuer.csproj` to `HouseTodoList.slnx` under `/tests/`.
- Edit project and solution files (`.csproj`, `.slnx`) with the Edit or Write tool, not with `sed`, `echo` or other shell commands. A guard reads the raw shell text and refuses a command that writes XML with escaped quotes (`Include=\"...\"`); it refused the implementer's first attempt for that reason, not because the reference is forbidden. The owner explicitly permits the `UnitTests` to `StubIssuer` `ProjectReference` and this method. If a guard refuses a command again, stop, and quote the exact command in the progress note and the comment.
- Guardrails the owner handles: the `ARCHITECTURE.md` table row and an architecture-test rule that nothing under `src/` references the stub. List both in the PR description; they're outside the size estimate.
- `MembershipGateRules` and `EndpointRules` build only the Web app and need no change.
