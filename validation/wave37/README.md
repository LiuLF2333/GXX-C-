# Wave 37 — M2Engine source-parity review

Wave 37 contains 26 numbered reviews of first-party staged M2Engine slices. Each task folder includes its own Delphi source comparison, focused validator, and known boundaries. The validators use source anchors, fake hosts, memory buffers, or temporary local files. They do not connect to production services or game databases. No Delphi `Common` or third-party `Component` implementation was modified.

| Tasks | Coverage and result |
| --- | --- |
| 001–005 | PowerBase64 source-index and codec parity, Nations declarations and policies, ghost-owner cleanup in item events, CastleManage defaults, and ItemEffects description tokenization. |
| 006–010 | Robot tick sampling, combat-power overflow and signed-hex behavior, fixed-record gold-deal history, ObjFireDragon tick-wrap semantics, and GeneralConfig form defaults and save paths. |
| 011–015 | NPC handler exception boundaries, GroupItems fixed capacities and flag parsing, path-map Stop dispatch, ItemRules typed values and `var` output, and FireDragon unchecked coordinate differences. |
| 016–020 | Drop-limit INI and `TFastIniFile` typed lookup behavior, hero-magic form input and DFM layout, SafeAreaManager cross-review, M2Definition enum widths, and FilterTexts delimiter/empty-search semantics. |
| 021–026 | ClientModules defaults and behavior, HTTPService integer parsing, ObjGuard checked-build patrol arithmetic, SellPlayer host contracts, custom-NPC checkbox initialization, and hero-magic load/save failure boundaries. |

The 26 focused Release projects all passed in one sequential run. Individual README files contain exact commands and describe the tested slice. Additional task-specific regressions are recorded by their owners. The strict `GameOfGeeM2.CSharpApps.sln` Release build passes with warnings treated as errors. The broader `GameOfGeeM2.CSharpPort.sln` also builds, with five existing CS0414 warnings in `staged/Client-HGE/IntroScn.cs` for retained Delphi state fields.

### Review corrections and scope

An initial Wave 37 PowerBase64 review changed a cipher sequence based on an incorrect lookup order. Independent review recomputed `BASE_CIPHER[CIPHER_INDEX[i]]`, showed the existing production sequence was already correct, and the candidate change was reverted before commit. The focused validator now derives the sequence from the Pascal arrays and checks it against an independent vector.

The M2Definition enum review initially introduced a duplicate `TObjGame` declaration. The final correction keeps the existing enum in `ObjGame.cs`, gives it Delphi-compatible one-byte storage, and removes the duplicate. Both the application solution and full staged-source solution were rebuilt afterward.

Several validations cover callable or UI slices without their live engine hosts. In particular, `ItemRules`, combat-power, pathfinding, NPC dispatch, and the dragon helpers still need their documented host/runtime wiring or real-game-data integration before those areas can be called complete migrations. Wave 37 passing results do not establish a playable client-to-M2 service stack or full Delphi replacement.
