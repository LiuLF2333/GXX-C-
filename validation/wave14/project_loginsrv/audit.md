# Wave 14 LoginSrv project integration audit

Scope: `LoginSrv.Port.csproj` compile items versus `LoginSrv.dproj` and the LoginGate units selected by the C# port. No staged or Pascal production source was changed.

- The Delphi LoginSrv project references its 16 LoginSrv units plus seven shared Common units. The staged LoginSrv root wildcard covers their staged equivalents and also picks up `uFrmDataManager.cs`, which has no `DCCReference` in `LoginSrv.dproj`; this audit did not change that pre-existing wildcard. The staged RecoveredSlices wildcard is already present.
- `Wave8_073_EditUserInfoDelphiTextPolicy.cs` is already explicitly compiled. It is used from staged `EditUserInfo.cs` and `FrmFindId.cs`; this confirms the previously added Wave8_073 project integration.
- `MonSoc.pas` declares `MonSocketClientError`; staged `MonSoc.cs` contains the corresponding behavior, and `Wave8_030_MonSocClientErrorPolicy.cs` is the ready, separately verified error-code-before-close policy for it. It was missing from the explicit recovered-handler compile items, so it is now included.
- `MasSock.cs` imports the staged LoginGate namespace and calls its `EDcode.DecodeString`, matching `LoginGate.dproj`’s `EDcode.pas` reference. Other current LoginGate compile items were left as-is; this audit found no missing LoginGate helper required by the staged LoginSrv sources.

Validation run from `GameOfGeeM2/CSharpPort`:

- `dotnet build LoginSrv.Port.csproj -c Release -warnaserror` — passed, 0 warnings, 0 errors.
- `dotnet run --project validation/wave8/030/Wave8_030.Check.csproj -c Release` — passed: the code is cleared before close and remains cleared if close throws.
- `dotnet run --project validation/wave8/073/Wave8_073.Check.csproj -c Release` — passed.
