# Wave 33 — Delphi parity review

Wave 33 recorded 30 Delphi-to-C# review tasks. It includes 14 production parity corrections, 12 audits that found no source-backed production change, and four scope or compatibility notes. Every row links to its detailed source comparison and test record.

This wave is limited to the C# slices described in each review. It does not mean the enclosing Delphi modules have been fully migrated. Validation was performed with focused Release projects, source anchors, fake hosts, and temporary or in-memory databases. No real MySQL connection was opened, no native plugin or hook was loaded, and no SMS request was sent.

## Production parity corrections

| Task | Area | Result |
| --- | --- | --- |
| [004](004/README.md) | Path finding | Isolated cancellation of queued searches and made legend-map stop cleanup dispatch through base references in both pathfinding facades. |
| [006](006/README.md) | Client item-pick configuration | Preserved Delphi unchecked arithmetic for out-of-domain item search keys. |
| [007](007/README.md) | M2Locker | Matched read-timeout diagnostics and lock-ID cleanup to each Delphi lock type. |
| [009](009/README.md) | FireDragon guard | Removed the second base `Run` call from the exception handler. |
| [013](013/README.md) | SellPlayer queue lock | Renamed the host argument to reflect Delphi's diagnostic lock-ID contract. |
| [014](014/README.md) | SQLite storage | Matched the wrapped item-load exception behavior and retained earlier resolved/appended state. |
| [015](015/README.md) | MySQL user shops | Matched execution-success, sorting, filtering, and pagination behavior in the reviewed query paths. |
| [017](017/README.md) | SQLite auction settlement | Preserved Delphi Win32 Extended intermediate rounding for seller proceeds. |
| [019](019/README.md) | MySQL M2 item data | Applied Delphi ShortString capacities by Windows ANSI byte count on database reads and writes. |
| [020](020/README.md) | SQLite M2 schema | Wrapped first-time schema creation in one transaction and normalized the historical version string literal. |
| [021](021/README.md) | SQLite user shops | Preserved the distinct keyword and prepared-query sort behavior for unsupported sort values. |
| [024](024/README.md) | Combat power | Matched Win32 Extended rounding, integer-width behavior, unchecked multiplication, and hexadecimal variable parsing. |
| [025](025/README.md) | Custom magic configuration | Matched legacy ANSI defaults, INI key set, and first-duplicate-key read behavior. |
| [027](027/README.md) | Custom monster configuration | Preserved unchecked narrowing into packed `SmallInt`, `Word`, and `Byte` fields. |

## Audits with no production change

| Task | Area | Result |
| --- | --- | --- |
| [001](001/README.md) | DataManage | Reviewed COM lifetime, connection state, table lookup, and query forwarding. |
| [003](003/README.md) | ObjRobot | Reviewed auto-run parsing, tick boundaries, and schedule latches. |
| [005](005/README.md) | ObjGame | Reviewed base object, gate, door, and destructor lifecycle behavior. |
| [008](008/README.md) | NoticeM | Reviewed cache lookup, file loading, and exception behavior. |
| [010](010/README.md) | HTTPService | Reviewed payment, online-list, player-view, and kick command paths. |
| [011](011/README.md) | LocalDB | Reviewed the implemented field-metadata slice only. |
| [016](016/README.md) | MySQL auction listings | Reviewed query classification, filters, parameter order, sorting, and pagination. |
| [018](018/README.md) | MySQL storage | Reviewed per-item save failure boundaries. |
| [023](023/README.md) | Custom hero magic | Reviewed manager defaults, persistence, and enum values. |
| [026](026/README.md) | Custom NPC configuration | Reviewed INI loading and packed-record export. |
| [028](028/README.md) | MagicAC | Reviewed integer overflow and rounding behavior in the damage arithmetic slice. |
| [029](029/README.md) | Aliyun SMS worker | Reviewed queue and request handling with deterministic fakes only. |

## Scope and compatibility notes

| Task | Area | Boundary |
| --- | --- | --- |
| [002](002/README.md) | EHookLIB | Identified as third-party EurekaLog hook code and excluded from first-party refactoring. |
| [012](012/README.md) | DES transform | The Delphi Win32 routine reads beyond a local key value, producing stack-layout-dependent output. The C# port keeps deterministic key interpretation and does not claim byte-for-byte equivalence for that undefined result. |
| [022](022/README.md) | Legacy storage test bridge | The staged ADO.NET bridge is referenced by an old validation project and overlaps the separately audited production storage port. |
| [030](030/README.md) | Hero internal experience | Recorded the missing `THeroObject` runtime mapping and why the standalone sharing helper is not yet connected to `TPlayObject.GetExpNG`. |

## Validation and remaining boundaries

Each task README records its focused Release command and any existing regression checks. The tests are intentionally isolated from live game services and user databases. The CP932 ShortString test for an ANSI-byte limit inside a multibyte character pins the C# decoder replacement behavior; the downstream Delphi database driver's treatment of an isolated lead byte was not independently measured. The hero experience-sharing helper remains an unintegrated migration slice; see [Wave 32/017](../wave32/017/README.md) and [Wave 33/030](030/README.md). No runtime hero-recipient mapping was invented as part of this wave.
