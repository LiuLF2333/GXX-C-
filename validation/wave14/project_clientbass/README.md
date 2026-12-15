# Wave 14: ClientBass project audit

`ClientBass.Port.csproj` was checked against the Delphi client registration and the owned staged candidates in `validation/wave11/audit-assignments.json`.

`Client.dpr` registers `BassSound.pas`. That unit uses `Bass`, and `Bass.pas` uses `BassDllFiles` and `DLLLoader` in its implementation. The staged production project explicitly compiles `Bass.cs`, `BassSound.cs`, `BassDllFiles.cs`, `SoundUtil.cs`, and the shared `GrobalItemRecords.cs`. The wave 11 manifest maps all four Bass Pascal units to staged C# candidates. The client audio layer currently depends on `Bass.cs` and the managed resource helper, while `DLLLoader.cs` has no production caller.

The managed runtime has an intentional loading gap relative to Delphi: `Bass.cs` loads `bass.dll` by name with `NativeLibrary.Load` and resolves exports from that OS-loaded module. It does not call `BassDllFiles.GetDllStream` or `DllLoader`. The embedded resource helper contains a 100,408-byte payload matching the Delphi compressed resource; its PE headers identify I386 (PE32). The staged manual mapper explicitly rejects non-Windows and 64-bit processes, but `ClientBass.Port.csproj` targets `net10.0-windows` without setting `PlatformTarget`, so it remains AnyCPU. Connecting this mapper to the production Bass runtime would impose an x86-only Windows requirement and execute a native image through handwritten mapping and `DllMain` invocation. This project audit therefore records the gap and leaves `DLLLoader.cs` out of the production compile set; adding it alone would include unused code without changing runtime loading.

The checker validates Delphi registrations, the exact production Compile set, candidate ownership, managed loading behavior, and the loader's platform boundary. Payload validation is metadata-only: `payload-manifest.json` records the reviewed compressed/uncompressed lengths and hashes, while the checker reads the source constant and verifies its compressed-byte hash. It does not inflate, map, load, or execute a native image and does not claim to prove native BASS execution or export ABI compatibility. To avoid antivirus false positives, the checker no longer compiles `BassDllFiles.cs` (which contains a large opaque PE blob) and performs no decompression at audit time. The production `ClientBass.Port.csproj` remains unchanged and still embeds the payload for runtime use.

## Antivirus report

The user reported that Huorong quarantined the generated `ClientBass.ProjectAudit.Check.dll` with the risk name `HEUR:VirTool/MSIL.Obfuscator.gen!BA`. The previous checker embedded the BASS PE bytes, a pattern that can trigger heuristic scanners. The current source-only checker excludes `BassDllFiles.cs` from its Compile set and verifies source metadata against `payload-manifest.json` without inflating, mapping, loading, or executing the native payload. The checker leaves the opaque payload out of its own assembly, reducing the heuristic trigger. Huorong's local readable log did not expose a matching event, and the quarantined file could not be correlated to this exact DLL.

The project and source audit are retained for review. The supported production audio project build remains separate from this checker, but it still embeds the BASS resource; antivirus review should therefore focus on production binaries independently.

The checker also sets `DisableSharedSqliteBundle=true`. It has no SQLite code,
so the shared `Directory.Build.targets` must not add the multi-platform
SQLitePCLRaw native bundle to this audit's output. Along with
`UseAppHost=false`, `SelfContained=false`, and `PublishSingleFile=false`, this
keeps the default artifact as a small managed DLL with no unrelated native
payload. These are dependency and artifact-surface controls, not an antivirus
bypass; they do not change the quarantine or release policy.

Verification after excluding the opaque payload from the checker assembly (redirect output to avoid overwriting any previously quarantined artifact):

```powershell
dotnet run --project validation/wave14/project_clientbass/ClientBass.ProjectAudit.Check.csproj -c Release -p:BaseOutputPath=E:\Temp\clientbassaudit\ -p:BaseIntermediateOutputPath=E:\Temp\clientbassaudit_obj\
```
