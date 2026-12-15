# Wave 30 / 009 — ClMain lifecycle parity

Compared `staged/Client-HGE/ClMain20230516.cs` with `Client-HGE/ClMain20230516.pas`.

Delphi's `FormCloseQuery` includes `Timer1.Enabled` in its playing-client guard only when `TESTMODE = 0`. Debug and custom builds omit that condition. `ClientExitCoordinator` now exposes this build choice as `requireMainTimerEnabled`, which defaults to `true` to preserve existing call-site behavior. Debug/custom adapters can pass `false`.

Validation: `dotnet run --project validation/wave30/009/ClMainLifecycleParity.csproj --configuration Release -p:RestoreIgnoreFailedSources=true` checks both guard variants and their close ordering.

Source: `E:/GxxSource/GameOfGeeM2/Client-HGE/ClMain20230516.pas`
Target: `staged/Client-HGE/ClMain20230516.cs`
