using System.Globalization;
using GameOfGeeM2.CSharp.ClientHge;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SDK.pas"));
Check(source.Contains("SCREENWIDTH:Integer = 1024", StringComparison.Ordinal), "Pascal SCREENWIDTH anchor");
Check(source.Contains("SCREENHEIGHT:Integer = 768", StringComparison.Ordinal), "Pascal SCREENHEIGHT anchor");
Check(source.Contains("HALF_SPEED_INTERVALS_COUNT = 200", StringComparison.Ordinal), "Pascal speed anchor");
Check(source.Contains("NEWOPUIIMAGEFILE:string = 'Resources\\Data\\NewopUI.pak'", StringComparison.Ordinal), "Pascal UI path anchor");
Check(ClientSdkGlobalState.ScreenWidth == 1024 && ClientSdkGlobalState.ScreenHeight == 768, "SDK dimensions");
Check(ClientSdkGlobalState.MapSurfaceWidth == 1024 && ClientSdkGlobalState.MapSurfaceHeight == 768, "map dimensions");
Check(ClientSdkGlobalState.SpeedIntervalsCount == 401, "speed interval count");
Check(ClientSdkGlobalState.DefaultTestModeUiPath == @".\Gui\", "test-mode GUI root");

var state = new ClientSdkGlobalState();
state.SetGlobalVersion(new DateTimeOffset(2024, 2, 29, 12, 30, 0, TimeSpan.Zero), static value => "enc:" + value);
Check(state.Version == "enc:版本:2024-02-29", "build version formatting and encryption callback");
Check(state.ClientVersion == 20240229, "numeric client version");

state.SetGlobalVersion(new DateTimeOffset(2024, 2, 29, 20, 30, 0, TimeSpan.Zero), static value => value);
Check(state.Version == "版本:2024-03-01" && state.ClientVersion == 20240301,
    "PE build timestamp follows Delphi's UTC+8 date rollover");

state.SetGlobalVersion(new DateTimeOffset(1899, 1, 1, 0, 0, 0, TimeSpan.Zero), static value => value);
Check(state.ClientVersion == 18990101, "valid numeric build date");

Console.WriteLine("Client SDK global-state checks passed.");
