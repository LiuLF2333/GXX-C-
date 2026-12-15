# Wave 30 / 010 — CustomActor Saying target gate

`CustomActor.pas` lines 845–939 put the `m_Saying` loop inside the target-effect configuration check. The C# port now uses that same boundary. The focused runtime check verifies that Saying IDs are ignored when the gate is false and receive target effects when it is true. It also checks that Saying effects retain a null `MagOwner`.

Run the focused check with `dotnet run --project validation/wave30/010/CustomActorSayingGate.Check.csproj --configuration Release`.

The existing broader `validation/custom_actor/CustomActor.Check.csproj` was updated to match the same condition. It verifies that the disabled gate suppresses Saying effects, an enabled gate permits them, and hexadecimal Saying IDs remain supported. Both checks passed in Release configuration.
