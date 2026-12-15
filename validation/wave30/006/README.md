# Wave 30 / 006 — ClientBuff parity check

Compared `staged/Client-HGE/ClientBuff.cs` with `Client-HGE/ClientBuff.pas`.

Result: no code change required. The Delphi unit declares `TClientBuffList` with exactly two mutable `Integer` fields, `m_nButtonTop` and `m_nClientBuffTop`, and contains no implementation logic. The C# projection preserves both public mutable `int` fields and default zero initialization semantics.

Validation: `dotnet run --project validation/wave30/006/ClientBuffParity.csproj --configuration Release -p:RestoreIgnoreFailedSources=true` passed (`ClientBuff parity OK`). The check asserts the two default values are zero and that both fields remain mutable.

Source: `E:/GxxSource/GameOfGeeM2/Client-HGE/ClientBuff.pas`
Target: `staged/Client-HGE/ClientBuff.cs`
