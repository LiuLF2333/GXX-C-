# Wave 37 / 022 — HTTPService integer parsing

Compared numeric input handling in `staged/M2Engine/HTTPService.cs` with the `StrToIntDef` calls in `M2Engine/HTTPService.pas`. The staged parser accepted broad .NET trimming, which also removed trailing spaces and tabs that Delphi's `StrToIntDef` rejects. It also omitted the Delphi `$`, `0x`, and `x` hexadecimal forms in route and field values.

The parser now skips leading ordinary spaces, rejects trailing whitespace and malformed/overflowing decimal or hexadecimal values, and accepts the source-compatible signed hexadecimal forms with 32-bit wraparound. This affects `Type`, payment fields, online-list filters, and other integer parameters that share the helper.

The focused Release check uses an in-process fake listener and host. It exercises valid and invalid route values plus signed hexadecimal payment parsing, and reads the Pascal unit as a source anchor. It performs no network requests, database calls, or native loads.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave37/022/HttpServiceIntegerParsing.Check.csproj -c Release -p:NuGetAudit=false
```

This corrects the parser behavior within the implemented HTTP route slice. It does not validate an Indy-compatible listener or the live M2 runtime adapter.
