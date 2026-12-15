# Wave 14 — MemoryModule project audit

## Scope and result

Audited `MemoryModule.Port.csproj` against `Common/MemoryModule.pas`, `Common/MemoryModuleDef.pas`, `M2Engine/MemoryModuleEx.pas`, and existing staged candidates. The project already explicitly compiles the translated API facade and definitions plus its required PE32 backend. No additional staged source file is a direct, supported compile dependency for these Delphi units, so the project file remains unchanged.

## Project items and candidate review

- `staged/Common/MemoryModuleDef.cs` maps declarations from `Common/MemoryModuleDef.pas`.
- `staged/Common/MemoryModule.cs` implements the checked bounded-buffer compatibility layer for `Common/MemoryModule.pas`.
- `staged/M2Engine/MemoryModuleEx.cs` is the compatibility facade for `M2Engine/MemoryModuleEx.pas` and calls `MemoryModuleLoader`.
- `staged/Client-HGE/Bass/DLLLoader.cs` is the direct implementation backend used by `MemoryModule.cs`.
- `staged/Client-HGE/Bass/Bass.cs` is already listed as a standalone legacy API candidate in this project, but DLLLoader and the three audited MemoryModule units do not depend on it. `staged/Client-HGE/Bass/BassDllFiles.cs` is not included; it carries an unrelated payload and is not a dependency of DLLLoader. The existing Bass.cs project item is retained; no Bass files need to be added for MemoryModule.
- `staged/M2Engine/RecoveredSlices/Wave6MemoryModulePolicy.cs` is a standalone helper separately covered by the wave6/040 check; neither MemoryModule facade references it, so it is not a project item.

The explicit project includes the four direct staged sources above (the Common pair, DLLLoader, and MemoryModuleEx), plus the existing standalone `Bass.cs` item. No additional direct project items or transitive source project references are required for this focused assembly.

## Unported boundary

This project is a bounded-buffer compatibility port, not a behavior-identical Delphi loader. `MemoryModuleEx.pas` accepts an unbounded raw pointer; staged APIs intentionally require a byte array or bounded memory. The staged backend supports PE32/I386 on Windows x86 only; it does not implement the Delphi x64/DIR64 path, TLS callbacks in the Delphi loaders, suppression of attach/detach entry-point calls, or unnamed ordinal lookup. `MemoryModuleEx.cs` and `MemoryModule.cs` document and reject unsupported no-attach/no-detach cases; unnamed ordinals remain unavailable through the current named-export backend. The independent Bass payload/API candidates remain outside this project. No Pascal, third-party, or staged source behavior was changed.

## Validation

Strict Release build (isolated output/intermediate directories):

```powershell
dotnet build GameOfGeeM2/CSharpPort/MemoryModule.Port.csproj --configuration Release -p:TreatWarningsAsErrors=true -p:BaseIntermediateOutputPath=validation/wave14/project_memmodule/obj/ -p:BaseOutputPath=validation/wave14/project_memmodule/bin/
```

Passed with 0 warnings and 0 errors. The first `--no-restore` attempt using a fresh isolated intermediate directory failed because that directory had no NuGet assets file; rerunning with restore succeeded. This was a validation setup issue, not a source/project compile failure.


