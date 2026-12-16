# Wave 36 / 001 — ConfigMerchant integer formatting

Reviewed the implemented `ConfigMerchantForm` serialization and merchant-list projection against `M2Engine/Forms/ConfigMerchant.pas` and its DFM. The Delphi source uses `IntToStr` for coordinates, direction, appearance, move interval, price rate, and item-type entries. Delphi `IntToStr` emits locale-independent ASCII digits and signs. The C# candidate used current-culture formatting at these boundaries, which can emit a locale-specific sign under cultures such as `fa-IR`.

The C# candidate now formats those integer fields with `InvariantCulture`. The focused Release check changes both current cultures to `fa-IR`, then verifies displayed merchant coordinates, generated script numeric rows, and the exact persisted tab-delimited `Merchant.txt` row. It anchors its scope to the Pascal `IntToStr` calls and uses a fake merchant host plus a temporary directory.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave36/001/MerchantInvariantFormatting.Check.csproj -c Release -p:NuGetAudit=false
```

The existing merchant-form list-refresh, search-policy, and manifest 044 Release checks also pass. This is a slice-level formatting correction. The managed form intentionally uses a reflowed layout and does not reproduce the original DFM's exact window dimensions or control geometry. The live merchant engine state and script runtime remain host responsibilities.
