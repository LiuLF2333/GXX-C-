# Wave 37 / 020 — FilterTexts delimiter and empty-match parity

Compared the staged `TFilterTexts.LoadFromFile` and `Filter` behavior with `M2Engine/FilterTexts.pas` and the active `Common/HUtil32.GetValidStr3` source.

The source tokenizer initializes `Dest` to the original string and only changes it after finding a token. When the input consists entirely of tab delimiters, it returns an empty remainder but leaves `Dest` unchanged. The C# tokenizer previously changed that destination to empty. This affected both a message field containing only tabs and a replacement suffix containing only tabs. The port now retains the source value for all-delimiter input. A focused regression covers both loader calls and confirms that a later token after delimiters is still parsed normally.

Delphi's `AnsiContainsText(value, '')` returns false. The managed `IndexOf` API treats an empty search as a match at index zero. Since Delphi `Add` allows an empty filter key, this could make a nonempty message spuriously match an empty rule and pass an empty search string into replacement. The C# contains helper now rejects an empty search while retaining exact empty-to-empty matching.

The focused Release check uses an in-memory host and reads Pascal sources as anchors. An Embarcadero Delphi 37.0 Win32 probe confirmed the empty-substring behavior (`AnsiContainsText('abc', '') = False`, `AnsiReplaceText('abc', '', 'x') = 'abc'`). No production configuration or service is accessed.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave37/020/FilterTextsDelimiterAndEmptyMatch.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/port_046/Port046.Check.csproj -c Release -p:NuGetAudit=false
```

These tests cover only the filter collection and text-file adapter. They do not connect its host interface to the live message paths in `ObjNpc`, `ObjPlayer`, or `HandleCommands`.
