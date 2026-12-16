# Wave 37 / 016 — Drop-limit FastIniFile adapter parity

Rechecked `DropLimitIniFile` against `TDropLimitManager.LoadConfig` and `TDropLimitItem.Load/Save` in `M2Engine/ItemDropLimit.pas`, plus the selected `Common/FastIniFile/FastIniFile.pas` implementation.

The adapter had several deterministic differences in the behaviors exercised by this manager:

- Delphi's `TFastIniFile` defaults to inline-comment handling and quote stripping. The C# reader returned raw comments and surrounding quotes.
- `TFastIniFile.ReadBool` uses numeric INI Boolean values. A temporary Embarcadero Win32 RTL probe confirmed `WriteBool(True)` stores `1`, `ReadBool` treats nonzero integers as true, and malformed values return the supplied default. The C# adapter previously used textual `True`/`False` parsing and wrote words instead of numeric values.
- Delphi lookup selects the last repeated section. Within the selected section, its ordinary non-hashed identifier lookup returns the first repeated key. The adapter merged repeated sections and overwrote duplicate keys.
- The FastIniFile parser treats `;` as its comment marker. A leading `#` line with `=` remains an identifier, while the adapter had discarded it.
- Delphi M2Server reads this Delphi 7 ANSI INI through the Windows ANSI code page. The implicit C# default used modern .NET's UTF-8 `Encoding.Default` on Windows.
- Writing a new section now makes it visible through `ReadSections`, matching `TFastIniFile`'s forced-section insertion behavior.

The managed adapter now preserves those boundaries while retaining the explicit encoding argument for deterministic hosts and tests. This change does not claim complete `TFastIniFile` coverage for file-layout/comment preservation, all ANSI comparison edge cases, unusual malformed section syntax, or every Windows profile API behavior.

Run the isolated Release check from `CSharpPort`:

```powershell
dotnet run --project validation/wave37/016/DropLimitIniFastIniParity.Check.csproj -c Release -p:NuGetAudit=false
```

The check uses temporary INI files and the current Windows ACP. A Delphi 37.0 Win32 probe was also used to confirm `ReadBool`/`WriteBool` numeric behavior. No real game configuration or services are accessed.
