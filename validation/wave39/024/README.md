# Wave 39 / 024 - M2Engine Magic shared-rule parity

This audit compared `staged/M2Engine/Magic.cs` with the owning Delphi sources:

- `M2Engine/Magic.pas`: `GetNewLevelPower` (170-247), `MPow` (249-261),
  `GetPower` (263-277), `GetPower13` (279-305), `GetRPow` (307-318),
  `CheckBagAmulet` (320-470), `CheckAmulet` (473-639), `UseAmulet`
  (642-723), `MagPushArround` (725-775), `MagBigHealing` (777-804),
  `IsWarrSkill` (4623-4629), and `CheckCD` (4631-4663).
- `M2Engine/M2Definition.pas`: `TMagic` (90-111) and `TUserMagic`
  (312-321).
- `Common/Grobal2.pas`: item/slot constants (`MAX_USE_ITEM_COUNT` 51,
  `U_ARMRINGL` 106, `U_BUJUK` 110), `TStdItem` (3583-3631),
  `TAbility` (3859-3890), `TUserItem` (3968-4019), and
  `THumanUseItems` (4169).
- `M2Engine/ObjBase.pas`: `m_SkillUseTick` (1080), `CheckItemType`
  (1438-1466), and `GetUserItemList`/`GetUserItemListEx` (1504-1548).
- `M2Engine/M2Share.pas`: `SKILL_FIREWIND` (224), global/config defaults
  (3989-3990, 4675, 4733, 4741, 4850), hero-load normalization
  (27925-27932), same-level push defaults (5055-5058), cooldown hint text
  (7825), and `GetNextDirection` (10894-10936).
- `M2Engine/M2Server.cfg`: `-$Q-` and `-$R-` (17-18), confirming unchecked
  integer/range behavior in the Win32 Delphi build.
- `M2Engine/ObjHero.pas` (5655, 8140) and `M2Engine/ObjPlayer.pas`
  (12640, 12728), confirming player/hero-only client item callbacks.

The standalone Release validator links the real staged `Magic.cs`, copies
these Delphi files to its output directory, and checks source anchors,
arithmetic boundaries, fakes, and malformed inputs.

## Production corrections

1. Aligned `MagicItemPolicy` defaults with `M2Share.pas`: human need `1`,
   hero need `2`, monster need `0`, durability rate `100`, 30 equipment
   slots, left bracelet `5`, and amulet `9`. Explicit `Word`/`Byte`
   narrowing now matches `TUserItem`, `TStdItem`, `TMagic`, and
   `TUserMagic` for item indexes, durability, mode, shape, identify, magic
   id, power, defence, training level, and magic level.
2. Restored Win32 unchecked 32-bit behavior in `MPow`, `GetPower`,
   `GetPower13`, and `GetRPow`: `LongWord` narrowing before the
   `High(Integer)` cap, raw negative spreads passed to the uncapped random
   branch, one-past-maximum capped `GetRPow`, and `LongWord` unsigned
   `TAbility.Level` comparisons in `MagPushArround`.
3. Modeled Win32 80-bit Extended intermediates and nearest-even
   `Round` for `GetNewLevelPower`, `GetPower`, and `GetPower13`. The
   above-level-nine branch preserves the Delphi `Double` locals before the
   final `Double * Double` Extended product.
4. Matched Delphi random draw order and `Random(N)` multiply-high
   semantics, including zero or negative bounds still consuming a draw.
   `GetPower13` retains the uncapped raw `wDefMaxPower - wDefPower` spread
   instead of normalizing it to zero.
5. Corrected amulet selection and consumption: dummy/config modes `0/1/2`,
   masterless/monster rules, left-bracelet-before-amulet order, exact then
   loose poison lookup, the 30-slot bag offset, zero-durability early
   deletion, unchecked `count * DurabilityPerUse`, and `Word` write-back
   of decremented durability.
6. Matched callback ownership: disappearance logs occur for any actor,
   client delete/update callbacks occur only for players and heroes, while
   equipment wear invokes local update plus unconditional durability
   notification callbacks. The host adapter is responsible for mapping
   those callbacks to `SendDelItem`, `SendUpdateItemDura`, and
   `RM_DURACHANGE`.
7. Added wrap-safe cooldown evaluation over ticks `0..300`, with the tick
   read preceding the skill-id range test and exclusive failure below the
   cooldown. Cooldown hints use the remaining whole seconds with a minimum
   of one.
8. Aligned adjacent push filtering and ordering: radius, dead/self/stick
   exclusion, signed/unsigned level comparison, wrapped level gap and
   threshold, success roll before `IsProperTarget`, wrapped coordinate
   difference, `GetNextDirection`, and unchecked push distance.
9. Aligned area healing: proper-friend filtering, unsigned `LongWord`
   `HP < MaxHP`, 800 ms delayed-heal payload, return value, and gauge
   visibility even for full-health proper friends.
10. Added defensive null, short-list, out-of-range, malformed-field,
    non-finite-rate, and fake-host boundaries without restoring Delphi
    access violations or managed overflow exceptions.

## Validation coverage

The Release validator checks:

- Delphi source anchors and compile switches, including field widths,
  defaults, slots, notification implementations, and validation constants;
- all new-level rate rows, `Word`/`Byte` truncation, Extended rounding,
  above-level-nine `Double` locals, negative and capped results, malformed
  table lengths, and NaN rates;
- capped/uncapped luck branches, zero/negative spreads, draw counts and
  requested bounds, unchecked addition/wrap, and `GetRPow` width overflow;
- `Random(0)`, negative bounds, draw consumption, and valid positive
  range behavior;
- dummy/config item policies, bag offset, exact/loose lookups, malformed
  shapes and modes, zero durability, equipment precedence, monster/hero
  notifications, null/out-of-range inventory entries, and overflowed
  durability arithmetic;
- cooldown skip/read ordering, exact boundary, tick wrap, hint values,
  out-of-range skills, missing map entries, and null maps;
- push radius, self/dead/stick/proper filters, fire-wind vs qigong flags,
  Word skill narrowing, RNG order, `LongWord` levels, wrapped gaps and
  coordinates, overflowed thresholds/distances, direction, and nulls;
- area-heal proper-friend filtering, unsigned HP/MaxHP, 800 ms payload,
  gauge visibility, return value, and null snapshots.

## Run

From the `CSharpPort` root:

```powershell
dotnet run --project validation/wave39/024/MagicParity.Check.csproj --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

Expected output:

```text
Wave39/024 Magic Delphi parity checks passed.
```

## Remaining boundaries

- `Magic.cs` is still the shared/deterministic portion of `Magic.pas`.
  `DoSpell` dispatch and most individual spell damage, range, probability,
  and delay effects remain unported. That is the largest behavioral gap
  outside this validator.
- Skill and configuration parsing/loading live in `M2Share.pas` and the
  host adapter, outside this write scope. `MagicDefinition` trusts the
  host-provided table lengths and finite rates; callers must preserve the
  Delphi configuration's integer-valued `Integer` rates and `LongWord`
  after-nine value when filling the double-based API, and extreme finite
  values can still overflow the modeled `Int64` round result.
- `CheckCooldown` exposes only a hint-string callback. It does not model
  Delphi's player/non-dummy filter or `%d` replacement in `sSkillCDHit`.
- `IMagicPushTarget.IsSelf` defaults to `false`; real hosts must provide
  the actor identity correctly. Magical target snapshots and map queries
  are also host-owned.
- `SystemRandomSource` matches Delphi's 32-bit multiply-high formula and
  distribution, not Delphi's `RandSeed` sequence.
- Fake hosts verify the abstract contracts. Real hosts must preserve
  exact/loose shape and durability filtering in `FindInventoryItem`,
  narrowed index lookup in `FindStandardItem`, non-mutating notification
  callbacks, and the mapping from equipment update callbacks to local
  state plus `RM_DURACHANGE`.
