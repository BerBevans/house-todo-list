Status: blocked: awaiting answer

Done: the holding-page branch (`HoldingPageBranch` in `Program.cs`) and its tests are written. I fixed the CA2000/CA5399 errors in `AccessApp.cs` by keeping the handler in a field with `CheckCertificateRevocationList = true` and disposing it.

Not verified: `factory test` now fails at restore, before any compile. NU1903 (warning as error): `Microsoft.Bcl.Cryptography` 10.0.2 has a known high severity vulnerability (GHSA-jhxf-6qff-p2jg), pulled in transitively. I haven't changed any package files; the owner must pin a patched version in `Directory.Packages.props`.

Next: after that, run `factory test` and `factory lines`, then write `pr.md` and finish as done.
