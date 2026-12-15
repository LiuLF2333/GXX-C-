# Wave 13 manifest 007

This strict Release check compiles the five staged candidates assigned by
`validation/wave11/audit-assignments.json` task `007` and exercises the confirmed
grid hit-test edge behavior.

`Client-HGE/DxComponent/DxComponents.pas:1007-1011` defines `PointInRect` with
inclusive right and bottom comparisons. `DxImageGrid.pas:130-145` delegates its
visible-rectangle hit test to that helper, so the managed `DxGridRect.Contains`
must preserve inclusive edges. The check asserts both edges and rejection just
beyond them.

`DxImageProgress.pas:368-399` also shows `TDxImageProgress.Assign` copying the
inherited control flags, alignment/reference settings, `AutoSize`, background,
`ImageIndex`, and `BorderColor`. The staged control delegates those inherited
fields to its host, so its `Assign` path now invokes the host copy contract; the
check asserts this dispatch as well as geometry copying.

Run with:

```powershell
dotnet run --project validation/wave13/manifest_007/Manifest007.Check.csproj -c Release
```
