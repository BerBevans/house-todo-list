Status: blocked: awaiting answer

Done: replaced the `PipelineStart` holder with a holding-page branch (`HoldingPageBranch` in `Program.cs`) passed to `MembershipGate` as a `RequestDelegate`. The tests now assert no `Location` header, cover `/nope` for a non-member, and check the phone rules (status, text, `body` font-size rule, `.signout` rule with `min-height: 44px`). `AccessApp` now builds its client with redirects off.

Not working yet: `factory test` fails to build the unit tests. `AccessApp.cs` line 36 gets CA2000 and CA5399 for `new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })`. The fix I was about to make: keep the handler in a field with `CheckCertificateRevocationList = true`, and dispose it in `Dispose`.

Stopped because the command guard hook failed closed on my `sed` command (ENAMETOOLONG on its path check) and told me to stop rather than find another way. Then run `factory test`, check `factory lines`, and write `pr.md`.
