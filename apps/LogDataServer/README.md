# LogDataServer executable

Build with `dotnet build apps/LogDataServer/LogDataServer.App.csproj -c Release -p:TreatWarningsAsErrors=true`.

The default Windows Forms entry point reads `LogData.ini` from the current working directory, receives game log datagrams over UDP, writes the legacy `.nlf` records under the configured `BaseDir`, and serves authenticated log queries over TCP when `ControlPort` is nonzero. `ControlIP.txt` is read beside the selected INI. Use **查询日志** to open the migrated local log browser.

For service and protocol smoke tests without opening the UI, run:

```text
GameOfGeeM2.LogDataServer.exe --headless --ini <path-to-LogData.ini>
```

Headless mode prints the bound endpoints and runs until the process is stopped. Add `--duration-seconds <n>` for a bounded startup check. `Port=0` asks Windows for an available UDP port; remote TCP queries are enabled by a positive `ControlPort`.

The original WM_COPYDATA/GameCenter process integration is not part of this standalone application. The listener and local `.nlf` path are real; deployment still needs its existing game-server sender, remote query client, and desired GameCenter integration settings for end-to-end production use.
