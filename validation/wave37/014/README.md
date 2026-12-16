# Wave 37 / 014 — ItemRules parity check

Compared `M2Engine/ItemRules.pas`, its directly owned `TRulesActionItem` and
`TAcutionItemPricesLime` declarations in `Common/Grobal2.pas`, and
`staged/M2Engine/ItemRules.cs`. The focused Release check uses a fake host and
temporary `ItemRuleList.txt` data only.

Two observable mismatches were corrected in the C# unit:

- `LoadFromFile` now applies Delphi `Trim` to the flag section before splitting
  on ASCII spaces. Repeated tab padding after an item name had otherwise become
  part of flag zero and changed the loaded policy.
- `GetEx` now takes its prices parameter by `ref`. Pascal declares a `var`
  parameter and leaves its incoming value unchanged when the item is missing or
  the flag index is outside 0..40. A successful item lookup still copies the
  prices even when the selected flag is false.

Run the focused Release check with:

```powershell
dotnet run --project validation/wave37/014/ItemRules.Check.csproj --configuration Release -p:NuGetAudit=false
```

It checks Delphi whitespace trimming, duplicate suppression, sorted insertion,
`Find`, `Get`, `GetEx`, deletion and clearing, all five min/max price pairs,
101-byte auction records, little-endian bounds, and the save/send CRC boundary.
The host uses Latin-1 for deterministic test bytes and an identity compression
stub. It does not test Delphi's live zlib/CRC implementations or real item data.

Integration remains incomplete. `Foundation.csproj` compiles the staged unit,
but the staged M2Engine sources contain no `IItemRulesHost` implementation,
`ItemRules` construction, or gameplay call sites. The Delphi side is wired into
`M2Share.g_ItemRules`, created and loaded by `svMain`, and queried throughout
M2Engine, including `ObjPlayer.GetEx`. Thus this check validates the candidate
unit in isolation and does not show that C# gameplay consumes it.
