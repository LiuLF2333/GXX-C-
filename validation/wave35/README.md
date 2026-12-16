# Wave 35 — M2Engine source-parity review

Wave 35 contains 55 numbered source comparisons and follow-up reviews of first-party M2Engine C# slices. Individual findings, source anchors, and focused checks are recorded in `001` through `055`. Some assignments are read-only cross-reviews or third-party scope notes, so the number of task folders is larger than the number of production changes.

| Tasks | Coverage |
| --- | --- |
| 001–010 | Custom-money and configuration forms, dialog boundaries, Lua events, highlighter behavior, tab order, and combat-power variable input. |
| 011–018 | Lua runtime cleanup and actor registration, SynEdit scope, VMProtect ABI declarations, message-buffer behavior, Delphi trimming, plugin paths, and drop-log integer parsing. |
| 019–029 | User-shop views and aggregation, inter-server slots, siege dialog events, Win32 `Extended` damage rounding, hero-magic defaults, packed `LongBool`, INI parsing, safe-area comparisons, and independent checks of related policies. |
| 030–039 | Third-party search-dialog scope, kernel-info grid behavior, custom-property layout, safe-area and global-session follow-ups, and cross-checks of parser, configuration, and shop behavior. |
| 040–055 | File-server value defaults and numeric bounds, custom-monster parsing, ConfigMonGen appearance, signed hexadecimal prefixes, ViewSession ordering, message matching, Lua registration, integer parser boundary tests, and FastIniFile whitespace. |

Production corrections in this wave include Delphi-compatible signed hexadecimal parsing and whitespace, Win32 `Extended` intermediate rounding, `LongBool` serialization, ASCII-only `SameText` behavior, Lua initialization cleanup and state-scoped registration, plugin ANSI-code-page selection, and source-aligned form defaults and refresh behavior. Independent reviews confirmed several findings and supplied follow-up tests. Corrections to the ConfigMonGen item height and tab order, the combat-power dialog, custom-monster parser, struck-damage arithmetic, and integer-prefix handling are reflected in the current implementation and tests.

The 47 Release projects under `validation/wave35/` and `validation/wave36/` passed in the batched run. `validation/wave35/023/Probe/Probe.csproj` is a diagnostic comparison of exact-rational arithmetic with Win32 `Extended`; its expected difference is explanatory output, not a production regression or parity assertion. Individual task READMEs provide reproducible focused commands.

Known boundaries remain. The ConfigMonGen panel's raised VCL bevel has no direct WinForms equivalent in the current slice. SynEdit SearchReplaceDemo source is third-party and was reviewed without changing its production candidate. The M2Engine checks use isolated form state, fake hosts, and temporary files or buffers. They do not prove complete form migration, Lua/native-plugin integration, or a playable game-service stack.
