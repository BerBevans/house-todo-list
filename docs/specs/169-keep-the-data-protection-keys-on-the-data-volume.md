## Summary

The app keeps its ASP.NET Data Protection keys in a `keys` folder beside the database file, on the data volume in production. A form opened before a restart or redeploy can then still be submitted afterwards, because the anti-forgery token it carries is still valid. This is what ADR 0007 and ARCHITECTURE.md already say the app does, and it must be in place before #5 adds the first form.

## Acceptance criteria

### 1. The keys folder sits beside the database

- **Given** `Storage:DatabasePath` is `<folder>/house-todo.db`, `<folder>` exists, and `<folder>` is not the app's content root
- **When** the app starts
- **Then** the folder `<folder>/keys` exists and holds at least one Data Protection key file, and the app's content root has no `keys` folder

The rule: the keys folder is named `keys` and is always in the same folder as the database file, whatever the database path is. In production that is `/data/keys`.

### 2. A token survives a restart

- **Given** one instance of the app has started on a database path and has issued an anti-forgery token (or protected a value with the Data Protection service)
- **When** that instance is stopped and a second instance is started on the same database path, in a different content root
- **Then** the second instance accepts the token (or unprotects the value)

### 3. A different folder does not accept the token

- **Given** an instance has issued a token
- **When** a second instance is started on a database path in a different folder, with its own `keys` folder, and is asked to validate the token
- **Then** the second instance refuses it

### 4. The keys are shared by whichever copy of the app runs

- **Given** the keys folder already holds the keys written by an earlier start
- **When** the app starts again from a different content root, as a rebuilt image might
- **Then** it reuses the existing keys and creates no new key while the existing one is still valid

The rule: the Data Protection application name is fixed at `HouseTodoList`, so keys don't depend on where the app is installed.

### 5. An unusable keys folder stops the app

- **Given** the database's folder exists and can be written to, but `keys` in it can't be used (for example, a file named `keys` is already there)
- **When** the app starts
- **Then** startup fails with an error that is logged and names the keys folder's full path, and the app does not run with keys held only in memory

The rule: the app creates the key ring at startup, not on the first form, so a problem shows at once. The framework's own error wraps the cause and doesn't name the folder, so the app's logged error must.

### 6. A missing database folder fails in storage, before any keys are touched

- **Given** the database's folder doesn't exist
- **When** the app starts
- **Then** startup fails as it does today, with the storage error from #35, and neither the database's folder nor any `keys` folder is created

The rule: the keys are set up only after `MigrateAndSeedStorage` has succeeded, because nothing uses the keys until then. This order is required, since the framework's key store creates any missing parent folders as well as `keys`, so only this order keeps the database's folder from being created by the keys.

### 7. Keys are never committed

- **Given** a developer has run the app in Development, so a `keys` folder is in the working folder
- **When** they look at `git status`
- **Then** the `keys` folder and its files are ignored, because `keys/` is in `.gitignore`

### 8. The rest of the app still works

- **Given** the app has started with a database path in a temporary folder
- **When** a client requests `GET /healthz`
- **Then** the response is 200 with the body `Healthy`, and the architecture tests still pass

## Out of scope

- Any form, page or anti-forgery use (#5).
- Any change to `deploy/` or the `Dockerfile`. The volume is already mounted at `/data` and the app's user can write to it.
- Encrypting the keys at rest, or a setting for the keys folder's location.
- Backing up the keys (Litestream covers the database only), and cleaning up old keys.
- Running more than one instance.

## Assumptions

1. The folder is named `keys` and is derived from the database path, so there is no new configuration key. In production it is `/data/keys`; in development it is `keys` beside `house-todo.dev.db`. *(Confirmed by the owner.)*
2. The keys are stored unencrypted. Their only use is anti-forgery tokens and the app issues no sign-in cookie. *(Confirmed by the owner.)*
3. The framework's file-system key store creates `keys` and any missing parent folders when it first writes. This is an exception to #35's "the app never creates folders", which was about the database's folder. The database's folder must still exist, which scenario 6 guarantees by running storage first. *(Confirmed by the owner.)*
4. The registration is in `Program.BuildApp`, using the framework's own `AddDataProtection().SetApplicationName("HouseTodoList").PersistKeysToFileSystem(...)`, because the Data Protection API is part of ASP.NET Core and Adapters may not reference it. No new package is added. *(Confirmed by the owner.)*
5. Startup forces the key ring to exist (for example by protecting a throwaway value once) after `MigrateAndSeedStorage`, and logs and rethrows a failure naming the keys folder, like storage does. The framework is known to throw on first use if `keys` is a file or can't be written to when a key must be created, and not to carry on with in-memory keys; without the startup check that first use would be the first form. *(Confirmed by the owner.)*
6. Tests build the app through `BuildApp` or `WebApplicationFactory` with a temporary database folder, and use the Data Protection or anti-forgery services directly, as the app has no form. *(Confirmed by the owner.)*

## Open questions

None.

## Size

About 125 changed lines: production 25 (registration, folder derivation, startup check and logging), tests 70, test infrastructure 20 (a helper to start the app on a given folder and content root), configuration and docs 10 (`.gitignore` and small extras; ARCHITECTURE.md is human-owned and not edited).

## Notes for the implementer

- Follow ADR 0007 and ARCHITECTURE.md's Data section. ARCHITECTURE.md is human-owned: don't edit it.
- `src/HouseTodoList.Web/Program.cs`: `BuildApp` reads `Storage:DatabasePath` for `AddStorage`; derive the keys folder from the same value (resolve it to a full path against the process's folder, as `MigrateAndSeedStorage` does). Do the key-ring check after `MigrateAndSeedStorage`, so a bad database path still fails first with its own message (scenario 6). Log with `LoggerMessage` as `LogMembersFailed` does.
- `AddStorage` throws when the path is empty; the keys code must not run before that check, or give a different error.
- Existing tests call `BuildApp` with `--environment Testing` and a temporary database path. Each will now create a `keys` folder in that temporary folder, which is fine; make sure none writes into the working folder or content root.
- `.gitignore` already has `*.db`; add `keys/`. `.gitignore` is not a guardrail file.
- Follow CLAUDE.md: PascalCase sentence test names, blank lines between arrange, act and assert, `TimeProvider` for the time, hand-written fakes, and no change to how authentication is tested.
- Do not edit `deploy/`, the `Dockerfile` or the architecture tests.
