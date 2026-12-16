# Wave 35 / 008 — Search highlighter painting boundary

Compared `M2Engine/plgSearchHighlighter.pas` with `staged/M2Engine/plgSearchHighlighter.cs`.

The implemented C# adapter preserves the source-owned behavior for the current host seam. It skips a match at `BlockBegin`, uses inclusive one-based editor lines, delegates match semantics to the host search engine, converts the buffer coordinate through the editor, paints a rectangle, and draws the matched text. It also preserves the source's successful-paint font restoration and its exception path, where the saved font snapshot is released without an additional restore when painting throws.

Delphi renders an `AnsiString`, so its rectangle width uses the active ANSI byte length. The C# constructor accepts an injectable `legacyAnsiLength` function for that host-specific metric and defaults to UTF-16 code-unit length for Unicode-aware hosts. The existing focused validator covers ASCII width and an injected two-byte legacy width, null or empty search no-ops, block-begin skipping, color state, coordinate conversion, and font lifetime behavior.

No production change was required in this review. The adapter intentionally does not emulate SynEdit, load a native plugin, or provide a complete editor host. The focused check is the existing `validation/wave3_001/SearchHighlighter.Check.csproj` project:

```powershell
dotnet run --project validation/wave3_001/SearchHighlighter.Check.csproj -c Release -p:NuGetAudit=false
```

That Release check passed during this review. This record covers the managed painting slice only and does not claim migration of SynEdit or the complete Delphi editor form.
