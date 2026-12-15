# Manifest 012 checks

`Manifest012.Check.csproj` compiles the four staged candidates assigned to Wave 11 manifest task 012 and exercises their source-backed behavior in Release with warnings treated as errors. The unassigned encrypted `GlobalString-加密前备份.pas` is checked as an inventory-only source because the assignment has no C# candidate for it.

The checks pin the MirReturn boss and monster name-list rules and file text, the Mirs MP edit event's actual Pascal assignment (including its write to `CheckHpPercents`), all 414 current `GlobalString` resource-string values, and HeroWindows' inherited constructor/destructor ordering. The Mirs MP event intentionally retains the source's existing target field; the audit found no C# discrepancy there to correct.

Wave 12 validation sources do not mention these units. Wave 13's other completed manifest projects also do not cover task 012; earlier targeted checks exist for MirReturn settings, Mirs dialog settings, HeroWindows, and GlobalString. This project binds all five task-012 assignment rows to the strict Wave 13 run and validates every available candidate.

These staged classes are scoped slices with host interfaces for client UI, game state, and I/O. The checks establish the behaviors present in those slices; they do not claim a full port of the very large MirReturn form, the Mirs form's external UI/runtime integrations, or the inherited serial-window UI. The encrypted backup source remains a scope gap because no staged candidate is assigned.

Run from the repository root:

```powershell
dotnet run --project .\GameOfGeeM2\CSharpPort\validation\wave13\manifest_012\Manifest012.Check.csproj --configuration Release -p:TreatWarningsAsErrors=true
```
