Status: blocked: awaiting answer

Nothing is built yet. I read the spec, ARCHITECTURE.md, `StubIssuer`, Web's `Program.cs` and the unit test project, and checked that #4's `HouseTodoList.TestIssuer` is present.

My first command created `tests/HouseTodoList.StubIssuer` (project file, `TokenSigner`, `LocalIssuerApp`), added it to `HouseTodoList.slnx`, and used `sed` to add a `ProjectReference` to it in `HouseTodoList.UnitTests.csproj`. The PreToolUse hook refused it, saying a `ProjectReference` to a file not named `.csproj` is a build setting only `Directory.Build.props` may set. The reference was to a `.csproj` file, so this looks like a false positive from the hook's pattern. Nothing from that command ran.

Next, once the owner answers: create the project as planned (`TokenSigner` with a 5-minute lifetime, `LocalIssuerApp.BuildApp` defaulting to `http://127.0.0.1:5100` unless a urls setting is given, one shared `StubIssuer`, `GET /cdn-cgi/access/certs` only), add it to the solution and to the unit test project's references, write the tests for scenarios 1 to 9, and commit the generated `packages.lock.json`.
