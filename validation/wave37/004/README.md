# Wave 37 task 004 — CastleManage

Compared the staged form with `M2Engine/Forms/CastleManage.pas` and its DFM. The form's list, guard, attacker, save, war, and timer paths follow the Delphi handlers in this slice. The DFM leaves `ButtonSave.Enabled` at its default, which is enabled. The staged constructor had explicitly disabled it before `Open`; it now follows the DFM default. `Open` continues to enable it as the Delphi handler does.

The focused check links the staged form and copies the Delphi source/resource for the DFM default assertion. It uses in-memory fake castle, guild, attacker, and host objects. It does not load production configuration, access a database, or start server services or plugins.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave37/004/CastleManage.Check.csproj -c Release
```

This checks the implemented behavior in isolation. It does not validate the live host adapter, database persistence, server-side war behavior, or full visual parity with VCL.
