# Wave 30 / 010 — CustomActor Saying target gate

`CustomActor.pas` lines 845–939 put the `m_Saying` loop inside the target-effect configuration check. The C# port now uses that same boundary. The focused runtime check verifies that Saying IDs are ignored when the gate is false and receive target effects when it is true. It also checks that Saying effects retain a null `MagOwner`.

Run with `dotnet run --project validation/wave30/010/CustomActorSayingGate.Check.csproj --configuration Release`.

The existing broad check in `validation/custom_actor/Program.cs` lines 30–44 asserts that Saying effects are created while the target configuration is disabled. That assertion conflicts with the Delphi condition above and is left unchanged for the parent agent to reconcile during acceptance.
