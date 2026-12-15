using GameOfGeeM2.CSharp.ClientHge.NewStateWin;

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

var host = new StateHost { SelfValue = new(false, false, false, "Alice", 42), ScreenWidthValue = 800, ShowExtended = true };
var state = new StateWindows(host, selfWidth: 250, selfHeight: 440, extendedWidth: 180, extendedHeight: 440);
state.OpenMyStatus();
Check(!state.SelfVisible, "uninitialized status should do nothing");
state.SelfPanel.Left = 500;
state.Initialize();
state.OpenMyStatus();
Check(state.SelfVisible && state.SelfName == "Alice" && !state.SelfIsMale, "self opens and refreshes name/sex");
Check(state.ExtendedVisible && state.ExtendedButtonOpen, "default extended panel opens with self status");
Check(state.SelfPanel.Left == 370 && state.ExtendedPanel.Left == 620 && state.ExtendedPanel.Top == 0, "extended panel is positioned by screen edge");
Check(host.SelfRefreshes == 1 && host.ExtendedRefreshes == 1, "self and extension refresh callbacks");
state.OpenMyStatus();
Check(!state.SelfVisible && !state.ExtendedVisible && !state.ExtendedButtonOpen, "status toggle closes extension");
state.OpenMyMagic();
Check(state.SelfVisible && state.SelfMainPageIndex == 0 && state.SelfBasicPageIndex == 5, "magic opens the sixth inner page");
state.CloseStateWinDlg();
Check(!state.SelfVisible && !state.ExtendedVisible && host.HintClears == 1, "close state clears hint");

state.SetSelfMainTabs(new(false, true, false, "", 0));
Check(state.SelfMainTabsVisible.SequenceEqual(new[] { true, true, false }), "inner power exposes two tabs");
state.SetSelfMainTabs(new(false, false, true, "", 0));
Check(state.SelfMainTabsVisible.SequenceEqual(new[] { true, true, true }), "meridian training exposes all three tabs");

host.HeroValue = new(true, false, true, "Hero", 7);
state.OpenHeroStateWinDlg();
Check(state.HeroVisible && state.HeroName == "Hero" && state.HeroMainTabsVisible.SequenceEqual(new[] { true, true, true }), "hero toggle and page visibility");
state.OpenHeroStateWinDlg();
Check(!state.HeroVisible, "hero toggle closes");

host.User = new(true, HideTabSheet5: true, HideTabSheet2: false, true, "Guest", 9, "Guild", "Rank", true, false);
state.OpenUserState();
Check(state.UserVisible && !state.UserTabsVisible[2] && state.UserTabsVisible[1], "hero guest tab masks");
Check(state.UserRankName == "Guild Rank" && state.JewelryBoxVisible && !state.GodBlessVisible, "user title and item panels");

var tabs = StateWindows.MeridianTabVisibility(new[] { 11, 0, 12, 13, 14 });
Check(tabs.SequenceEqual(new[] { true, true, true, false, true }), "meridian data slots map into visible tab order");
Check(StateWindows.MeridianTabVisibility(new[] { 0, 0, 0, 0, 0 }).SequenceEqual(new[] { true, false, false, false, false }), "base meridian is always visible");

var page = StateWindows.CalculateMagicPage(index: 12, itemCount: 13, pageSize: 6);
Check(page == new MagicPageState(12, 3, 3), "legacy magic page calculation");
page = StateWindows.CalculateMagicPage(index: 20, itemCount: 7, pageSize: 6);
Check(page == new MagicPageState(14, 2, 2), "legacy one-page rewind is one page-size");
Check(StateWindows.CalculateMagicPage(0, 0, 6) == new MagicPageState(0, 0, 0), "empty page list");

state.Close();
Check(!state.SelfVisible && !state.HeroVisible && !state.UserVisible && state.SelectedPetIndex == -1, "global close resets dialogs and pet selection");
Check(state.SelfMagicIndex == 0 && state.HeroInnerMagicIndex == 0, "global close resets magic positions");
Console.WriteLine("StateWindows behavior checks passed.");

sealed class StateHost : IStateWindowsHost
{
    public StateWindowCharacter? SelfValue { get; set; }
    public StateWindowCharacter? HeroValue { get; set; }
    public StateWindowUser User { get; set; }
    public bool ShowExtended { get; set; }
    public int ScreenWidthValue { get; set; }
    public int SelfRefreshes { get; private set; }
    public int ExtendedRefreshes { get; private set; }
    public int HintClears { get; private set; }
    public StateWindowCharacter? Self => SelfValue;
    public StateWindowCharacter? Hero => HeroValue;
    public StateWindowUser CurrentUser => User;
    public bool ShowExtendedPanelByDefault => ShowExtended;
    public int ScreenWidth => ScreenWidthValue;
    public void RefreshSelfFashionAndJewelry() => SelfRefreshes++;
    public void RefreshHeroFashionAndJewelry() { }
    public void RefreshUserFashionAndJewelry() { }
    public void RefreshExtendedPanel() => ExtendedRefreshes++;
    public void ClearTitleHint() => HintClears++;
}





