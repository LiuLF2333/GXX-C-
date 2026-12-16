# Wave 36 / 004 — Custom NPC batch integer ranges

This check compares the custom-NPC batch controls with `uFrmCustomNpc.dfm` and the packed action fields declared by Delphi. The HP start index and batch inputs allow values up to 2,100,000,000, while the direction count is limited to 1 through 8. Delphi range checking is disabled, so assignments into `SmallInt` and `Word` fields retain their low bits. Index arithmetic also wraps as a 32-bit integer.

The staged form now preserves those input ranges, performs explicit unchecked narrowing for packed fields, and uses unchecked arithmetic for calculated indexes. The check project enables checked arithmetic to ensure these compatibility cases remain explicit.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave36/004/CustomNpcBatchWordBoundary.Check.csproj
```

The check uses a fake editor service and in-memory configuration. It does not connect to a game service or modify production configuration.
