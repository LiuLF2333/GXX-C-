# Wave 39 / 009 - Client plug manager ShortString and form parity

This check compares `staged/M2Engine/Forms/uFrmClientPlugManager.cs` with
`M2Engine/Forms/uFrmClientPlugManager.pas`, its DFM, and
`M2Engine/M2Share.pas`.

## Source findings

- Wave 38's encoding boundary was still open. The previous managed helper called
  `Encoding.GetBytes`, returned the original Unicode string whenever it fit,
  and only decoded after truncation. CLR replacement is not Windows
  `WideCharToMultiByte(..., flags = 0)` best fit, and returning the original
  string skipped the Delphi ShortString read-back canonicalization. For
  example CP936 `A\u00A6B` must be stored/read as `A|B`, while CP1252
  `A\u03A9B` becomes `AOB` and unmappable text becomes `?`.
- `TPlugClientInfo.sFileName` is `string[255]`. The Delphi assignment converts
  at most 255 UTF-16 source units to the process ANSI code page, stores at most
  255 bytes, and reading the field decodes those bytes again. The managed
  policy now uses native flags-zero best fit for installed code pages, caps by
  bytes, and decodes the retained prefix with replacement fallback. A CP936
  lead byte at byte 255 therefore becomes `?`; a boundary that lands between
  complete double-byte characters adds no replacement character.
- Null and empty inputs become an empty ShortString. Negative capacity and a
  null encoding are rejected explicitly. The default encoding queries
  `GetACP()` independently of `CurrentCulture`; invalid or unavailable code
  page identifiers fall back to replacement-safe Latin-1 instead of letting
  encoding setup abort the manager. An explicitly injected valid encoding
  still controls the code page and decoding fallback.
- Delphi stores `sFileName` before calling `RivestFile(sFileName)`. The managed
  manifest now hashes that canonical/truncated string. If ACP conversion makes
  the stored path invalid or nonexistent, handled open failures produce the
  same untouched empty-MD5 context as the legacy helper.
- Delphi increments `nFileCount` on every successful `FindNext`, pumps messages
  before the hundredth result is hashed/added, and processes the current result
  even if that pump sets `Application.Terminated`. The managed loop now uses
  that order rather than pumping after insertion. `FindFirst` does not advance
  the counter, and an already terminated loop still processes its first result.
- The form constructor now explicitly mirrors the DFM: `Tahoma` 8.25 pt,
  `clBtnFace`/`clWindowText` system colors, auto-scale disabled, fixed dialog
  625x243, `ListBoxPlugin` at
  (9, 9, 518, 217) with item height 13 and tab index 0, and `ButtonRef` at
  (534, 9, 81, 27) with tab index 1. VCL's `TListBox.IntegralHeight` default is
  `False`, so omitting it from the DFM agrees with keeping WinForms
  `IntegralHeight` disabled and preserving height 217. Both controls remain
  enabled and visible; Delphi never disables the refresh button during or after
  a scan.

Relevant production anchors are the policy and loop around
`ClientPlugShortStringPolicy`/`ClientPlugManifest.Reload`, and the control
setup in `TFrmClientPlugManager`. The validator also asserts exact Pascal, DFM,
and `M2Share.pas` declarations/calls so the behavior stays tied to source.

## Focused validation

The isolated Release program covers:

- default `GetACP()` resolution under a changed thread culture and strict
  coverage of invalid code page identifiers, including out-of-range and
  `uint`-only ACP values;
- null, empty, zero-capacity, negative-capacity, and null-encoding inputs;
- 255/256 ASCII boundaries, exact CP936 double-byte boundaries, split CP936
  lead-byte replacement (`?`) confirmed by an independent Win32
  `MultiByteToWideChar` decode, and an injected UTF-8 byte boundary;
- Windows best-fit vectors and canonicalization for CP936, CP1252, unmappable
  characters, invalid UTF-16 input, and best fit before byte truncation;
- manifest MD5/order/six-bit encoding/CRC, hash-after-canonicalization, and
  hash-after-255-byte truncation;
- `FindFirst` versus `FindNext` pump ordering, termination during the pump, and
  pre-terminated enumeration;
- DFM geometry, font, tab order, item height, enabled/visible state, the
  snapshot-only `Open`, and the refresh-repopulate-send sequence triggered by
  `ButtonRef`.

No plug-in DLL is loaded. Fixtures are tiny temporary files removed on exit.

Run from `CSharpPort` without writing shared build output:

```powershell
dotnet run --project validation/wave39/009/ClientPlugManagerWave39_009.Check.csproj --configuration Release --artifacts-path validation/wave39/009/.artifacts -p:NuGetAudit=false
```

`TreatWarningsAsErrors` is enabled in the project. Remove
`validation/wave39/009/.artifacts` after local verification if a clean tree is
desired.

## Remaining boundaries

- This is a Windows-targeted port. Non-Windows hosts retain the Latin-1
  fallback and cannot exercise Win32 flags-zero best fit.
- The managed `PlugClientInfo.FileName` is the decoded retained string. Delphi
  stores raw ShortString bytes, so a trailing partial DBCS byte is represented
  as `?` here rather than preserved as a raw lead byte.
- The host owns directory enumeration failures and `ProcessMessages` behavior;
  the production default uses `Directory.EnumerateFiles` and `Application.DoEvents`.
- The form can only show a dialog through the supplied host. Visual theme and
  owner-window placement are WinForms/host responsibilities; no real client
  plug-ins, MD5 native helper, or engine packet send is exercised.
