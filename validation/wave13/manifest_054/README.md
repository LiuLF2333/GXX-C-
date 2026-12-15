# Wave 13 manifest task 054

Run the strict Release validator with:

```powershell
dotnet run --project validation/wave13/manifest_054/Manifest054.Check.csproj -c Release
```

The project compiles all five staged candidates assigned by `validation/wave11/audit-assignments.json`: `GroupItems.cs`, `Guild.cs`, `HandleCommands.cs`, `HandleNpcCmds.cs`, and `HTTPService.cs`. It also checks the corresponding Delphi source contracts and the recovered helper policies needed by the candidates.

The behavior checks exercise group loading/matching/rate calculations, guild membership and persistence rules, command tokenization, NPC condition/action dispatch, and the HTTP request/routes through host fakes. The directly supported fixes in this assignment align guild setup/member callbacks and rank updates with `Guild.pas`, preserve the documented guild rank parsing/default behavior, and trim pipe-delimited group names like Delphi's `TrimStringList`.

`HandleCommands.pas` and `HandleNpcCmds.pas` are large server units whose built-in command bodies and world-dependent condition/action handlers remain represented by host interfaces in these staged slices. This validator covers their parser/dispatch seams and compiles the assigned candidates; complete game-runtime integration and every command handler remain outside this isolated assignment. HTTP server hosting and group INI operations also remain host adapter responsibilities.
