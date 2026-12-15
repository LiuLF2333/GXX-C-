# Wave 30 `clEvent` file-index parity

The Delphi custom-effect `Run` methods accept `FFileIndex = -1` when the effect-image list has zero entries. `TCustomEffectEvent` uses that value to select its monster-appearance image fallback. The C# range check previously rejected the sentinel whenever `EffectImageCount` was zero, so the animation never advanced.

This focused check links `clEvent.cs` directly, treats compiler warnings as errors, and verifies the zero-entry boundary for both custom event types. It also anchors the guards to the two Delphi `Run` conditions.

Run it in strict Release mode with:

```powershell
dotnet run --project GameOfGeeM2\CSharpPort\validation\wave30\004\ClEventFileIndexParity.Check.csproj -c Release
```
