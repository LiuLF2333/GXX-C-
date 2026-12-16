# Wave32/014

Compared `M2Engine/ObjFireDragon.pas` with `staged/M2Engine/ObjFireDragon.cs`, focusing on the fire-dragon guard-light sequence. Delphi checks that the monster list is nonempty before calling `Random(6)`. The C# port previously consumed a random value even for an empty list. Moved the random selection inside the nonempty-list branch.

`ObjFireDragonGuardSelection.Check.csproj` verifies the Delphi source ordering and checks the production C# behavior with an empty monster list. Release validation passed.

The Delphi `Randomize` reseeding call remains represented by the injected host random service rather than a separate reseed operation. This audit does not attempt to reproduce Delphi's process-global pseudo-random generator state.
