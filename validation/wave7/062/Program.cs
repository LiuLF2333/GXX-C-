using GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

// The Delphi body is `begin end` (one RETN byte); it does not dereference Sender,
// mutate UI state, or call any helper. Exercise null and arbitrary event senders.
UpdateGateLegacyButton1Click.OnClick(null);
UpdateGateLegacyButton1Click.OnClick(new object());
Console.WriteLine("empty legacy btn1Click differential check passed");
