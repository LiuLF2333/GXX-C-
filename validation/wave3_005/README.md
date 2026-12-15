# LuaActor migration slice

The Delphi unit registers only `TActor.gold` and `TActor.levelup`. The C# port preserves their Lua stack return counts, reads/writes the host actor state through `ILuaBaseActor`, invokes `GoldChanged` through the player-specific `ILuaPlayableActor` contract, and resolves the `levelup` object event using the actual registered actor. Existing-instance registration and the explicitly callable delegate click handler are represented through `ILuaActorApi`.

The source's Lua constructor is commented out, as is the delegate's native `OnClick` subscription/unsubscription. Accordingly, this port does not create actors from Lua and reports no native click hook; its handler can only be called by a host that routes clicks separately. The unregistered `RecalcAbilitys`, `ReAlive`, and visual properties remain unregistered.

The independent test uses a fake Lua adapter to verify the member table, stack contracts, player callback, object-event name/arguments, existing-instance bridge, and the source's write-before-cast behavior for non-player actors. It does not test a live Lua runtime binding.
