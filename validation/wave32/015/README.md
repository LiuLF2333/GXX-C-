# ObjMon2 TStickMonster base Run validation

This isolated Release check verifies that `TStickMonster.Run` invokes the base
runtime once after a successful attack and once on an ordinary non-moving path.

Run from the CSharpPort root with:

```powershell
dotnet run --project validation/wave32/015/ObjMon2StickMonsterBaseRun.Check.csproj --configuration Release
```
