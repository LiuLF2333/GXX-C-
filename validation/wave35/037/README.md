# Wave 35 / 037 — OnlineMsg file and combo-list boundaries

Compared `TfrmOnlineMsg.FormCreate` and `btnSendClick` with the staged `OnlineMsgForm` implementation and the DFM's simple-style combo box.

The Delphi form loads `MsgList.txt` with `TStringList.LoadFromFile` or creates it with `SaveToFile`, without a local exception handler. The C# constructor previously caught I/O and access errors during either operation and continued opening the form. It now propagates these failures, preserving the source initialization boundary.

The send-button handler uses VCL `ComboBoxMsg.Items.IndexOf`. Delphi documents `TCustomComboBoxStrings.IndexOf` as exact-match lookup, and `TStrings.IndexOf` as case-insensitive. The managed `ComboBox.ObjectCollection.IndexOf` is case-sensitive. The C# form now uses an ordinal case-insensitive exact lookup to avoid inserting duplicate message text solely because casing changed.

The focused Release check uses a fake host, temporary files, and reflection against the private form handlers. It verifies source anchors, load/save failure propagation, and reuse of a casing-variant combo entry. It does not send a message to a game service or open production configuration.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave35/037/OnlineMsgBoundaries.Check.csproj -c Release -p:NuGetAudit=false
```

The form remains a managed host adapter. This check does not claim integration with the live M2 engine or the complete Delphi form runtime.
