# Wave 35 / 014 — VMProtectSDK ABI declarations

Compared the Delphi declarations in `M2Engine/VMProtectSDK.pas` with the staged managed declarations in `staged/M2Engine/VMProtectSDK.cs`.

The Delphi interface exposes 22 functions. The C# file declares those entry points for Win32, Win64, and macOS, with the source calling convention and library/export names. The check also validates the packed licensing record size and field offsets, plus the one-byte Delphi `Boolean` marshalling metadata.

Run the Release check from `CSharpPort`:

```powershell
dotnet run --project validation/wave35/014/VMProtectAbi.Check.csproj -c Release -p:NuGetAudit=false
```

The check uses reflection and managed layout APIs only. It does not invoke a P/Invoke declaration, load VMProtect DLLs, decrypt strings, inspect licensing state, or apply executable protection. The result establishes declaration and layout parity for the inspected ABI. It does not validate behavior against a vendor binary or confirm any commercial SDK licensing status.
