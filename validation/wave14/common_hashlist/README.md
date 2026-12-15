# Wave 14: Common/HashList behavior audit

Scope: compare `Common/HashList.pas` with `CSharpPort/staged/Common/HashList.cs`, focusing on duplicate keys, insertion and bucket-chain ordering, lock behavior, clearing, and `IndexOf`. The validator also checks source-backed CRC examples and selected compatibility details. No production source change was needed: the staged C# behavior matches the audited Delphi operations in these areas.

The staged implementation deliberately keeps the source's unusual contracts: duplicate keys are allowed; bucket lookup and removal select the newest duplicate; `Add` appends to iteration order while `Insert` prepends; `Remove(THashItem)` removes by key; `IndexOf` hashes the signed 32-bit pointer text and returns the bucket index; and callers explicitly bracket work with the recursive lock API.

Run the strict Release validator from the repository root:

```powershell
dotnet run --project GameOfGeeM2\CSharpPort\validation\wave14\common_hashlist\HashList.Check.csproj -c Release -warnaserror
```
