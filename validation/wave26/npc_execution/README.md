# Wave 26 NPC label executor

This check exercises the parser's explicit plain-text subset together with the
new label/procedure executor. The executor preserves the source block order:
evaluate conditions, append the selected SAY branch, run its actions, perform a
first-message send when the action list requests one, then send the accumulated
text once with the normal message flag. An action-list false result stops later
procedure blocks, suppresses that block's first-message send, and leaves the
source's final accumulated-message send intact.

Every command in the selected label is checked against an explicitly registered
condition/action handler before conditions or actions can mutate state. WHILE
must have a registered action handler; ENDWHILE is consumed as a control marker.
Unmatched or nested loop blocks fail before execution. The executor also ports
`JmpToLable`'s per-player goto counter and `GotoLable`'s 80 ms repeated-label
guard, including M2Share's historical unsigned tick-wrap expression.

This does not implement `TMerchant` or a complete FunctionNPC host. The M2 host
must still select/load script documents (including quest variants), register
real command handlers, provide object/variable resolution, and render NPC text
with game state. The current parser rejects preprocessing, encrypted data, and
merchant/quest metadata; unsupported command handlers fail closed. The check is
not evidence that the actual M2 service can execute its live NPC scripts.

Run the isolated check with:

```powershell
dotnet run --project GameOfGeeM2\CSharpPort\validation\wave26\npc_execution\NpcScriptExecution.Check.csproj -c Release
```
