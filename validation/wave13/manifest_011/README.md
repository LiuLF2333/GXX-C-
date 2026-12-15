# Wave 13 manifest 011

Run the strict Release check from `GameOfGeeM2`:

```powershell
dotnet run --project CSharpPort/validation/wave13/manifest_011/Manifest011.Check.csproj --configuration Release
```

The check validates the five exact manifest mappings and exercises each available staged candidate against its Pascal source. It covers the Structure editor's tree and magnetic-window routing, DxImageButtonEx caption tokens, config-dialog registration/routing and JSY's source-backed defaults and auto-magic interval. The project treats compiler warnings as errors.

The caption-token check found one uncovered ordering difference: the Delphi parser appends pending text before it adds a recognized image token, while the C# parser added the image first. The production parser now flushes pending text immediately before adding each recognized image token. Wave9/097 covers case-insensitive markup matching, but did not cover this token ordering; wave12 and the other completed wave13 manifests do not cover these behaviors.

`Client-HGE/GameConfig/Mir/MirConfigDlg.pas` is the fifth assigned source and has no staged candidate in `audit-assignments.json`; it remains a scope gap and is checked only for assignment/source presence. No Mir dialog behavior is inferred from the absence of a candidate.
