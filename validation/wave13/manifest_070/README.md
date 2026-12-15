# Wave13 manifest 070

Run `dotnet run --project validation/wave13/manifest_070/Manifest070.Check.csproj -c Release` from `GameOfGeeM2/CSharpPort`.

The validator checks the exact task 070 manifest mappings, directly source-backed portions of the four MakeGameLogin candidates, and all five candidate/source file-presence pairs. The assigned `MakeGameLogin\DelphiSource\Main.pas` mapping points to `staged\Client-HGE\DxComponent\Main.cs`, which declares the Client-HGE GUI editor model and does not implement MakeGameLogin's `TFrmMain`. The validator detects and records that mapping mismatch; it does not treat the Client-HGE port as evidence of a MakeGameLogin Main port.

Registration checks cover class-name metadata only. They do not load Delphi VCL or third-party controls.
