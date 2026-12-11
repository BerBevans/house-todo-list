Status: blocked: awaiting answer

Done: `EmailCookie` (cookie name, email check, read and write), `SignInPages` (`/`, `/switch`, `POST /sign-in`) wired into `LocalIssuerApp`, `LocalIssuerHost` helpers (client without redirects or cookies, cookie GET, form POST), tests for every scenario in `LocalIssuerSignInTests`, and the `/` and `/switch` entries swapped in `LocalIssuerTests`.

Stuck: the build fails with Sonar S2092 ("Set the 'Secure' flag on this cookie") at `EmailCookie.Write`, because the spec requires no Secure flag (the stub is served over plain HTTP on loopback). The only fix I know is a `#pragma warning disable S2092`, which a hook refuses. I have not got a green `factory test` yet, so the new tests have never run. The other analyser error (ASP0016 on the `/sign-in` handler) is fixed.

Next: once the owner says how to treat S2092 (see the comment), apply it, run `factory test`, fix anything the new tests show, check `factory lines`, then finish as `done`.
