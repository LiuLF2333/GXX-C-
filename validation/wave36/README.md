# Wave 36 — M2Engine form parity

Wave 36 compares eight implemented first-party form slices with their Delphi handlers and DFM resources.

| Task | Slice | Result and remaining scope |
| --- | --- | --- |
| 001 | `ConfigMerchant` | Integer display, generated script values, and saved merchant rows use Delphi-compatible invariant formatting. Full DFM layout is still outside this task. |
| 002 | `ViewHeroRcd` | Client geometry, fonts, grid dimensions, row heights, fixed cells, and column widths now follow the DFM. No game-service data is loaded. |
| 003 | `ViewOnlineHuman` | Startup timer selection, invalid selection state, and Delphi `Trim` behavior are aligned. Live-server integration is not covered. |
| 004 | Custom-NPC batch controls | Integer ranges, packed-field narrowing, and 32-bit index wrap behavior are tested against Delphi declarations. |
| 005 | `ViewLevel` | Form font, radio-button styling and position, list item height, and statistics-grid defaults are aligned with the DFM. |
| 006 | `HumanInfo` | The four variable-save button defaults and `Open` behavior match the Delphi assignments. Other HumanInfo pages remain outside the slice. |
| 007 | Dummy settings | Dirty-state behavior, committed-map login, and numeric bounds match the checked Delphi behavior. The current four-tab WinForms layout still differs from the five-tab DFM. |
| 008 | Combat-power settings | Copy menu activation is scoped to the source grid headers. The WinForms grid remains an adapter for the Delphi virtual-tree view. |

All eight focused Release projects passed. Together with the Wave 35 projects, 47 Release projects passed in the batched validation. The tests use source anchors, fake hosts, and temporary data. They do not connect to a game server or production configuration, and passing them does not establish complete M2Engine migration.
