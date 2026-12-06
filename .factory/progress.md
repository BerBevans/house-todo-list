Status: paused: work in progress

All eleven scenarios are built and tested, and `factory build` and `factory test` pass, but the change is 332 changed lines (limit 300, stop at 280), so I stopped as too-big.

Done (commit "Add house storage: DbContext, first migration, startup migrate and seed"):
- Core: `House` record and `IHouseRepository`.
- Adapters: `HouseTodoListDbContext`, `HouseRepository`, `DesignTimeDbContextFactory`, `StorageExtensions` (`AddStorage`, `MigrateAndSeedStorageAsync`), the `CreateHouses` migration.
- Web: `Program.BuildApp` calls both extensions; `appsettings.Production.json` and `appsettings.Development.json`; `*.db` in `.gitignore`.
- Placeholders for Core and Adapters deleted, along with their tests.
- Tests: `StorageTests` (integration) and updated `ProgramTests` (unit).

Left: nothing functional. The branch needs splitting or trimming to get under 300 lines (largest: `StorageTests.cs` 122, `StorageExtensions.cs` 56, the migration 29, `ProgramTests.cs` 26).
