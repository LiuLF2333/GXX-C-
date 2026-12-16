# Wave 35 / 019 — User shop view

Compared the implemented form slice in `staged/M2Engine/Forms/uFrmUserShopView.cs` with `M2Engine/Forms/uFrmUserShopView.pas` and its `.dfm` layout.

The selected list order, first-match user search, selection and deselection state, duplicate-name check ordering, forbidden-name gate, confirmation, rename callback, visible row update, message text, date rendering, and fixed form dimensions are already covered by the existing `validation/user_shop_view/Program.cs` behavior test and `validation/wave13/manifest_052/Program.cs` source/layout checks. I found no source-backed production difference in the current C# form slice, so no production code was changed.

The existing `validation/user_shop_view/UserShopView.Check.csproj` does not compile `Wave8_065_UserShopViewDelphiTextPolicy.cs`, which the form references. Running that project directly therefore fails with CS0103. The isolated project here includes the missing helper explicitly and reuses its focused program.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave35/019/UserShopView.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave8/065/Wave8_065.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_052/Manifest052.Check.csproj -c Release -p:NuGetAudit=false
```

This check covers the staged WinForms adapter and its fake host. It does not connect a live data backend or show that the remaining Delphi form units have been migrated.
