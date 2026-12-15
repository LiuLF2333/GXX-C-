# Wave 26 NPC parser subset

This check exercises `staged/M2Engine/NpcScriptParser.cs` against the `NpcCommandInfo` and `NpcConditionList` runtime data contracts.

The parser migrates only plain-text labels, label external-jump flags, Delphi-compatible line comments, `#IF`/`#OR` procedure boundaries, `#ACT`, `#SAY`, `#ELSEACT`, `#ELSESAY`, ten-or-fewer command parameters, `NOT` conditions, and the in-memory label extraction used by a `#CALL` source block. SAY fragments concatenate without newlines, and label records are sorted before the executor's label lookup.

Command compilation is injected via `INpcScriptCommandCompiler`. The validator's probe maps a few registered command names and explicitly refuses variable/format expressions and all other names. It does not connect unhandled registry entries to `NpcCommandRuntime`, so an unregistered handler cannot silently report success.

`#CALL`, `#INCLUDE`, `#DEFINE`, `#ADEFINE`, `#SETHOME`, quest metadata, merchant/goods sections, encrypted markers, unmatched braces, duplicate labels, and unknown commands fail the whole parse with line diagnostics and a null document. The parser performs no filesystem reads, decryption, command execution, target resolution, or variable expansion. Real `LocalDB` still supports preprocessing, quest/merchant metadata, decryption hooks, and many command-specific parameter transformations; those remain outside this tested subset.

Run:

```powershell
dotnet run --project validation/wave26/npc_parser/NpcScriptParser.Check.csproj -c Release
```
