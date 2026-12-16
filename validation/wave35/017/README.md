# Wave 35 / 017 — Client plug manager ANSI short-string boundary

Reviewed `M2Engine/Forms/uFrmClientPlugManager.pas`, the `TPlugClientInfo` declaration in `M2Engine/M2Share.pas`, and the staged managed implementation.

The Delphi record stores file names in `string[255]`. In this Win32 ANSI application, that bound is measured using the process Windows ANSI code page. The C# constructor previously selected `CurrentCulture.TextInfo.ANSICodePage`, which can differ from the machine ACP if a thread changes culture. A non-ACP truncation may corrupt a path that Delphi would preserve, and the subsequent hash open may yield the empty-file digest. The managed default now queries `GetACP` on Windows and uses replacement fallbacks. An explicitly supplied encoding remains available for deterministic callers and tests. Non-Windows hosts keep the Latin-1 fallback because this port targets the Windows application.

The focused Release test source-anchors the Delphi path, hash call, and packed short-string widths. It changes `CurrentCulture` to Japanese and verifies the default encoding still resolves to the Windows ACP. It also runs the existing temporary-DLL manifest, checksum, encoding, UI-list, refresh ordering, and empty-list checks. No DLL is loaded or executed. Temporary fixture files are deleted on completion.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave35/017/ClientPlugManager.Check.csproj -c Release -p:NuGetAudit=false
```

This review covers the implemented scan, manifest, and form-list slice. It does not load client plug-ins or claim native integration.
