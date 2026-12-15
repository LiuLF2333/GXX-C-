# Wave 31 / 011 — ItemRules parity audit

Compared `M2Engine/ItemRules.pas` with `staged/M2Engine/ItemRules.cs`. No
externally observable source-backed mismatch was found in the requested
arithmetic, short-circuiting, defaults, or validation behavior.

The Delphi `Compare` method subtracts two standard-item indices, while C# uses
`Int32.CompareTo`. Standard-item indices enter the rule table only after
`GetStandardItemIndex` returns a nonnegative valid table index, so subtraction
cannot overflow for reachable stored keys. Negative and out-of-range lookup
requests return `false` in both implementations, and the differing internal
insertion slot is not exposed. `Search` also deliberately avoids duplicates at
all public insertion points, so its first-match behavior is equivalent for
reachable state.

The existing Release check compiles this candidate and checks item-price
parsing, Delphi trimming, and tab handling:

```powershell
dotnet run --project validation/wave13/manifest_055/Manifest055.Check.csproj --configuration Release -p:NuGetAudit=false
```
