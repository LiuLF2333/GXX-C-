using System;
using System.Drawing;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>
/// C# port of Client-HGE/IntroScn.pas. The scene state and decision logic are
/// retained; VCL dialogs, HGE textures/canvas, the game client and global
/// runtime state are supplied through the host interfaces below.
/// </summary>
public enum TLoginState { lsLogin, lsNewid, lsNewidRetry, lsChgpw, lsCloseAll, lsRealName, lsBindPhone }
public enum TSceneType { stNone, stWelcome, stLogin, stSelectCountry, stSelectChr, stNewChr, stLoading, stLoginNotice, stPlayGame }
public enum TClientVersion { cvOther, cv176, cvMirNewUI205 }
public enum TMusic { bmg_gameover176, bmg_intro }
public enum TSound { s_rock_door_open, s_meltstone }

public struct TUserCharacterInfo
{
    public string Name;
    public int job;
    public int hair;
    public uint Level;
    public int sex;
}

public struct TUserEntry
{
    public string sAccount, sPassword, sUserName, sSSNo, sPhone, sQuiz, sAnswer, sEMail, sRandCode;
}

public struct TUserEntryAdd
{
    public string sQuiz2, sAnswer2, sBirthDay, sMobilePhone, sMemo, sL2Password;
}

public sealed class TSelChar
{
    public bool Valid;
    public TUserCharacterInfo UserChr;
    public bool Selected;
    public bool FreezeState;
    public bool Unfreezing;
    public bool Freezing;
    public int AniIndex;
    public int DarkLevel;
    public int EffIndex;
    public uint StartTime;
    public uint moretime;
    public uint startefftime;
}

public interface IIntroRuntime
{
    uint TickCount { get; }
    TClientVersion ClientVersion { get; }
    bool PlayOldVerSound { get; }
    bool ShowOpenDoor { get; }
    bool EnglishVersion { get; }
    bool DoFadeIn { get; set; }
    bool DoFadeOut { get; set; }
    int FadeIndex { get; set; }
    void ChangeScene(TSceneType sceneType);
}

public interface IIntroAudio
{
    void PlayBgm(TMusic music);
    void PlaySound(TSound sound);
    void SilenceSound();
    void ClearChannel(int channel);
}

public interface IIntroTextInput
{
    bool Visible { get; set; }
    bool Enabled { get; set; }
    string Text { get; set; }
    void SetFocus();
}

public interface IIntroLabel { string Caption { get; set; } }

/// <summary>Adapter for the Delphi FrmDlg VCL façade. Implementations map these calls to the existing UI.</summary>
public interface IIntroDialogs
{
    IIntroTextInput DEdId { get; }
    IIntroTextInput DEdPasswd { get; }
    IIntroTextInput DEdNewId { get; }
    IIntroTextInput DEdConfirm { get; }
    IIntroTextInput DEdChrName { get; }
    IIntroLabel? LabelSelectChrDlgCharName1 { get; }
    IIntroLabel? LabelSelectChrDlgLevel1 { get; }
    IIntroLabel? LabelSelectChrDlgJob1 { get; }
    IIntroLabel? LabelSelectChrDlgCharName2 { get; }
    IIntroLabel? LabelSelectChrDlgLevel2 { get; }
    IIntroLabel? LabelSelectChrDlgJob2 { get; }
    IIntroLabel? LabelSelectChrDlgCharName3 { get; }
    IIntroLabel? LabelSelectChrDlgLevel3 { get; }
    IIntroLabel? LabelSelectChrDlgJob3 { get; }
    bool DeleteHumanOwnerVisible { get; }
    string NewAccountTitle { get; set; }
    void OpenDLoginDlg(); void CloseDLoginDlg();
    void OpenDNewAccountDlg(); void CloseDNewAccountDlg();
    void OpenDChgPwDlg(); void CloseDChgPwDlg();
    void OpenDRealNameDlg(); void CloseDRealNameDlg();
    void CloseDGetPwdBackDlg(); void CloseDRegAccount();
    void OpenDBindPhone(); void CloseDBindPhone();
    void OpenDDoorDlg(); void CloseDSelServerDlg();
    void OpenDSelectChrDlg(); void CloseDSelectChrDlg();
    bool CheckUserEntrys();
    void NewAccountOk(ref TUserEntry entry, ref TUserEntryAdd additional);
    void NewIdRetry(TUserEntry entry, TUserEntryAdd additional);
    void MakeNewChar(int index, ref TUserCharacterInfo character);
    void CloseDCreateChrDlg();
    bool ConfirmDeleteUser(string message);
    void DMessageDlg(string message);
}

public interface IIntroClient
{
    void SendNewAccount(TUserEntry entry, TUserEntryAdd additional);
    void SendUpdateAccount(TUserEntry entry, TUserEntryAdd additional);
    void SelectChr(string name);
    void SendSelChr(string name);
    void SendDelChr(string name);
    void SendQueryDeleteChr();
    void SendNewChr(string loginId, string name, string hair, string job, string sex);
    string LoginID { get; }
    void Close();
}

public abstract class TScene
{
    public Color BackgroundColor { get; set; } = Color.Black;
    public TSceneType scenetype { get; }
    protected TScene(TSceneType sceneType) => scenetype = sceneType;
    public virtual void Initialize() { }
    public virtual void FinalizeScene() { }
    public virtual void OpenScene() { }
    public virtual void CloseScene() { }
    public virtual void OpeningScene() { }
    public virtual void KeyPress(ref char key) { }
    public virtual void KeyDown(ref ushort key, object? shift) { }
    public virtual void MouseMove(object? shift, int x, int y) { }
    public virtual void MouseDown(int button, object? shift, int x, int y) { }
    public virtual void RenderScene(object? sender) { }
}

public interface IWelcomeImage
{
    int Width { get; }
    int Height { get; }
    Color FirstPixel { get; }
    void SetPixelFormat(int redBits, int greenBits, int blueBits);
    int BitCount { set; }
    byte[] GetFileData();
}

public interface IWelcomeTexture : IDisposable { int Width { get; } int Height { get; } }

/// <summary>Adapter for HGE/GameCanvas and the legacy DIB bitmap/texture helpers.</summary>
public interface IWelcomeHost
{
    IIntroRuntime Runtime { get; }
    IWelcomeImage? BackImage { get; }
    int ScreenWidth { get; }
    int ScreenHeight { get; }
    IWelcomeTexture CreateTexture(byte[] data, int width, int height, uint colorKey, bool transparent);
    IWelcomeTexture CreateTexture(IWelcomeImage image);
    void Draw(int x, int y, IWelcomeTexture texture);
    void DrawAlpha(int x, int y, IWelcomeTexture texture, int alpha);
}

public sealed class TWelcomeScene : TScene, IDisposable
{
    private readonly IWelcomeHost host;
    private bool FInitialized;
    private IWelcomeTexture? FTexture;
    private bool FOpenScene = true;
    private int FAddValue;
    private int FAlpha;
    private uint FAlphaTick;

    public TWelcomeScene(IWelcomeHost host) : base(TSceneType.stWelcome)
    {
        this.host = host;
        BackgroundColor = Color.White;
        FAlphaTick = host.Runtime.TickCount;
    }

    public override void Initialize()
    {
        if (FInitialized) return;
        FInitialized = true;
        var image = host.BackImage;
        if (image is null || image.Width * image.Height <= 4) return;
        image.SetPixelFormat(8, 8, 8);
        image.BitCount = 32;
        BackgroundColor = image.FirstPixel;
        if (image.Width >= 400 && image.Height >= 400)
        {
            var data = image.GetFileData();
            if (data is { Length: > 0 })
                FTexture = host.CreateTexture(data, image.Width, image.Height, 0xFF000000, true);
        }
        else FTexture = host.CreateTexture(image);
    }

    public override void FinalizeScene()
    {
        FInitialized = false;
        FTexture?.Dispose();
        FTexture = null;
    }

    public override void OpenScene()
    {
        FAlpha = 0;
        FAlphaTick = host.Runtime.TickCount;
        FAddValue = 0;
        FOpenScene = true;
    }

    public override void CloseScene()
    {
        FOpenScene = false;
        BackgroundColor = Color.Black;
        FTexture?.Dispose();
        FTexture = null;
    }

    public override void RenderScene(object? sender)
    {
        if (FOpenScene && FTexture is { } texture && texture.Width * texture.Height > 4)
        {
            if (FAlpha < 255)
            {
                FAlphaTick = host.Runtime.TickCount;
                if (FAlpha % 10 == 0) FAddValue++;
                FAlpha += FAddValue;
            }
            int x = (host.ScreenWidth - texture.Width) / 2;
            int y = (host.ScreenHeight - texture.Height) / 2;
            if (FAlpha >= 255) host.Draw(x, y, texture);
            else host.DrawAlpha(x, y, texture, FAlpha);
        }
        else BackgroundColor = Color.Black;
    }

    public void Dispose() => FinalizeScene();
}

public sealed class TLoginScene : TScene
{
    private readonly IIntroRuntime runtime;
    private readonly IIntroDialogs dialogs;
    private readonly IIntroClient client;
    private readonly IIntroAudio audio;
    private int m_nCurFrame, m_nMaxFrame;
    private uint m_dwStartTime;
    private bool m_boNowOpening, m_boOpenFirst;
    private TUserEntry m_NewIdRetryUE;
    private TUserEntryAdd m_NewIdRetryAdd;

    public string m_sLoginId = string.Empty;
    public string m_sLoginPasswd = string.Empty;
    public bool m_boUpdateAccountMode;

    public TLoginScene(IIntroRuntime runtime, IIntroDialogs dialogs, IIntroClient client, IIntroAudio audio) : base(TSceneType.stLogin)
    {
        this.runtime = runtime; this.dialogs = dialogs; this.client = client; this.audio = audio;
    }

    public override void OpenScene()
    {
        m_nCurFrame = 0; m_nMaxFrame = 10;
        m_sLoginId = string.Empty; m_sLoginPasswd = string.Empty;
        m_boOpenFirst = true;
        dialogs.OpenDLoginDlg(); dialogs.CloseDNewAccountDlg();
        dialogs.CloseDRealNameDlg(); dialogs.CloseDGetPwdBackDlg(); dialogs.CloseDRegAccount(); dialogs.CloseDBindPhone();
        m_boNowOpening = false;
        audio.PlayBgm(runtime.ClientVersion == TClientVersion.cv176 || runtime.PlayOldVerSound ? TMusic.bmg_gameover176 : TMusic.bmg_intro);
    }

    public override void CloseScene()
    {
        m_boNowOpening = false; runtime.DoFadeOut = false;
        dialogs.CloseDLoginDlg(); audio.SilenceSound();
    }

    public void PassWdFail(int failCode)
    {
        dialogs.DEdId.Visible = true; dialogs.DEdPasswd.Visible = true;
        if (failCode == -1) { dialogs.DEdPasswd.Text = string.Empty; dialogs.DEdPasswd.SetFocus(); }
        else if (failCode == -3) dialogs.DEdPasswd.SetFocus();
        else if (failCode == -100) dialogs.DEdId.SetFocus();
        else { dialogs.DEdId.Text = string.Empty; dialogs.DEdPasswd.Text = string.Empty; dialogs.DEdId.SetFocus(); }
    }

    public void HideLoginBox() => ChangeLoginState(TLoginState.lsCloseAll);

    public void OpenLoginDoor()
    {
        if (runtime.ShowOpenDoor) { dialogs.OpenDDoorDlg(); dialogs.CloseDSelServerDlg(); }
        else
        {
            m_boNowOpening = true; m_dwStartTime = runtime.TickCount; HideLoginBox();
            dialogs.CloseDSelServerDlg(); audio.PlaySound(TSound.s_rock_door_open);
            runtime.ChangeScene(TSceneType.stSelectChr);
            runtime.FadeIndex = 1; runtime.DoFadeIn = true; runtime.DoFadeOut = false;
        }
    }

    public override void RenderScene(object? sender) { }

    public void ChangeLoginState(TLoginState state)
    {
        switch (state)
        {
            case TLoginState.lsLogin:
                dialogs.CloseDNewAccountDlg(); dialogs.CloseDChgPwDlg(); dialogs.OpenDLoginDlg();
                dialogs.CloseDRealNameDlg(); dialogs.CloseDGetPwdBackDlg(); dialogs.CloseDRegAccount(); dialogs.CloseDBindPhone();
                if (dialogs.DEdId.Visible) dialogs.DEdId.SetFocus();
                break;
            case TLoginState.lsNewidRetry:
            case TLoginState.lsNewid:
                dialogs.DEdNewId.Enabled = !m_boUpdateAccountMode;
                dialogs.OpenDNewAccountDlg(); dialogs.CloseDChgPwDlg(); dialogs.CloseDLoginDlg();
                dialogs.CloseDRealNameDlg(); dialogs.CloseDGetPwdBackDlg(); dialogs.CloseDRegAccount(); dialogs.CloseDBindPhone();
                if (dialogs.DEdNewId.Visible && dialogs.DEdNewId.Enabled) dialogs.DEdNewId.SetFocus();
                else if (dialogs.DEdConfirm.Visible && dialogs.DEdConfirm.Enabled) dialogs.DEdConfirm.SetFocus();
                break;
            case TLoginState.lsChgpw:
                dialogs.CloseDNewAccountDlg(); dialogs.OpenDChgPwDlg(); dialogs.CloseDLoginDlg();
                dialogs.CloseDRealNameDlg(); dialogs.CloseDGetPwdBackDlg(); dialogs.CloseDRegAccount(); dialogs.CloseDBindPhone();
                break;
            case TLoginState.lsRealName:
                dialogs.CloseDNewAccountDlg(); dialogs.CloseDChgPwDlg(); dialogs.CloseDLoginDlg();
                dialogs.CloseDGetPwdBackDlg(); dialogs.CloseDRegAccount(); dialogs.CloseDBindPhone(); dialogs.OpenDRealNameDlg();
                break;
            case TLoginState.lsBindPhone:
                dialogs.CloseDNewAccountDlg(); dialogs.CloseDChgPwDlg(); dialogs.CloseDLoginDlg();
                dialogs.CloseDGetPwdBackDlg(); dialogs.CloseDRegAccount(); dialogs.CloseDRealNameDlg(); dialogs.OpenDBindPhone();
                break;
            case TLoginState.lsCloseAll:
                dialogs.CloseDNewAccountDlg(); dialogs.CloseDChgPwDlg(); dialogs.CloseDLoginDlg();
                dialogs.CloseDRealNameDlg(); dialogs.CloseDGetPwdBackDlg(); dialogs.CloseDRegAccount(); dialogs.CloseDBindPhone();
                break;
        }
    }

    public void NewClick() { m_boUpdateAccountMode = false; dialogs.NewAccountTitle = string.Empty; ChangeLoginState(TLoginState.lsNewid); }
    public void NewIdRetry(bool update) { m_boUpdateAccountMode = update; ChangeLoginState(TLoginState.lsNewidRetry); dialogs.NewIdRetry(m_NewIdRetryUE, m_NewIdRetryAdd); }
    public void UpdateAccountInfos(TUserEntry entry, TUserEntryAdd additional) { m_NewIdRetryUE = entry; m_NewIdRetryAdd = additional; m_boUpdateAccountMode = true; NewIdRetry(true); dialogs.NewAccountTitle = "(请填写帐号相关信息。)"; }
    public void RealName() => ChangeLoginState(TLoginState.lsRealName);
    public void BindPhone() => ChangeLoginState(TLoginState.lsBindPhone);
    public void ChgPwClick() => ChangeLoginState(TLoginState.lsChgpw);

    public void NewAccountOk()
    {
        if (!dialogs.CheckUserEntrys()) return;
        var entry = default(TUserEntry); var additional = default(TUserEntryAdd);
        dialogs.NewAccountOk(ref entry, ref additional);
        if (runtime.EnglishVersion) entry.sSSNo = "650101-1455111";
        m_NewIdRetryUE = entry; m_NewIdRetryUE.sAccount = string.Empty; m_NewIdRetryUE.sPassword = string.Empty;
        m_NewIdRetryAdd = additional;
        if (!m_boUpdateAccountMode) client.SendNewAccount(entry, additional); else client.SendUpdateAccount(entry, additional);
        m_boUpdateAccountMode = false; NewAccountClose();
    }

    public void NewAccountClose() { if (!m_boUpdateAccountMode) ChangeLoginState(TLoginState.lsLogin); }
    public void ChgpwOk() { }
    public void ChgpwCancel() => ChangeLoginState(TLoginState.lsLogin);
}

public sealed class TSelectChrScene : TScene
{
    private readonly IIntroRuntime runtime;
    private readonly IIntroDialogs dialogs;
    private readonly IIntroClient client;
    private readonly IIntroAudio audio;
    private readonly Func<int, string> getJobName;
    private bool CreateChrMode;
    private int m_nSelected;
    public int m_nCurFrame, m_nMaxFrame;
    public uint m_dwStartTime;
    public int m_nChrPage, m_nHighIndex;
    public int NewIndex;
    public TSelChar[] ChrArr { get; } = new TSelChar[20];

    public TSelectChrScene(IIntroRuntime runtime, IIntroDialogs dialogs, IIntroClient client, IIntroAudio audio, Func<int, string> getJobName) : base(TSceneType.stSelectChr)
    {
        this.runtime = runtime; this.dialogs = dialogs; this.client = client; this.audio = audio; this.getJobName = getJobName;
        for (int i = 0; i < ChrArr.Length; i++) ChrArr[i] = new TSelChar { FreezeState = true, UserChr = new TUserCharacterInfo { Name = string.Empty } };
        NewIndex = 0; m_nChrPage = 0; m_nHighIndex = 0;
    }

    private uint Tick => runtime.TickCount;
    private int PageCharIndex(int offset) => checked(m_nChrPage * 2 + offset);
    public override void RenderScene(object? sender) { }
    public override void OpenScene() { m_nCurFrame = 0; m_nMaxFrame = 10; dialogs.OpenDSelectChrDlg(); runtime.FadeIndex = 1; runtime.DoFadeIn = true; runtime.DoFadeOut = false; }
    public override void CloseScene() { audio.ClearChannel(2); dialogs.CloseDSelectChrDlg(); }
    public void SoundOnTimer(object? sender) { }

    private void SelectVisibleCharacter(int index)
    {
        if (!ChrArr[index].Valid || ChrArr[index].Selected) return;
        client.SelectChr(ChrArr[index].UserChr.Name);
        foreach (var character in ChrArr) { character.Selected = false; character.FreezeState = true; }
        var selected = ChrArr[index]; selected.Selected = true; selected.FreezeState = false; selected.Unfreezing = true; selected.Freezing = false;
        selected.AniIndex = selected.DarkLevel = selected.EffIndex = 0;
        selected.StartTime = Tick;
        selected.moretime = Tick;
        selected.startefftime = Tick;
        audio.PlaySound(TSound.s_meltstone);
    }
    public void SelChrSelect1Click() => SelectVisibleCharacter(PageCharIndex(0));
    public void SelChrSelect2Click() => SelectVisibleCharacter(PageCharIndex(1));

    public void SelChrSelect3Click()
    {
        if (ChrArr[2].Selected || !ChrArr[2].Valid) return;
        client.SelectChr(ChrArr[2].UserChr.Name);
        for (int i = 0; i < 2; i++) { ChrArr[i].FreezeState = true; ChrArr[i].Unfreezing = false; ChrArr[i].Freezing = ChrArr[i].Selected; ChrArr[i].Selected = false; }
        var selected = ChrArr[2]; selected.Selected = true; selected.FreezeState = false; selected.Unfreezing = true; selected.Freezing = false;
        selected.AniIndex = selected.DarkLevel = selected.EffIndex = 0;
        selected.StartTime = Tick;
        selected.moretime = Tick;
        selected.startefftime = Tick;
        audio.PlaySound(TSound.s_meltstone);
    }

    public void SelChrStartClick()
    {
        foreach (var character in ChrArr)
            if (character.Valid && character.Selected) { client.SendSelChr(character.UserChr.Name); return; }
        dialogs.DMessageDlg("还没创建游戏角色！\r\n点击创建角色按钮创建一个游戏角色。");
    }

    public void SelChrNewChrClick()
    {
        m_nSelected = 0;
        if (ChrArr[0].Valid && ChrArr[0].Selected) m_nSelected = 0;
        if (ChrArr[1].Valid && ChrArr[1].UserChr.Name != string.Empty && ChrArr[1].Selected) m_nSelected = 1;
        if (ChrArr[2].Valid && ChrArr[2].UserChr.Name != string.Empty && ChrArr[2].Selected) m_nSelected = 2;
        if (m_nHighIndex > ChrArr.Length - 1) dialogs.DMessageDlg("可创建角色已到上限。");
        else MakeNewChar(m_nHighIndex + 1);
    }

    public void SelChrEraseChrClick()
    {
        int index = Array.FindIndex(ChrArr, c => c.Valid && c.Selected);
        if (index < 0) return;
        var character = ChrArr[index];
        if (!character.Valid || character.FreezeState || string.IsNullOrEmpty(character.UserChr.Name)) return;
        string separator = runtime.ClientVersion == TClientVersion.cvMirNewUI205 ? "\r\n\r\n" : "\r\n";
        string message = $"\"{character.UserChr.Name}\" 删除的角色是不能被恢复的。{separator}一段时间内，你将不能使用相同的角色名。{separator}你真的想要删除角色吗？";
        if (dialogs.ConfirmDeleteUser(message)) client.SendDelChr(character.UserChr.Name);
    }

    public void SelChrCreditsClick() { if (!dialogs.DeleteHumanOwnerVisible) client.SendQueryDeleteChr(); }
    public void SelChrExitClick() => client.Close();

    public void ClearChrs()
    {
        for (int i = 0; i < ChrArr.Length; i++) ChrArr[i] = new TSelChar { UserChr = new TUserCharacterInfo { Name = string.Empty } };
        int selected = PageCharIndex(0); ChrArr[selected].FreezeState = false; ChrArr[selected].Selected = true;
    }

    public void AddChr(string uname, int job, int hair, int level, int sex)
    {
        int index = Array.FindIndex(ChrArr, c => !c.Valid);
        if (index < 0) return;
        ChrArr[index].UserChr = new TUserCharacterInfo { Name = uname, job = job, hair = hair, Level = unchecked((uint)level), sex = sex };
        ChrArr[index].Valid = true;
    }

    private void MakeNewChar(int index)
    {
        if ((uint)index >= ChrArr.Length) throw new ArgumentOutOfRangeException(nameof(index));
        CreateChrMode = true; NewIndex = index; ChrArr[NewIndex].UserChr = new TUserCharacterInfo { Name = string.Empty };
        dialogs.MakeNewChar(index, ref ChrArr[NewIndex].UserChr);
        ChrArr[NewIndex].Valid = true; ChrArr[NewIndex].FreezeState = false;
        SelectChr(NewIndex);
    }

    public void SelectChr(int index)
    {
        if ((uint)index >= ChrArr.Length) throw new ArgumentOutOfRangeException(nameof(index));
        ChrArr[index].Selected = true; ChrArr[index].DarkLevel = 30;
        ChrArr[index].StartTime = Tick;
        ChrArr[index].moretime = Tick;
        if (index == 0) { ChrArr[1].Selected = false; ChrArr[2].Selected = false; }
        else if (index == 1) { ChrArr[0].Selected = false; ChrArr[2].Selected = false; }
        else { ChrArr[0].Selected = false; ChrArr[1].Selected = false; }
    }

    private void CloseNewCharacter()
    {
        ChrArr[NewIndex].Valid = false; CreateChrMode = false; dialogs.CloseDCreateChrDlg();
        ChrArr[m_nSelected].Selected = true; ChrArr[m_nSelected].FreezeState = false;
    }
    public void SelChrNewClose() => CloseNewCharacter();

    public void SelChrUp() { m_nChrPage--; if (m_nChrPage < 0) m_nChrPage = 0; SelSetText(); }
    public void SelChrDown()
    {
        int next = (m_nChrPage + 1) * 2;
        if (next >= ChrArr.Length || !ChrArr[next].Valid) return;
        m_nChrPage++;
        if (m_nChrPage > ChrArr.Length - 1) m_nChrPage = ChrArr.Length - 1;
        SelSetText();
    }

    private static void SetCaption(IIntroLabel? label, string value) { if (label is not null) label.Caption = value; }
    private void SetCharacterLabels(int index, IIntroLabel? name, IIntroLabel? level, IIntroLabel? job)
    {
        if (ChrArr[index].Valid)
        {
            var info = ChrArr[index].UserChr;
            SetCaption(name, info.Name); SetCaption(level, info.Level.ToString()); SetCaption(job, getJobName(info.job));
        }
        else { SetCaption(name, string.Empty); SetCaption(level, string.Empty); SetCaption(job, string.Empty); }
    }
    public void SelSetText()
    {
        SetCharacterLabels(PageCharIndex(0), dialogs.LabelSelectChrDlgCharName1, dialogs.LabelSelectChrDlgLevel1, dialogs.LabelSelectChrDlgJob1);
        SetCharacterLabels(PageCharIndex(1), dialogs.LabelSelectChrDlgCharName2, dialogs.LabelSelectChrDlgLevel2, dialogs.LabelSelectChrDlgJob2);
        SetCharacterLabels(2, dialogs.LabelSelectChrDlgCharName3, dialogs.LabelSelectChrDlgLevel3, dialogs.LabelSelectChrDlgJob3);
    }

    public void SelChrNewOk()
    {
        string characterName = DelphiTrim(dialogs.DEdChrName.Text);
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        if (System.Text.Encoding.GetEncoding(936).GetByteCount(characterName) < 4)
        {
            dialogs.DMessageDlg("角色名称长度最低4个字符或2汉字！"); return;
        }
        ChrArr[NewIndex].Valid = false; CreateChrMode = false; dialogs.CloseDCreateChrDlg();
        ChrArr[m_nSelected].Selected = true; ChrArr[m_nSelected].FreezeState = false;
        string hair = ChrArr[NewIndex].UserChr.sex switch { 0 => "2", 1 => "3", _ => string.Empty };
        string job = ChrArr[NewIndex].UserChr.job.ToString();
        string sex = ChrArr[NewIndex].UserChr.sex.ToString();
        client.SendNewChr(client.LoginID, characterName, hair, job, sex);
    }

    internal static string DelphiTrim(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return value[start..end];
    }

    public void SelChrNewJob(int job)
    {
        if (job is >= 0 and <= 2 && ChrArr[NewIndex].UserChr.job != job)
        { ChrArr[NewIndex].UserChr.job = job; SelectChr(NewIndex); }
    }
    public void SelChrNewSex(int sex)
    {
        if (sex != ChrArr[NewIndex].UserChr.sex) { ChrArr[NewIndex].UserChr.sex = sex; SelectChr(NewIndex); }
    }
}

public sealed class TLoginNotice : TScene
{
    public TLoginNotice() : base(TSceneType.stLoginNotice) { }
}
