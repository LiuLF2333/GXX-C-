# Wave 27 NPC literal command compiler

`NpcLiteralScriptCommandCompiler` is the intentionally small production implementation of `INpcScriptCommandCompiler`. It uses `NpcCommon` registry lookups for the exact Delphi command identifiers/codes, then applies an explicit semantic allowlist. A registered code by itself is not treated as an implemented handler.

The compiled condition subset is `RANDOM` with a positive signed-32-bit decimal bound, `RANDOMEX` with two signed-32-bit decimal operands and a positive second bound, `GENDER MAN`, `CHECKLEVEL` and `CHECKGOLD` with one signed-32-bit decimal literal, `CHECKJOB` with a literal matching the migrated handler's WAR/WIZ/TAO prefix or exact Chinese job name, and zero-operand `ISSYSOP`/`ISADMIN`. `NOT` is accepted only before a condition and becomes `NpcCommandInfo.Negate`.

The compiled action subset is zero-operand `BREAK` and one-operand `GOTO @label`, where the target has no arguments or parameter expansion. The compiler fills each literal operand's `RawText` and `Text`, records a decimal `Number` where present, and leaves the variable attribute at its `None` value.

The compiler rejects unhandled registered commands (including `SET`/`RESET` bracket transformation), license-gated or plugin-defined commands, target-prefixed commands, variable/format expressions, noncanonical gender strings, nonliteral or overflowing numeric operands, wrong arity, and parameterized/dynamic GOTO. It does not register handlers, resolve targets, expand variables, execute a command, or claim that an executor has a handler. The label executor must still preflight its registered handlers before executing a script.

The focused check covers registered numeric mappings, quoted static literals through the parser, NOT, edge ranges, special-command rejection, and unknown names. It compiles only the new compiler/parser, NPC registry, and command data types. It does not run `StagedAudit`, ClientBass, BASS, MemoryModule, or quarantined binaries.

```powershell
dotnet run --project validation/wave27/npc_literal_compiler/NpcLiteralScriptCommandCompiler.Check.csproj -c Release
```
