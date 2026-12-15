# MirConfigDlg medicine-mode view slice

`MirConfigMedicineModeView.cs` is a disjoint user-observable slice of `Client-HGE/GameConfig/Mir/MirConfigDlg.pas`, limited to `RefUseItemConfigClick` and the visible-page portion of `RefUseItemConfig`. It does not modify or duplicate the Boss list, custom unbind-item, or config/INI slices.

The controller ports five-button selection, mode-0 potion labels/combobox visibility versus hero-mode labels/hidden normal-item comboboxes, the initialization guard, and the 205 versus classic client offsets. It emits a view description and delegates live settings/widget application through `IMirConfigMedicineModeHost`; the actual HGE widgets remain a host concern. Custom UI keeps its positioning and visibility while mode-specific labels and combo visibility still update, as in the source.

Run `dotnet run --project CSharpPort/validation/wave3_031_medicine_mode/MirConfigMedicineModeView.Check.csproj`. The checks cover button selection, mode values 0..4, initialization, normal/hero branches, both protection-collapsed states, 205 offsets, and custom-UI positioning.
