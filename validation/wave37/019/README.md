# Wave 37 / 019 — M2Definition enum storage and declaration coverage

Compared the enum declarations represented by `staged/M2Engine/M2Definition.cs` with `M2Engine/M2Definition.pas` and `M2Server.cfg`. The M2Server configuration uses Delphi's `-$Z1` option. Each represented Delphi enum has fewer than 256 values, so its storage is one byte. The C# port had explicit byte backing for `TVarType` and `TVarAttr`, while the other represented enums used C#'s default four-byte `int` backing. The corresponding enum types now use `byte`. `TObjGame` is declared in the existing `ObjGame.cs` unit and consumes the shared enum from `M2Definition.pas`; its existing declaration now has byte backing rather than duplicating the type in `M2Definition.cs`.

The focused Release validator checks byte backing, enum names, source order and ordinals against the Pascal declarations and project setting. For `TObjGame`, it also anchors the consuming field in `ObjGame.pas`. It guards the existing constant values and explicit record sizes. It compiles only the two staged units under review, reads Delphi source as a validation anchor, and does not load native code or contact services.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave37/019/M2DefinitionEnumWidth.Check.csproj -c Release -p:NuGetAudit=false
```

This task covers enum storage and declaration coverage only. `M2Definition.pas` declares many records containing Delphi strings, pointers, `TList`, VCL objects, and host-owned state. They are not represented by ABI-compatible managed layouts here and remain outside this slice. The change does not claim full `M2Definition` migration or engine integration.
