# Event ID compatibility checks

Run from the repository root with .NET 10. No game installation, copied project, external NuGet feed, Workshop content or save is required.

```sh
dotnet run --project tools/EventCompatibilityTests/EventCompatibilityTests.csproj
dotnet run --project tools/UpdateTests.csproj
```

- `LogicTests.cs` and `RegistryTests.cs` exercise the production planner, reference rules, version 1 registry and generation cleanup. All disk fixtures are newly generated in temporary directories. A directory at the backup path forces a real replacement failure. The symlink safety check requires permission to create a directory symlink.
- `ProviderTests.cs` runs enabled, disabled, damaged registry, marker failure, failed replacement and standalone coexistence cases with fresh static state. It links the UP loader prefix, startup service, CFG provider, hotkey polling and dispatcher directly. `SyntheticHost.cs` supplies the game types, a simulated first-wins merge, keyboard state, MapExtend bridge and other host dependencies. The bridge calls the production MapFloorCompatibilityService to check multi-source merging before F9, blocked mixed edits, retries and frozen map condition references. It never loads Unity or reads a real Mod.
- An edit between the two loader calls must be detected at the first simulated F9. Unrelated edits must preserve event order, aliases and the registry. A batch that touches a mapped record or requires a new mapping must report a restart before writing any live CFG.

The legacy CrossOver scripts and `RuntimeCompatQA.cs` are historical integration tooling. They are outside the above commands. The driver calls the CFG provider directly after manually setting loader state. It cannot verify physical F9, and earlier results for runtime reallocation/index rebuilds do not apply to this revision.
