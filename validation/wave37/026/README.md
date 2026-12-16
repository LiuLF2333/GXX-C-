# Wave 37 / 026 — hero-magic persistence failure boundaries

Independently rechecked `staged/M2Engine/uCustomHeroMagic.cs` against `M2Engine/uCustomHeroMagic.pas`, following the collection and persistence coverage in Waves 33/023 and 35/024. Those checks already cover the default table, insertion order, identity-based removal, repeat-load behavior, custom field names, and Delphi's duplicate `TargetHPCheckType` write. This follow-up concentrates on exceptional file-operation paths.

The Delphi loader frees its INI object in `finally`, leaves earlier appended entries in the manager if a later read fails, propagates the exception, and does not reach default-skill registration after that exception. The C# `using` scope and statement order preserve the same visible behavior. Save creates a missing environment directory before opening the INI. A directory-creation exception propagates before INI writes, while completed saves reset each visited item's change flag.

The isolated Release validator uses a memory-backed INI and fake host. It checks these source anchors and failure paths without opening the real environment directory or changing production code.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave37/026/HeroMagicFailureBoundaries.Check.csproj -c Release -p:NuGetAudit=false
```

This does not extend the prior host-integration boundary. The staged manager still depends on an injected skill catalog and INI adapter. It does not establish gameplay use of hero-magic conditions or live configuration compatibility.
