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

The first command creates the certificate. The second asks the system to trust it.

On Linux, `dotnet dev-certs https --trust` adds the certificate to .NET's own per-user trust store, and that is all the app's key fetch needs. The command also prints a note about `SSL_CERT_DIR` and "There was an error trusting the HTTPS developer certificate". That concerns OpenSSL tools such as `curl` and browser certificate stores, which this setup doesn't need because the browser uses plain HTTP, so you can ignore the error. The same applies on WSL. This was tested on WSL Ubuntu with SDK 10.0.405. For the other trust routes, see https://aka.ms/dev-certs-trust.

### Make yourself a member

No file in the repo lists a member, so you add yourself. The app reads its members at start-up, so adding one afterwards needs a restart. Either on the command line, from `src/HouseTodoList.Web`, when starting the app:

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
