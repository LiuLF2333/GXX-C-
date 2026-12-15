using System;
using System.Collections.Generic;
using System.IO;

namespace GameOfGeeM2.CSharp.ClientHge.GUI.Mir;

/// <summary>Image-index object used by the DirectX controls in TSerialWindows.</summary>
public interface IMirSequelImageIndex
{
    int ImageType { get; set; }
    int Up { get; set; }
    int Hot { get; set; }
    int Down { get; set; }
}

/// <summary>Window/control boundary exposed by the inherited SerialWindows host.</summary>
public interface IMirSequelControl
{
    int Left { get; set; }
    int Top { get; set; }
    IMirSequelImageIndex ImageIndex { get; }
}

/// <summary>
/// Supplies the inherited TSerialWindows controls and stream loader. Keys use the original
/// Delphi control names; scrollbar image keys are DChatMemo.PrevImageIndex, etc.
/// </summary>
public interface IMirSequelWindowsHost
{
    int ScreenWidth { get; }
    IMirSequelControl GetControl(string name);
    IMirSequelImageIndex GetImageIndex(string name);
    void BaseLoadFromStream(Stream stream);
}

/// <summary>Behavior port of the active code in Client-HGE/GUI/Mir/MirSequelDlg.pas.</summary>
public sealed class TSequelWindows
{
    // TImageType ordinal from DxComponents.pas: Prguse_wil=0 ... UI3_wil=15.
    public const int Ui3WilImageType = 15;
    private readonly IMirSequelWindowsHost _host;

    public TSequelWindows(IMirSequelWindowsHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        ClientVersion = "cvMirSequel";
    }

    public string ClientVersion { get; }

    public void LoadFromStream(Stream memoryStream)
    {
        ArgumentNullException.ThrowIfNull(memoryStream);
        _host.BaseLoadFromStream(memoryStream);

        SetUp("DLogin", 1);
        SetUp("DServerDlg", 0);
        // Source leaves the inherited DSelectChr image unchanged at exactly 1024 pixels.
        if (_host.ScreenWidth != 1024)
            SetUp("DSelectChr", 2);
        SetUp("DHeroStateDlg185", 10);

        SetStates("DMyBag", 30);
        SetStates("DMyMagic", 40);
        SetStates("DMyState", 50);
        SetStates("DVoice", 60);
        SetStates("DWeb", 80);
        SetStates("DBotMission", 90);
        SetStates("DActionLog", 521);
        SetStates("DControlHelp", 100);
        SetStates("DBotExit", 110);
        SetStates("DBotFriend", 120);
        SetStates("DBotTrade", 130);
        SetStates("DBotRank", 140);
        SetStates("DBotWhisper", 150);
        SetStates("DBotLogout", 160);
        SetStates("DBotGuild", 170);
        SetStates("DBotGroup", 190);
        SetStates("DBotMiniMap", 200);
        for (var i = 1; i <= 6; i++)
            SetStates($"DBotFunc{i}", 210 + i * 10);

        SetStates("DChatMemo.PrevImageIndex", 501, isImageIndex: true);
        SetStates("DChatMemo.NextImageIndex", 504, isImageIndex: true);
        SetStates("DChatMemo.BarImageIndex", 507, isImageIndex: true);
        // Delphi assigns only Up for the scroll thumb, leaving inherited Hot/Down intact.
        SetUp("DChatMemo.ScrollImageIndex", 500, isImageIndex: true);

        // Delphi applies these offsets on every LoadFromStream invocation (not idempotent).
        Offset("DMyBag", -14, -10);
        Offset("DMyMagic", -14, -12);
        Offset("DMyState", -14, -12);
        Offset("DVoice", -14, -12);
    }

    private void SetUp(string name, int up, bool isImageIndex = false)
    {
        var image = isImageIndex ? _host.GetImageIndex(name) : _host.GetControl(name).ImageIndex;
        image.ImageType = Ui3WilImageType;
        image.Up = up;
    }

    private void SetStates(string name, int up, bool isImageIndex = false)
    {
        var image = isImageIndex ? _host.GetImageIndex(name) : _host.GetControl(name).ImageIndex;
        image.ImageType = Ui3WilImageType;
        image.Up = up;
        image.Hot = up + 1;
        image.Down = up + 2;
    }

    private void Offset(string name, int left, int top)
    {
        var control = _host.GetControl(name);
        control.Left = unchecked(control.Left + left);
        control.Top = unchecked(control.Top + top);
    }
}
