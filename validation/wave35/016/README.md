# Wave 35 / 016 — Mission NPC caption trimming

Compared the `ButtonMissionNpcAddClick` handler in `M2Engine/Forms/ConfigMissionNpcPage.pas` with `MissionNpcPageEditorState.Add` in the staged C# form.

The edit field is trimmed in both implementations. The C# version used `string.Trim()`, which removes a wider Unicode whitespace set than Delphi `System.SysUtils.Trim`. A temporary Delphi 37.0 Win32 probe confirmed that spaces and ASCII control characters through U+0020 are trimmed, while non-ASCII whitespace such as NBSP (U+00A0) and ideographic space (U+3000) is preserved. The C# port now applies the same U+0000–U+0020 boundary trim.

The focused Release check source-anchors the Delphi call and verifies both the Unicode whitespace and ASCII-control cases. Run it from `CSharpPort` with:

```powershell
dotnet run --project validation/wave35/016/ConfigMissionNpcTrim.Check.csproj -c Release -p:NuGetAudit=false
```

The existing mission-page behavior, save-failure, and task-044 manifest checks were also run. This review covers the caption-add text boundary and does not claim full dialog integration beyond the staged form slice.
