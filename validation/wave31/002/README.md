# Wave 31 / 002 — Castle default rules parity

Compared `staged/M2Engine/Castle.cs` `CastleRules` defaults with the defaults in `M2Engine/M2Share.pas`.

The C# rules previously defaulted to a daily income cap of 1,000,000, a treasury cap of 2,000,000,000, and a seven-day war-scheduling offset. Delphi `M2Share.pas` initializes these values as `nCastleOneDayGold = 2,000,000`, `nCastleGoldMax = 10,000,000`, and `nStartCastleWarDays = 4`. The C# defaults now match those source values. Other castle timing defaults were checked as well.

Run the isolated Release check from `CSharpPort` with:

```powershell
dotnet run --project validation/wave31/002/CastleDefaults.Check.csproj --configuration Release -p:NuGetAudit=false
```

The check validates the C# defaults and confirms the matching Delphi initializer entries in `M2Engine/M2Share.pas`.
