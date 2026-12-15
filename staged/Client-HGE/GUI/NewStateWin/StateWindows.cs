using System;

namespace GameOfGeeM2.CSharp.ClientHge.NewStateWin;

/// <summary>
/// Player facts consumed by the migrated state-window controller. Rendering and
/// game objects stay in the Delphi host until those client systems are ported.
/// </summary>
public readonly record struct StateWindowCharacter(
    bool IsMale,
    bool TrainingInnerPower,
    bool TrainingMeridians,
    string Name,
    int NameColor);

public readonly record struct StateWindowUser(
    bool IsHero,
    bool HideTabSheet5,
    bool HideTabSheet2,
    bool IsMale,
    string Name,
    int NameColor,
    string GuildName,
    string GuildRankName,
    bool JewelryBoxOpen,
    bool ShowGodBless);

/// <summary>Screen-space geometry for the ordinary and extended state panels.</summary>
public sealed class StatePanelGeometry
{
    public int Left { get; set; }
    public int Top { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
}

/// <summary>
/// Minimal boundary to the client scene. StateWindows.pas paints DX/HGE controls
/// and reads mutable player objects directly; those operations remain host calls.
/// </summary>
public interface IStateWindowsHost
{
    StateWindowCharacter? Self { get; }
    StateWindowCharacter? Hero { get; }
    StateWindowUser CurrentUser { get; }
    bool ShowExtendedPanelByDefault { get; }
    int ScreenWidth { get; }

    void RefreshSelfFashionAndJewelry();
    void RefreshHeroFashionAndJewelry();
    void RefreshUserFashionAndJewelry();
    void RefreshExtendedPanel();
    void ClearTitleHint();
}

/// <summary>
/// Port of the lifecycle and navigation slice of TStateWindows. The original
/// unit is a 14k-line DX/HGE UI implementation loaded from compressed ZDAT assets;
/// rendering, control construction, inventory/magic painting and game actions
/// remain in the Delphi host. This class carries the state transitions that can
/// be verified independently of those runtime types.
/// </summary>
public sealed class StateWindows
{
    private readonly IStateWindowsHost _host;

    public StateWindows(IStateWindowsHost host, int selfWidth, int selfHeight,
        int extendedWidth, int extendedHeight)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        SelfPanel = new StatePanelGeometry { Width = selfWidth, Height = selfHeight };
        ExtendedPanel = new StatePanelGeometry { Width = extendedWidth, Height = extendedHeight };
    }

    public bool Initialized { get; private set; }
    public bool SelfVisible { get; private set; }
    public bool HeroVisible { get; private set; }
    public bool UserVisible { get; private set; }
    public bool ExtendedVisible { get; private set; }
    public bool ExtendedButtonOpen { get; private set; }
    public bool JewelryBoxVisible { get; private set; }
    public bool GodBlessVisible { get; private set; }
    public int SelectedPetIndex { get; set; }
    public int SelfMagicIndex { get; private set; }
    public int SelfInnerMagicIndex { get; private set; }
    public int HeroMagicIndex { get; private set; }
    public int HeroInnerMagicIndex { get; private set; }
    public int SelfTitleIndex { get; private set; }
    public int UserTitleIndex { get; private set; }
    public int HeroTitleIndex { get; private set; }
    public int SelfMainPageIndex { get; private set; }
    public int SelfBasicPageIndex { get; private set; }
    public int HeroMainPageIndex { get; private set; }
    public bool[] SelfMainTabsVisible { get; } = [true, false, false];
    public bool[] HeroMainTabsVisible { get; } = [true, false, false];
    public bool[] UserTabsVisible { get; } = [true, true, true];
    public string SelfName { get; private set; } = string.Empty;
    public int SelfNameColor { get; private set; }
    public bool SelfIsMale { get; private set; }
    public string HeroName { get; private set; } = string.Empty;
    public int HeroNameColor { get; private set; }
    public string UserName { get; private set; } = string.Empty;
    public int UserNameColor { get; private set; }
    public string UserRankName { get; private set; } = string.Empty;
    public bool UserIsMale { get; private set; }
    public StatePanelGeometry SelfPanel { get; }
    public StatePanelGeometry ExtendedPanel { get; }

    public void Initialize() => Initialized = true;

    /// <summary>Matches TStateWindows.Close, including its uninitialized no-op.</summary>
    public void Close()
    {
        if (!Initialized) return;

        SelfMagicIndex = 0;
        SelfInnerMagicIndex = 0;
        HeroMagicIndex = 0;
        HeroInnerMagicIndex = 0;
        SelfTitleIndex = 0;
        UserTitleIndex = 0;
        HeroTitleIndex = 0;
        SelfVisible = false;
        UserVisible = false;
        HeroVisible = false;
        ExtendedVisible = false;
        ExtendedButtonOpen = false;
        JewelryBoxVisible = false;
        GodBlessVisible = false;
        SelectedPetIndex = -1;
        _host.ClearTitleHint();
    }

    public void OpenStateWinDlg()
    {
        if (!Initialized) return;
        SelfVisible = true;
        ExtendedButtonOpen = false;
    }

    public void CloseStateWinDlg()
    {
        if (!Initialized) return;
        SelfVisible = false;
        ExtendedVisible = false;
        ExtendedButtonOpen = false;
        _host.ClearTitleHint();
    }

    public void OpenUserState1Dlg()
    {
        if (Initialized) UserVisible = true;
    }

    public void CloseUserState1Dlg()
    {
        if (!Initialized) return;
        UserVisible = false;
        _host.ClearTitleHint();
    }

    public void CloseHeroStateWinDlg()
    {
        if (!Initialized) return;
        HeroVisible = false;
        _host.ClearTitleHint();
    }

    /// <summary>Toggle character status; a missing character leaves all state untouched.</summary>
    public void OpenMyStatus()
    {
        if (!Initialized || _host.Self is not { } self) return;
        SelfVisible = !SelfVisible;
        if (!SelfVisible)
        {
            ExtendedVisible = false;
            ExtendedButtonOpen = false;
            return;
        }

        SelfMainPageIndex = 0;
        SelfBasicPageIndex = 0;
        SetSelfMainTabs(self);
        SelfIsMale = self.IsMale;
        _host.RefreshSelfFashionAndJewelry();
        SelfName = self.Name;
        SelfNameColor = self.NameColor;
        MaybeOpenExtendedPanel();
    }

    /// <summary>Toggle directly to the character's magic page, preserving source page semantics.</summary>
    public void OpenMyMagic()
    {
        if (!Initialized || _host.Self is not { } self) return;
        SelfVisible = !SelfVisible;
        if (!SelfVisible)
        {
            ExtendedVisible = false;
            ExtendedButtonOpen = false;
            return;
        }

        SelfMainPageIndex = 0;
        SelfBasicPageIndex = 5;
        SetSelfMainTabs(self);
        MaybeOpenExtendedPanel();
    }

    public void OpenHeroStateWinDlg()
    {
        if (!Initialized || _host.Hero is not { } hero) return;
        HeroVisible = !HeroVisible;
        if (!HeroVisible) return;

        SetHeroMainTabs(hero);
        _host.RefreshHeroFashionAndJewelry();
        HeroMainPageIndex = 0;
        HeroName = hero.Name;
        HeroNameColor = hero.NameColor;
    }

    public void OpenUserState()
    {
        if (!Initialized) return;
        var user = _host.CurrentUser;
        UserTabsVisible[2] = !user.HideTabSheet5;
        UserTabsVisible[1] = !user.HideTabSheet2;
        UserIsMale = user.IsMale;
        _host.RefreshUserFashionAndJewelry();
        UserName = user.Name;
        UserNameColor = user.NameColor;
        UserRankName = user.GuildName + " " + user.GuildRankName;
        JewelryBoxVisible = user.JewelryBoxOpen;
        GodBlessVisible = user.ShowGodBless;
        UserVisible = true;
    }

    public void SetSelfMainTabs(StateWindowCharacter self)
    {
        SelfMainTabsVisible[0] = true;
        SelfMainTabsVisible[1] = self.TrainingInnerPower || self.TrainingMeridians;
        SelfMainTabsVisible[2] = self.TrainingMeridians;
    }

    public void SetHeroMainTabs(StateWindowCharacter hero)
    {
        HeroMainTabsVisible[0] = true;
        HeroMainTabsVisible[1] = hero.TrainingInnerPower || hero.TrainingMeridians;
        HeroMainTabsVisible[2] = hero.TrainingMeridians;
    }

    /// <summary>
    /// Mirrors the meridian UI's tab-to-data order: 0 always shown, then data
    /// slots 4, 0, 1, 2 unlock tabs 1..4 when their fifth acupoint is open.
    /// </summary>
    public static bool[] MeridianTabVisibility(ReadOnlySpan<int> fifthAcupointByDataIndex)
    {
        if (fifthAcupointByDataIndex.Length < 5)
            throw new ArgumentException("Five meridian entries are required.", nameof(fifthAcupointByDataIndex));

        return [true,
            fifthAcupointByDataIndex[4] > 0,
            fifthAcupointByDataIndex[0] > 0,
            fifthAcupointByDataIndex[1] > 0,
            fifthAcupointByDataIndex[2] > 0];
    }

    /// <summary>Delphi-compatible page caption/index adjustment for the six-button magic grid.</summary>
    public static MagicPageState CalculateMagicPage(int index, int itemCount, int pageSize)
    {
        if (pageSize <= 0) throw new ArgumentOutOfRangeException(nameof(pageSize));
        if (itemCount <= 0) return new MagicPageState(index, 0, 0);

        var page = ((index + 1) / pageSize) + 1; // C# and Delphi integer division both truncate toward zero.
        var pageCount = itemCount / pageSize;
        if (itemCount % pageSize > 0) pageCount++;
        if (pageCount <= 0) pageCount = 1;

        if (page > pageCount)
        {
            page = pageCount;
            if (index > 0) index -= pageSize;
            if (index < 0) index = 0;
        }

        return new MagicPageState(index, page, pageCount);
    }

    public MagicPageState UpdateSelfMagicPage(int itemCount, bool oldSerialWindows, int windowType)
    {
        var pageSize = oldSerialWindows && windowType == 0 ? 5 : 6;
        var result = CalculateMagicPage(SelfMagicIndex, itemCount, pageSize);
        SelfMagicIndex = result.Index;
        return result;
    }

    public MagicPageState UpdateInnerMagicPage(int itemCount, bool hero = false)
    {
        if (hero)
        {
            var result = CalculateMagicPage(HeroInnerMagicIndex, itemCount, 6);
            HeroInnerMagicIndex = result.Index;
            return result;
        }

        var selfResult = CalculateMagicPage(SelfInnerMagicIndex, itemCount, 6);
        SelfInnerMagicIndex = selfResult.Index;
        return selfResult;
    }

    /// <summary>
    /// The original positions the side panel beside the character panel and only
    /// moves the character panel left when its right edge would exceed the screen.
    /// It does not clamp a negative left coordinate.
    /// </summary>
    public bool SetExtendedPanelOpen(bool open)
    {
        if (!Initialized) return false;
        ExtendedButtonOpen = open;
        if (!open)
        {
            ExtendedVisible = false;
            return true;
        }

        PositionExtendedPanel();
        ExtendedVisible = true;
        _host.RefreshExtendedPanel();
        return true;
    }

    private void MaybeOpenExtendedPanel()
    {
        if (!_host.ShowExtendedPanelByDefault) return;
        ExtendedButtonOpen = true;
        PositionExtendedPanel();
        ExtendedVisible = true;
        _host.RefreshExtendedPanel();
    }

    private void PositionExtendedPanel()
    {
        if (SelfPanel.Left + SelfPanel.Width + ExtendedPanel.Width > _host.ScreenWidth)
            SelfPanel.Left = _host.ScreenWidth - SelfPanel.Width - ExtendedPanel.Width;
        ExtendedPanel.Left = SelfPanel.Left + SelfPanel.Width;
        ExtendedPanel.Top = SelfPanel.Top;
    }
}

public readonly record struct MagicPageState(int Index, int Page, int PageCount);
