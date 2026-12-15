# LoginGate profile INI compatibility

This strict Release check exercises the staged `WindowsProfileIniFile` adapter
against the Delphi `TIniFile` contract: invariant integer persistence, signed
round-trips, integer-backed booleans, malformed-value defaults, and a non-English
current culture. It intentionally excludes ClientBass/BASS projects.

```powershell
dotnet run --project GameOfGeeM2/CSharpPort/validation/wave21/login_gate_ini/LoginGate.Ini.Check.csproj -c Release --no-restore
```
