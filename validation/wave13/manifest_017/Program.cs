using System.Drawing;
using System.Text.Json;
using GameOfGeeM2.CSharp.Client;
using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

var root = AppContext.BaseDirectory;
using var assignments = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "audit-assignments.json")));
string npcFormDfm = File.ReadAllText(Path.Combine(root, "NPCFormDeBug.dfm"));
var task = assignments.RootElement.GetProperty("tasks").EnumerateArray()
    .Single(item => item.GetProperty("id").GetString() == "017");
var expected = new Dictionary<string, string>(StringComparer.Ordinal)
{
    ["Client-HGE\\MsCTF.pas"] = "CSharpPort\\staged\\Client-HGE\\MsCTF.cs",
    ["Client-HGE\\MShare.pas"] = "CSharpPort\\staged\\Client-HGE\\MShare.cs",
    ["Client-HGE\\NearActorHintEffect.pas"] = "CSharpPort\\staged\\Client-HGE\\NearActorHintEffect.cs",
    ["Client-HGE\\NPCFormDeBug.pas"] = "CSharpPort\\staged\\Client-HGE\\NPCFormDeBug.cs",
    ["Client-HGE\\PathFind.pas"] = "CSharpPort\\staged\\Client-HGE\\PathFind.cs"
};
var files = task.GetProperty("files").EnumerateArray().ToArray();
Check(files.Length == expected.Count, "manifest 017 has exactly five assigned sources");
foreach (var file in files)
{
    var source = file.GetProperty("source").GetString()!;
    var candidates = file.GetProperty("stagedCandidates").EnumerateArray().Select(value => value.GetString()!).ToArray();
    var expectedCandidates = source == "Client-HGE\\PathFind.pas"
        ? new[] { "CSharpPort\\staged\\Client-HGE\\PathFind.cs", "CSharpPort\\staged\\M2Engine\\PathFind.cs" }
        : expected.TryGetValue(source, out var candidate) ? new[] { candidate } : Array.Empty<string>();
    Check(candidates.SequenceEqual(expectedCandidates, StringComparer.Ordinal),
        $"task 017 mapping is exact for {source}");
    Check(File.Exists(Path.Combine(root, Path.GetFileName(source))), $"Pascal source is present for {source}");
}

var repo = Path.GetFullPath(Path.Combine(root, "..", "..", "..", "..", "..", "..", ".."));
string wave12Root = Path.Combine(repo, "CSharpPort", "validation", "wave12");
string[] wave12Sources = Directory.Exists(wave12Root)
    ? Directory.EnumerateFiles(wave12Root, "*.csproj", SearchOption.AllDirectories)
        .Select(File.ReadAllText).ToArray()
    : [];
Check(!wave12Sources.Any(content => content.Contains("staged/Client-HGE/MsCTF.cs", StringComparison.Ordinal) ||
                                    content.Contains("staged/Client-HGE/MShare.cs", StringComparison.Ordinal) ||
                                    content.Contains("staged/Client-HGE/NearActorHintEffect.cs", StringComparison.Ordinal) ||
                                    content.Contains("staged/Client-HGE/NPCFormDeBug.cs", StringComparison.Ordinal) ||
                                    content.Contains("staged/Client-HGE/PathFind.cs", StringComparison.Ordinal) ||
                                    content.Contains("staged/M2Engine/PathFind.cs", StringComparison.Ordinal)),
    "no Wave12 project compiles a task 017 staged candidate");
string wave13PathCheck = Path.Combine(repo, "CSharpPort", "validation", "wave13", "manifest_063", "Manifest063.Check.csproj");
Check(File.Exists(wave13PathCheck) && File.ReadAllText(wave13PathCheck).Contains("staged/Client-HGE/PathFind.cs", StringComparison.Ordinal) &&
      File.ReadAllText(wave13PathCheck).Contains("staged/M2Engine/PathFind.cs", StringComparison.Ordinal),
    "Wave13 task 063 already compiles both shared PathFind candidates for its M2Engine source assignment");

string m2PathSource = File.ReadAllText(Path.Combine(root, "M2Engine.PathFind.pas"));
Check(m2PathSource.Contains("ScopeValue := 24 * 4", StringComparison.Ordinal) &&
      m2PathSource.Contains("function TPathMap.GetCost", StringComparison.Ordinal) &&
      m2PathSource.Contains("Result := 0;", StringComparison.Ordinal),
    "M2Engine candidate is distinguished using its own Delphi source contract");
string clientPathSource = File.ReadAllText(Path.Combine(root, "PathFind.pas"));
Check(clientPathSource.Contains("ScopeValue := 120", StringComparison.Ordinal) &&
      clientPathSource.Contains("function TLegendMap.GetCost", StringComparison.Ordinal),
    "Client-HGE PathFind candidate checked against its Delphi source");
string msCtfSource = File.ReadAllText(Path.Combine(root, "MsCTF.pas"));
Check(msCtfSource.Contains("IS_FORMULA = 51", StringComparison.Ordinal) &&
      msCtfSource.Contains("IS_PHRASELIST = -1", StringComparison.Ordinal) &&
      msCtfSource.Contains("IS_ENUMSTRING = -5", StringComparison.Ordinal) &&
      msCtfSource.Contains("MsCTFModName = 'Msctf.dll'", StringComparison.Ordinal) &&
      msCtfSource.Contains("Result := E_FAIL", StringComparison.Ordinal), "MsCTF checks are anchored to Pascal declarations");
string mShareSource = File.ReadAllText(Path.Combine(root, "MShare.pas"));
Check(mShareSource.Contains("nX := nCurrX * 48 div 32", StringComparison.Ordinal) &&
      mShareSource.Contains("nX := nMapX * 32 div 48", StringComparison.Ordinal) &&
      mShareSource.Contains("High(Cardinal) - tick_start + tick_end", StringComparison.Ordinal) &&
      mShareSource.Contains("SendData.cbData := Length(sSendMsgAnsi) + 1", StringComparison.Ordinal) &&
      mShareSource.Contains("nParam := MakeLong(Word(0), wIdent)", StringComparison.Ordinal),
    "MShare utility assertions are anchored to assigned Pascal statements");
string nearActorSource = File.ReadAllText(Path.Combine(root, "NearActorHintEffect.pas"));
Check(nearActorSource.Contains("FRAME_TICK_COUNT = 150", StringComparison.Ordinal) &&
      nearActorSource.Contains("SetLength(m_arrHintInfo, m_nInfoCount + 50)", StringComparison.Ordinal) &&
      nearActorSource.Contains("Result := @m_arrHintInfo[m_nInfoCount-1]", StringComparison.Ordinal),
    "near-actor checks are anchored to Pascal storage and timing rules");
string npcSource = File.ReadAllText(Path.Combine(root, "NPCFormDeBug.pas"));
Check(npcSource.Contains("StringReplace(Str, #13, '', [rfReplaceAll])", StringComparison.Ordinal) &&
      npcSource.Contains("D.CaptionColor.Down.Color <> clWhite", StringComparison.Ordinal) &&
      npcSource.Contains("if nCurED < nMinEd then", StringComparison.Ordinal),
    "NPC debug checks are anchored to Pascal preview and serializer rules");

// MsCTF enum values and unavailable-native behavior are direct, testable source contracts.
Check((int)InputScope.IS_DEFAULT == 0 && (int)InputScope.IS_FORMULA == 51 &&
      (int)InputScope.IS_PHRASELIST == -1 && (int)InputScope.IS_ENUMSTRING == -5,
    "MsCTF InputScope signed values");
var native = new ProbeMsCtfNativeApi();
using (var service = new MsCtfInputScopeService(native))
{
    Check(service.IsAvailable && service.SetInputScope(0, InputScope.IS_DEFAULT) == 123,
        "MsCTF resolves and invokes SetInputScope");
    Check(native.LoadedName == "Msctf.dll", "MsCTF loads the named module");
}
Check(native.FreedModule == 7, "MsCTF frees the module on dispose");

// MShare's pure helpers preserve Delphi integer, rounding, tick-wrap and COPYDATA contracts.
Check(MShareUtilities.ActorXYToMapXY(3, -4) == (4, -4), "actor/map conversion");
Check(MShareUtilities.MapXYToActorXY(9, 5) == (6, 5), "map/actor conversion");
Check(MShareUtilities.TickDiff(100, 250) == 150 && MShareUtilities.TickDiff(uint.MaxValue - 2, 1) == 3,
    "DWORD tick difference");
Check(MShareUtilities.MapToScreen(3, 10, 1) == 3 && MShareUtilities.ScreenToMap(3, 10, 3) == 1,
    "Delphi round conversion");
var copyHost = new ProbeCopyDataHost();
MShareUtilities.SendGameCenterMessage(0x1234, "Hi", 0x99, System.Text.Encoding.ASCII, copyHost);
Check(copyHost.WParam == 0x12340000 && copyHost.DwData == 0x99 && copyHost.Payload.SequenceEqual(new byte[] { (byte)'H', (byte)'i', 0 }),
    "GameCenter WM_COPYDATA fields and terminator");
Check(MShareUtilities.MakeCode(-37, false) == -37 && MShareUtilities.Cutecode(-37, false) == -37 &&
      MShareUtilities.MakeCode(37, true, () => 5) == 325 && MShareUtilities.Cutecode(325, true) == 37,
    "optional Makecode_T/Cutecode_T arithmetic");

// NearActorHintEffect keeps append/delete/negative-index and 150 ms frame semantics.
var clock = new ProbeClock();
var hints = new NearActorHintEffectManager(clock);
hints.AddActorHint(2, 3, 4);
hints.AddActorHint(5, 6, 7);
Check(hints.InfoCount == 2 && hints.LatestInfoIndex == 1 && hints.GetHintInfo(-1)[0] == new NearActorHintInfo(5, 6, 7),
    "near-actor hint append/latest lookup");
hints.DeleteLatestHint();
Check(hints.InfoCount == 1 && hints.GetHintInfo(9).IsEmpty, "near-actor hint delete and bounds");
hints.ClearHint();
clock.TickCount = 1; hints.FrameDrive();
clock.TickCount = 151; hints.FrameDrive();
Check(hints.FrameCount == 6 && hints.FrameIndex == 1, "near-actor 150 ms frame drive");

// PathFind direction/cost contracts are exercised with an open injected map.
var map = new PathMap { Width = 4, Height = 1, HorsePresent = false, HorseRun3Grid = false,
    GetCostFunc = (_, _, _, _) => 4 };
map.FindPath(0, 0, 3, 0);
Check(map.Path is { Length: 4 } && map.Path[0] == new Point(0, 0) && map.Path[3] == new Point(3, 0),
    "PathFind reconstructs start and destination");
Check(map.RunPath is { Length: 2 } && map.RunPath[0] == new Point(2, 0) && map.RunPath[1] == new Point(3, 0),
    "PathFind preserves the source's final-step coalescing quirk");

// The manifest also lists the separate M2Engine PathFind candidate for this source.
var engineMap = new ProbeM2PathMap();
engineMap.SetOpenMap(4, 1);
PathPoint[]? enginePath = engineMap.FindPathOnMap(3, 0);
Check(enginePath is { Length: 4 } && enginePath[0] == new PathPoint(0, 0) && enginePath[3] == new PathPoint(3, 0),
    "M2Engine PathFind reconstructs the path from a prefilled map");
Check(new TPathMap().ScopeValue == 24 * 4, "M2Engine PathFind default search scope");
engineMap.GetCostFunc = null;
Check(engineMap.ProbeCost(-1, 50) == 0 && engineMap.ProbeCost(20, -7) == 0,
    "M2Engine TPathMap default GetCost returns zero without bounds filtering");

// NPC debug form serialization and preview delegate their live state through the host seam.
var npcHost = new ProbeNpcHost();
var image = new NpcImageResource("fx", new object());
npcHost.Images.Add(image);
using (var npcForm = new TFrmNPCDeBug(npcHost))
{
    CheckMemoDefaults(npcForm.Memo1, "Memo1", npcFormDfm);
    CheckMemoDefaults(npcForm.Memo2, "Memo2", npcFormDfm);
    npcForm.Open();
    Check(npcForm.ComboBox1.Items.Count == 1 && npcForm.ComboBox1.SelectedIndex == 0,
        "NPC debug form populates its effect image list");
    npcForm.Memo1.Text = "a\r\nb";
    npcForm.SpinEdit1.Value = 4;
    npcForm.Button1Click(null, EventArgs.Empty);
    Check(npcHost.Dialogs.Single() == (0, "???", "ab", true, true) &&
          npcHost.AppliedImages.Single() == (image, 4), "NPC debug preview strips line breaks and applies selected frame");

    var label = new NpcLabelDebugControl
    {
        ControlId = 7, Caption = "Hello", Hint = "hint", Left = 12, Top = 13,
        CaptionFont = new NpcFontInfo(new NpcRgb(255, 255, 255), Size: 10, Style: NpcFontStyle.Bold),
        Command = "go"
    };
    npcHost.MerchantControls.Add(label);
    npcForm.Button2Click(null, EventArgs.Empty);
    Check(npcForm.Memo2.Lines.SequenceEqual(new[] { "<7&TEXT:Hello|hint:12:13{FBOLD:FSIZE=10:}/go>" }),
        "NPC debug form serializes the source label layout");
}

static void CheckMemoDefaults(TextBox memo, string name, string dfm)
{
    int start = dfm.IndexOf($"object {name}: TMemo", StringComparison.Ordinal);
    Check(start >= 0, $"{name} is declared as a TMemo in the DFM");
    int end = dfm.IndexOf("  end", start, StringComparison.Ordinal);
    Check(end > start, $"{name} DFM block is complete");
    string block = dfm[start..end];
    Check(!block.Contains("ScrollBars =", StringComparison.Ordinal) &&
          !block.Contains("WantTabs =", StringComparison.Ordinal) &&
          !block.Contains("WantReturns =", StringComparison.Ordinal) &&
          !block.Contains("WordWrap =", StringComparison.Ordinal),
        $"{name} relies on Delphi TMemo defaults for scrolling, tabs, returns, and wrapping");
    Check(memo.Multiline && memo.ScrollBars == ScrollBars.None && !memo.AcceptsTab &&
          memo.AcceptsReturn && memo.WordWrap,
        $"{name} runtime defaults match the Delphi TMemo defaults");
}

Console.WriteLine("Wave13 manifest 017 Release checks passed.");

sealed class ProbeClock : INearActorHintClock
{
    public uint TickCount { get; set; }
}

sealed class ProbeMsCtfNativeApi : IMsCtfNativeApi
{
    public string? LoadedName { get; private set; }
    public nint FreedModule { get; private set; }
    public nint LoadLibrary(string name) { LoadedName = name; return 7; }
    public nint GetProcedureAddress(nint module, string name) => module == 7 && name == "SetInputScope" ? 8 : 0;
    public int InvokeSetInputScope(nint procedure, nint window, InputScope inputScope) => procedure == 8 ? 123 : 0;
    public void FreeLibrary(nint module) => FreedModule = module;
}

sealed class ProbeCopyDataHost : IGameCenterCopyDataHost
{
    public uint WParam { get; private set; }
    public ulong DwData { get; private set; }
    public byte[] Payload { get; private set; } = Array.Empty<byte>();
    public void SendCopyData(ulong destinationHandle, uint wParam, ulong dwData, ReadOnlyMemory<byte> ansiPayloadWithTerminator)
    {
        WParam = wParam;
        DwData = dwData;
        Payload = ansiPayloadWithTerminator.ToArray();
    }
}

sealed class ProbeM2PathMap : GameOfGeeM2.CSharp.M2Engine.TPathMap
{
    public int ProbeCost(int x, int y) => GetCost(x, y, 0, false);

    public void SetOpenMap(int width, int height)
    {
        Width = width;
        Height = height;
        GetCostFunc = (_, _, _, _, _) => 4;
        StartFind = true;
        PathMapArray = FillPathMap(0, 0, -1, -1, false, false);
    }
}

sealed class ProbeNpcHost : INpcFormDebugHost
{
    public List<NpcImageResource> Images { get; } = [];
    IReadOnlyList<NpcImageResource> INpcFormDebugHost.EffectImages => Images;
    public IReadOnlyList<NpcRgb> DefaultColorTable { get; } = [new NpcRgb(0, 0, 0), new NpcRgb(255, 255, 255)];
    public bool OpenMerchantBigDialog => false;
    public List<NpcDebugControl> MerchantControls { get; } = [];
    IReadOnlyList<NpcDebugControl> INpcFormDebugHost.MerchantControls => MerchantControls;
    public List<(int Id, string Title, string Message, bool Compact, bool Modal)> Dialogs { get; } = [];
    public List<(NpcImageResource Image, int Frame)> AppliedImages { get; } = [];
    public void ShowMerchantDialog(int dialogId, string title, string message, bool compactMode, bool modal) =>
        Dialogs.Add((dialogId, title, message, compactMode, modal));
    public void ApplyMerchantImage(NpcImageResource image, int frameIndex) => AppliedImages.Add((image, frameIndex));
}
