Status: paused: work in progress

All eleven scenarios are built and tested (`factory test` passes: 5 architecture, 15 integration, 31 unit), but the change is 434 changed lines, over the 380 stop.

Done: Core `Member`, `MemberRole`, `ConfiguredMember`, `IMemberRepository`, `MemberSeeder` (validation and adding only); Adapters `Members` mapping (NOCASE email, unique per house, role as text), `MemberRepository`, `CreateMembers` migration; `Program.SeedMembers` (Production with none refuses to start; invalid configuration logged and thrown); unit and integration tests.

Left: nothing functional. Needs a decision on splitting, or the owner accepting the size. Not done: the `deploy/compose.yaml` change for the owner (pass `Members__N__Email` and `Members__N__Role`).
