# Wave 37 task 011 — NPC handler exception boundaries

The check compares only the existing dispatch/execution subset in
`staged/M2Engine/HandleNpcCmds.cs` with `M2Engine/HandleNpcCmds.pas`. Delphi logs
exceptions thrown by registered condition and action handlers, then rethrows
them. Exceptions from plugin hooks propagate without that handler log. Within
the action loop, the WHILE-header handler is outside the Delphi logging block,
while registered handlers in the loop body are inside it. The C# wrapper now
keeps those boundaries distinct.

The isolated fakes verify AND and OR condition handlers, condition plugin hooks,
regular action handlers, action plugin hooks, and both WHILE handler sites. A
source-shape check confirms the corresponding Delphi try/except and call order.
The project compiles only `HandleNpcCmds.cs` and does not connect a game host,
service, native plugin, BASS, or Common/Component code.

The command-specific handlers, world-object resolution, parameter expansion,
and plugin implementation remain host responsibilities. This validation does
not claim that unsupported NPC commands execute or that the staged slice is a
full server integration.

Run it from the repository root with:

```powershell
dotnet run --project GameOfGeeM2\CSharpPort\validation\wave37\011\HandleNpcCmdsExceptionBoundary.Check.csproj -c Release
```
