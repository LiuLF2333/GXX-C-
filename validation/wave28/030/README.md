# LoginGate receive-buffer capacity check

The Delphi `TClientThread.ReaderDone` code computes the next receive length as the remaining capacity in the 128 KiB buffer and caps it at 32 KiB. The managed receive loop previously always requested 32 KiB, so a partially full buffer with less than 32 KiB remaining could discard unread bytes before reaching capacity.

The loop now limits each socket receive to the remaining capacity. When the buffer is exactly full, it applies the Delphi reset behavior before starting the next receive.

Run the loopback regression check with:

```powershell
dotnet run --project GameOfGeeM2/CSharpPort/validation/wave28/030/ClientThread.ReceiveBuffer.Check.csproj -c Release
```
