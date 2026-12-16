# Wave 35 / 042 — FSrvValue independent review

Independently reviewed `M2Engine/Forms/FSrvValue.pas` and its DFM against `staged/M2Engine/Forms/FSrvValue.cs`, including the numeric-boundary findings recorded by task 040. This pass made no production changes.

The review confirmed that the current settings model distinguishes M2Share's live `g_dwMonLimit = 30` value from the dialog's explicit reset value `10`. The test also checks that reset changes the numeric value while the form is open, enabling save, and that programmatic checkbox refresh follows Delphi's `OnClick` boundary. Save writes the historical false text `FLASE` and the `Setup/SendCompressDataToRunGate2` key, and omits the disabled reserved `AvailableBlock` field. The DFM and event methods agree on the explicit spin limits and minimum send-block clamp. Task 040's signed control and `LongWord` bit-pattern edges are covered by its own focused check.

The independent Release check uses only a fake in-memory host and source/DFM anchors. No server or user configuration is opened.

```powershell
dotnet run --project validation/wave35/042/FSrvValueReview.Check.csproj -c Release -p:NuGetAudit=false
```

The independent check passed, as did task 040's focused check, the updated legacy `port_079` check, and `manifest_045`. This remains a bounded settings-dialog review and does not establish integration with a running M2Server.
