# Wave 32 / 003 Guild review

This review compared `M2Engine/Guild.pas` with `staged/M2Engine/Guild.cs`, focusing on rank validation, member counts, diplomacy, war timing, and integer boundaries. The production change is limited to the `UpdateRanks` checks for chief membership and rank-number error ordering.

## Delphi behavior and correction

In `TGuild.UpdateRank`, Delphi selects `GuildRankList.Items[0]` for the chief checks. It returns `-4` only when that first rank has more than two members. In the old guild system, it initializes `n28` from that rank's member count, decrements it once when the first offline player is found, and immediately breaks. It then returns `-5` only when `n28 <= 0`. Consequently, a one-member first rank with an offline member returns `-5`, while a two-member first rank can pass even if its first member is offline. This counter behavior is retained because it is explicit in the Delphi source.

After checking that existing and proposed member names match, Delphi checks duplicate and invalid rank numbers and returns `-7`. It does not sum members from every rank numbered 1 for the `-4` decision.

Before this change, C# summed the members across every rank numbered 1, returned `-4` from that total, rejected the old-system chief rank only when all its members were offline, and rejected duplicate rank-1 entries before the member-set checks. The C# implementation now uses the first rank for the `-4` and `-5` checks and lets the existing rank-number validation report duplicate ranks in Delphi's validation order.

## Other reviewed behavior

- `GetMemberCount`, `GetOnlineMemberCount`, and `IsFull` follow Delphi's rank traversal and `>=` member-limit test.
- Duplicate-member cleanup retains the first occurrence in rank/member traversal order, matching Delphi's nested scan and deletion behavior.
- Alliance and attention mutations use guild object identity, as Delphi's `TStringList.Objects` comparisons do. War relationships compare guild names through the port's Delphi text comparison helper, matching the name-based `TStringList.IndexOf` calls.
- Team-fight counters preserve 16-bit wrapping. Contest-point addition preserves unchecked 32-bit wrapping.
- War expiration retains unsigned tick subtraction and reverse-list processing. The existing `guild_war` validator covers observable announcement order and AddWarGuild persistence/refresh behavior.

## Follow-up audit note

Delphi `GetRankName` takes `var nRankNo` and leaves the caller's value untouched when no member matches. Both C# overloads use `out` and set the value to zero on a miss. No production C# caller was found during this review, so this API-shape difference is recorded without changing the method signatures in this patch.

## Validation

Run the focused rank regression with:

```powershell
dotnet run --project validation/wave32/003/UpdateRanks.Check.csproj --configuration Release
```

Run the existing war regression with:

```powershell
dotnet run --project validation/guild_war/GuildWar.Check.csproj --configuration Release
```

Both checks pass after the correction. The focused regression covers a single offline chief, a valid online single-member chief update, a two-member first rank with offline members, duplicate rank numbers with a combined chief count above two, and a first rank exceeding two members.
