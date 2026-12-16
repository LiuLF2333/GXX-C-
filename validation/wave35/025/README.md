# Wave 35 / 025 — Custom NPC packed `LongBool` representation

The earlier custom-NPC audit covered record sizes and direction ordering. This follow-up compared the enabled field's raw representation in the client record. `Grobal2.pas` declares `TNpcDirAction.Enabled` as `LongBool`, and `uCustomNpcUtils.pas` writes the entire packed `TClientCustomNpcConfig` directly to the stream. In the Delphi Win32 compiler, assigning `True` to `LongBool` yields `-1` (`FF FF FF FF`) and `False` yields zero. The staged serializer previously wrote `1` for true. It now writes `-1` for enabled actions.

A temporary Delphi 37.0 Win32 probe verified the `LongBool` bit pattern. The isolated Release check anchors the field and raw-record write to source and verifies enabled/disabled action bytes at every direction slot after the enabled-first reorder. It uses only temporary directories and managed buffers.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave35/025/CustomNpcLongBool.Check.csproj -c Release -p:NuGetAudit=false
```

This closes one byte-level detail of the existing custom-NPC serialization slice. It does not imply integration with a production NPC host or client.
