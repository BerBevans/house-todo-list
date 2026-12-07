Status: paused: work in progress

All ten scenarios are built and tested; `factory test` passes (52 unit, 15 integration, 5 architecture). The change is 428 changed lines by `factory lines`, over the 380 stop line (and the 400 limit), so I stopped as too-big rather than trim the tests.

Built: `src/HouseTodoList.Web/AccessAuthentication.cs` (JwtBearer reading `Cf-Access-Jwt-Assertion`, JWKS fetched through a named HttpClient and ConfigurationManager, email required, fallback policy, settings checked at startup), `Program.BuildApp` with an optional `configureServices` hook, `tests/HouseTodoList.TestIssuer` (StubIssuer), `AccessApp` test host, `AccessAuthenticationTests`, and the existing `ProgramTests` given the three settings. WebPlaceholder and PlaceholderTests are deleted.

Left: bring the change under the limit, for example by compacting the tests into theories (the five bad-token facts, the three ignored-source facts) or splitting as proposed in the comment.
