# MirConfigDlg custom unbind item slice

`MirConfigUnbindItems.cs` is a disjoint behavior slice from `Client-HGE/GameConfig/Mir/MirConfigDlg.pas`; it does not repeat the Boss/GJ-monster name-list slice in `MirConfigBossLists.cs`.

The implementation ports the custom unbind-item row model and editor operations, the original `TUnBindItemType` numeric values, the UI combo remapping (Book combo choice maps to `Special + SpecialMp`; Poison choice maps to Book), the `type/item/bind/special` persistence format, and the HP/MP protection dropdown filtering for the four book/logout-protection combinations. File access, warnings, medicine mode, and live widget updates stay behind `IMirConfigUnbindItemsHost`.

The source uses `TStringList`/`GetValidStr3_Ex`; the latter skips leading `/` characters while extracting fields. The port preserves this parser quirk, permits duplicate names, does not trim editor input, accepts persisted enum values 1 through 4 only, and only writes the special-MP flag when the type is Special. Supply the deployment's Delphi-compatible text encoding through the constructor; the default Latin-1 encoding keeps tests deterministic.

Run `dotnet run --project CSharpPort/validation/wave3_031/MirConfigUnbindItems.Check.csproj`. The checks cover load/save, malformed records, enum mappings, add/edit/delete/selection state, both-protection clearing, each dropdown filtering branch, and `小退` ordering.
