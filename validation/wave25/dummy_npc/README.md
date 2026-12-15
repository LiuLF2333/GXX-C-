# ObjDummy NPC runtime boundary

The Delphi dummy hooks call the global `g_FunctionNPC` (`TMerchant`, a `TNormNpc` subclass) and increment `TPlayObject.m_nScriptGotoCount` before jumping to `@DummyStart`, `@DummyStop`, `@Run`, and `@Walk` labels. The implementation is in `M2Engine/ObjNpc.pas`: `TNormNpc.GotoLable` is the entry point and dispatches the loaded script records through the NPC condition/action engines.

The staged C# tree has `NpcInteractionState`, `NpcActionCmd`, and `TNormNpc` condition data, but no `TMerchant` or loaded saying-record/script interpreter. `TDummyObject` now requires an `IDummyNpcRuntime` host at construction and dispatches labels through it; the interface is a real dependency boundary and does not provide a default or no-op implementation.

This is an explicit runtime dependency. The migration must not add a null global, a no-op `GotoLabel`, or a success return to make `StagedAudit` compile. `StagedAudit` can compile once a concrete host supplies `IDummyNpcRuntime`; until the M2 NPC script host and object graph are migrated, these label calls remain a runtime integration blocker.
