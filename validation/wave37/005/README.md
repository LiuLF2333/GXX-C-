# Wave 37 task 005 — ItemEffects

This focused Release validator exercises `staged/M2Engine/ItemEffects.cs` against the 42-column mapping and collection behavior in `M2Engine/ItemEffects.pas`. Its description case covers the final `GetValidStr3` call, which consumes one delimiter and leaves any further text, including leading whitespace, in `EffectDesc`.

Run from the `CSharpPort` directory with

```powershell
dotnet run --project validation/wave37/005/ItemEffects.Check.csproj -c Release
```

The validator uses a temporary local directory and explicit UTF-8 encoding. It does not load services, native libraries, or project audits.
