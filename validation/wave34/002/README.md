# Wave 34 / 002 — ItemDropLimit remove failure boundary

Compared the implemented load and remove paths in `M2Engine/ItemDropLimit.pas` with the staged C# manager.

Delphi removes the item from both lists and frees it, then clears and erases its INI section and updates the file. There is no local exception handler around those INI calls, so a persistence exception reaches the caller after the in-memory item has already been removed. The C# port previously caught that exception, logged it, and returned success. It now lets persistence failures propagate after removing the item, preserving the source call boundary. The same review corrected load-state details. `Load` now returns before clearing existing rules when the feature flag is disabled. `LoadConfig` clears the disposed INI reference before attempting to open a replacement, as Delphi does. Numeric fields now accept signed `$`-prefixed hexadecimal values supported by [`StrToInt`](https://docwiki.embarcadero.com/Libraries/Sydney/en/System.SysUtils.StrToInt), while decimal integer parsing retains the existing `CurrentCulture` path.

The focused Release check uses deterministic fake INI implementations. It verifies removal ordering and exception propagation, preserves rules when loading is disabled, checks the state after a failed INI reopen, and exercises signed hexadecimal fields plus culture-specific decimal date parsing. A temporary Delphi 37.0 Win32 probe confirmed `-$80000000` returns `Int32.MinValue`, `-$FFFFFFFF` returns `1`, `$FFFFFFFF` returns `-1`, and leading whitespace before a signed `$` value is accepted. The C# parser explicitly preserves the corresponding unchecked 32-bit negation.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave34/002/ItemDropLimitRemoveFailure.Check.csproj -c Release -p:NuGetAudit=false
```

No live configuration, game environment, or user data is opened.
