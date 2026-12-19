# house-todo-list

A small app for one house to share its jobs.

## Running it locally

The app only accepts a signed token from Cloudflare Access. Locally, a stub issuer stands in for Access: you pick an email at the stub, and it forwards your requests to the app with a token for that email. The app checks the token exactly as it does in production. There is no setting that skips authentication.

### One-time certificate setup

The app fetches the stub's signing keys over HTTPS and never over plain HTTP, so the stub serves them with the ASP.NET Core development certificate. Create and trust it once:

```
dotnet dev-certs https
dotnet dev-certs https --trust
```

The first command creates the certificate. The second asks the system to trust it. On Windows and macOS that works. On Ubuntu, `--trust` doesn't add the certificate to the system or browser trust stores, so follow Microsoft's documented route for trusting the development certificate on Linux (see "Trust the certificate on Linux" in the ASP.NET Core documentation for `dev-certs`). That route is documented, not tested here. It applies on WSL too, which is Ubuntu from the app's point of view: trust the certificate inside the WSL distribution, because the app runs there. Only the app's key fetch uses this certificate, so your browser doesn't need to trust it.

### Make yourself a member

No file in the repo lists a member, so you add yourself. Either on the command line, when starting the app:

```
dotnet run -- --Members:0:Email=you@example.com --Members:0:Role=Owner
```

or once, with user secrets, from the Web project folder:

```
dotnet user-secrets set "Members:0:Email" "you@example.com"
dotnet user-secrets set "Members:0:Role" "Owner"
```

### Start the app and the stub

In `src/HouseTodoList.Web`, start the app. It uses its only launch profile, `HouseTodoList.Web`, so it runs in the Development environment at `http://127.0.0.1:5200`:

```
dotnet run
```

Then, from the repo root, in another terminal, start the stub:

```
dotnet run --project tests/HouseTodoList.StubIssuer
```

Browse to `http://127.0.0.1:5100`, which needs no certificate, and choose your email. Only the app's key fetch uses HTTPS, to `https://localhost:5101`.

To sign in as someone else, go to `http://127.0.0.1:5100/switch` and choose another email.
