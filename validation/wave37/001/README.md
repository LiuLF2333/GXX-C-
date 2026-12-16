# Wave 37 / 001 — PowerBase64 source parity

Compared `staged/M2Engine/PowerBase64.cs` with `M2Engine/PowerBase64.pas`. The Pascal `XOR_encrypt` indexes `BASE_CIPHER` through `CIPHER_INDEX` for each byte. The C# `Cipher` constant already contains that indexed sequence, so no production change was justified. An initial review incorrectly changed the array to a different sequence. Independent source re-evaluation caught the error before the wave was committed, and the production array has been restored.

The focused Release validator links only the staged codec and uses the Pascal source as a read-only anchor. It parses the Delphi source arrays, computes the indexed XOR sequence, checks it against an independent fixed vector and the C# method, then verifies the custom-alphabet encrypted-zero vector, decryption and undersized-buffer behavior, little-endian quartet order, both source padding forms, and rejection of non-ASCII input. It uses in-memory byte buffers and does not connect to services or load native code.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave37/001/PowerBase64.Check.csproj -c Release -p:NuGetAudit=false
```

The repository search found no current staged C# callers of `PowerBase64`. This validation records codec parity for the existing slice. It does not expand caller integration.
