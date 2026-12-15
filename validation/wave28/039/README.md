# Wave 28 task 039

Compared `staged/M2Engine/Forms/fTxtEditor.cs` with `M2Engine/Forms/fTxtEditor.pas`.
Delphi sets the editor's `Modified` flag only when comment or uncomment processing changes a line. The C# port previously set it after every invocation, including an already-commented line and a comment-only line with no non-whitespace content.

`NoteSelectionModified.Check.csproj` invokes the real editor context-menu handlers and checks both no-op and text-changing cases. Run it with:

```powershell
dotnet run --project validation/wave28/039/NoteSelectionModified.Check.csproj -c Release
```
