# Wave13 manifest task 083

Run the strict Windows-targeted validator with:

```powershell
dotnet run --project validation/wave13/manifest_083/Manifest083.Check.csproj -c Release
```

The Release build treats warnings as errors. It checks task 083's exact wave11 source/candidate inventory and Delphi-backed contracts for all seven candidate paths. Project references compile the SelGate alternatives and the LoginGate alternatives already exercised by task 032; the assigned WinHttp and verification-code candidates are compiled directly here.

`RunGate-NewIOCP2/VerifyCodeUtils.pas` and `LoginSrv/VerifyCodeUtils.pas` differ in whether `DrawNoise` suppresses the background noise. The audit assigns the same C# file to both Delphi sources, so this check keeps that shared-source difference explicit and leaves the candidate behavior unchanged. The Delphi wave loop also visits `y = Height`; the validator checks only valid managed bitmap rows and does not reproduce an out-of-bounds pixel access.
