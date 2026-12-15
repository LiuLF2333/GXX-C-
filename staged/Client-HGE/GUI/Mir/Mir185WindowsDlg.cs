using System;
using System.Collections.Generic;
using System.IO;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

namespace GameOfGeeM2.CSharp.ClientHge.GUI.Mir;

public enum Mir185ImageType { PrguseWil, Prguse3Wil }
public enum Mir185ClickSound { None, Stone, Glass, Normal }

/// <summary>State shared by the inherited SerialWindows controls used by T185Windows.</summary>
public interface IMir185Control
{
    bool Visible { get; set; }
    int Left { get; set; }
    int Top { get; set; }
}

public interface IMir185TabSheet : IMir185Control
{
    bool TabVisible { get; set; }
}

public interface IMir185ImageButton : IMir185Control
{
    Mir185ImageType ImageType { get; set; }
    int Up { get; set; }
    int Hot { get; set; }
    int Down { get; set; }
    int Disabled { get; set; }
    int Checked { get; set; }
    bool Designing { get; set; }
    Action<IMir185ImageButton>? OnPaint { get; set; }
    Action<IMir185ImageButton>? OnGetImage { get; set; }
    Action<object?, int, int>? OnClick { get; set; }
    Action<object?, Mir185ClickSound>? OnClickSound { get; set; }
    Mir185ClickSound ClickCount { get; set; }
    void AddOwnedButton(IMir185ImageButton button);
}

public interface IMir185Host
{
    GuiClientVersion ClientVersion { get; set; }
    IReadOnlyDictionary<string, IMir185Control> Controls { get; }
    Action<object?, Mir185ClickSound>? LoginNewClickSound { get; }
    void BaseLoadFromStream(Stream stream);
    IMir185ImageButton CreateImageButton(IMir185ImageButton owner);
}

/// <summary>
/// C# behavior port of the 1.85 SerialWindows specialization. The large inherited DirectX
/// control tree and image renderer remain supplied by IMir185Host.
/// </summary>
public sealed class T185Windows
{
    private readonly IMir185Host _host;
    private IMir185ImageButton? _previous;
    private IMir185ImageButton? _next;

    public T185Windows(IMir185Host host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _host.ClientVersion = GuiClientVersion.Cv185;
    }

    public IMir185ImageButton? PreviousButton => _previous;
    public IMir185ImageButton? NextButton => _next;

    public void LoadFromStream(Stream memoryStream)
    {
        ArgumentNullException.ThrowIfNull(memoryStream);
        _host.BaseLoadFromStream(memoryStream);

        IMir185ImageButton login = Button("DLogin");
        Control("DImageButtonAccount").Visible = false;
        Control("DImageButtonPassWord").Visible = false;
        login.ImageType = Mir185ImageType.PrguseWil;
        login.Up = 60;

        ConfigurePressedButton("DLoginOK", 62, 169, 163);
        ConfigurePressedButton("DLoginNew", 61, 25, 207);
        ConfigurePressedButton("DLoginChgPw", 53, 130, 207);
        Control("DLoginClose").Left = 252;
        Control("DLoginClose").Top = 28;
        Control("DEdId_").Left = 98;
        Control("DEdId_").Top = 85;
        Control("DEdPasswd_").Left = 98;
        Control("DEdPasswd_").Top = 117;

        string[] hiddenTitleControls =
        {
            "DBottomLeftImageButton1", "DMerchantDlgHelp_", "DChangeState",
            "DSWTitleActive", "DSWTitleButton1", "DSWTitleButton2", "DSWTitleButton3",
            "DSWTitleButton4", "DSWTitlePageUp", "DSWTitlePageDown",
            "DSUSTitleActive", "DSUSTitleButton1", "DSUSTitleButton2", "DSUSTitleButton3",
            "DSUSTitleButton4", "DSUSTitlePageUp", "DSUSTitlePageDown"
        };
        foreach (string name in hiddenTitleControls)
            Control(name).Visible = false;

        ConfigureImage("DUserState1", Mir185ImageType.Prguse3Wil, 207);
        IMir185ImageButton stateWindow = Button("DStateWin");
        stateWindow.ImageType = Mir185ImageType.Prguse3Wil;
        stateWindow.Up = 207;

        // The original allocates a fresh pair each time LoadFromStream runs and assigns them
        // to the state window without freeing an older pair. Preserve that lifecycle behavior.
        _previous = _host.CreateImageButton(stateWindow);
        _next = _host.CreateImageButton(stateWindow);
        stateWindow.AddOwnedButton(_previous);
        stateWindow.AddOwnedButton(_next);
        ConfigureArrow(_previous, 373, 128, DPrevStateClick);
        ConfigureArrow(_next, 372, 187, DNextStateClick);

        ((IMir185TabSheet)Control("DStateTabSheet5")).TabVisible = false;
        Control("DMerchantDlgHelp_").Visible = false;
        Control("DRecallHero").Visible = false;
        Control("DMyHeroState").Visible = false;
        Control("DMyHeroBag").Visible = false;
        Control("DRecallDeputyHero").Visible = false;
    }

    public void DPrevStateClick(object? sender, int x, int y)
    {
        _ = sender;
        _ = x;
        _ = y;
        IMir185PageControl pageControl = PageControl();
        pageControl.ActivePageIndex = pageControl.ActivePageIndex <= 0
            ? 3
            : pageControl.ActivePageIndex - 1;
    }

    public void DNextStateClick(object? sender, int x, int y)
    {
        _ = sender;
        _ = x;
        _ = y;
        IMir185PageControl pageControl = PageControl();
        pageControl.ActivePageIndex = pageControl.ActivePageIndex >= 3
            ? 0
            : pageControl.ActivePageIndex + 1;
    }

    private void ConfigurePressedButton(string name, int down, int left, int top)
    {
        IMir185ImageButton button = Button(name);
        button.ImageType = Mir185ImageType.PrguseWil;
        button.Up = -1;
        button.Down = down;
        button.OnPaint = null;
        button.Left = left;
        button.Top = top;
    }

    private void ConfigureImage(string name, Mir185ImageType imageType, int up)
    {
        IMir185ImageButton button = Button(name);
        button.ImageType = imageType;
        button.Up = up;
    }

    private void ConfigureArrow(IMir185ImageButton button, int down, int top,
        Action<object?, int, int> onClick)
    {
        button.Designing = false;
        button.OnGetImage = Button("DStateWin").OnGetImage;
        button.ImageType = Mir185ImageType.PrguseWil;
        button.Down = down;
        button.Left = 7;
        button.Top = top;
        button.OnClick = onClick;
        button.OnClickSound = _host.LoginNewClickSound;
        button.ClickCount = Mir185ClickSound.Glass;
    }

    private IMir185Control Control(string name) => _host.Controls.TryGetValue(name, out IMir185Control? control)
        ? control
        : throw new KeyNotFoundException($"SerialWindows control '{name}' is not available.");

    private IMir185ImageButton Button(string name) => Control(name) as IMir185ImageButton
        ?? throw new InvalidOperationException($"SerialWindows control '{name}' is not an image button.");

    private IMir185PageControl PageControl() => Control("DStatePageControl") as IMir185PageControl
        ?? throw new InvalidOperationException("DStatePageControl does not implement IMir185PageControl.");
}

public interface IMir185PageControl : IMir185Control
{
    int ActivePageIndex { get; set; }
}
