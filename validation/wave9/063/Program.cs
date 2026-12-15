using GameOfGeeM2.CSharp.DBServer;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "FDBexpl.pas"));
string cs = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "FDBexpl.cs"));

Check(pas.Contains("dt20 := GetDateTime(w32, wDayCount1)", StringComparison.Ordinal)
    && pas.Contains("dt28 := GetDateTime(w38, wDayCount7)", StringComparison.Ordinal)
    && pas.Contains("dt30 := GetDateTime(w3E, wDayCount14)", StringComparison.Ordinal),
    "Delphi independently invokes GetDateTime for each of the three thresholds");
Check(pas.Contains("DecodeDate(Now, Year, Month, Day)", StringComparison.Ordinal),
    "each Delphi GetDateTime invocation samples Now internally");
Check(cs.Contains("CaptureThresholdDates(", StringComparison.Ordinal)
    && cs.Contains("() => _host.Now", StringComparison.Ordinal),
    "production timer routes each threshold through an independent clock read");

var limits = new[]
{
    new HumAutoCleanLimit(true, 0, 1, 1),
    new HumAutoCleanLimit(false, 0, 1, 2),
    new HumAutoCleanLimit(true, 0, 1, 3)
};
var sampledThresholds = new (ushort Months, ushort Days, ushort Level)[]
{
    (0, 1, 1),
    (0, 0, 2), // Disabled checkbox zeroes month/day, but does not skip the source clock read.
    (0, 1, 3)
};
DateTime[] samples =
[
    new DateTime(2025, 1, 1, 23, 59, 59),
    new DateTime(2025, 1, 2, 0, 0, 0),
    new DateTime(2025, 1, 2, 0, 0, 1)
];
int reads = 0;
var dates = Wave9_063_AutoCleanClockSamplingPolicy.CaptureThresholdDates(
    () => samples[reads++], sampledThresholds);

Check(reads == 3, "clock is sampled exactly once per source GetDateTime call");
Check(dates.OneMonth == new DateTime(2024, 12, 28), "first threshold uses the first sample");
Check(dates.SevenMonth == new DateTime(2025, 1, 2), "disabled second threshold still samples and uses the second value");
Check(dates.FourteenMonth == new DateTime(2025, 1, 1), "third threshold uses the third sample");

DateTime[] productionSamples =
[
    new DateTime(2025, 1, 1, 23, 59, 59),
    new DateTime(2025, 1, 2, 0, 0, 0),
    new DateTime(2025, 1, 3, 0, 0, 0)
];
var database = new FakeDatabase(new HumDataInfo
{
    Name = "test",
    CharacterName = "test",
    CreateDate = new DateTime(2025, 1, 1, 12, 0, 0),
    Level = 3
});
var host = new FakeHost(database, limits, productionSamples);
using (var form = new TFrmFDBExplore(host))
{
    form.CkLv7.Checked = false;
    form.Timer1Timer();
}

Check(host.ClockReads == 3, "production Timer1Timer reads the host clock three times");
Check(database.WasDeleted && host.DeletedOnlineName == "test",
    "production timer applies the third independently sampled threshold to cleanup");

Console.WriteLine("Wave9/063 FDBexpl clock sampling checks passed.");

sealed class FakeHost(FakeDatabase database, IReadOnlyList<HumAutoCleanLimit> limits, DateTime[] samples) : IFDBexplHost
{
    private int _clockReads;
    public IHumDataExplorerDatabase HumDataDB => database;
    public int TimerInterval => 1000;
    public bool AutoClearEnabled { get; set; } = true;
    public IReadOnlyList<HumAutoCleanLimit> AutoCleanLimits => limits;
    public bool IsClearMakeIndex(int makeIndex) => false;
    public bool Confirm(string message) => false;
    public void ShowInformation(string message) { }
    public string? RequestNewCharacterName() => null;
    public HumCopyRequest? RequestCopyRecord() => null;
    public void DeleteOnlineCharacter(string characterName) => DeletedOnlineName = characterName;
    public bool NewCharacterData(string name, int a, int b, int c, bool flag) => false;
    public bool CopyHumanData(string sourceName, string destinationName, string userId) => false;
    public List<string> ReadClearItemLog() => [];
    public void SaveClearItemLog(IReadOnlyList<string> newestFirstLines) { }
    public DateTime Now => samples[_clockReads++];
    public int ClockReads => _clockReads;
    public string? DeletedOnlineName { get; private set; }
}

sealed class FakeDatabase(HumDataInfo record) : IHumDataExplorerDatabase
{
    public int Count => WasDeleted ? 0 : 1;
    public bool WasDeleted { get; private set; }
    public bool Open() => true;
    public bool OpenEx() => true;
    public void Close() { }
    public IReadOnlyList<(string Name, int RecordIndex)> Find(string characterName) => [];
    public int Get(int index, out HumDataInfo value) { value = record; return index; }
    public void Delete(int index) => WasDeleted = true;
    public void Update(int index, HumDataInfo value) { }
    public void Rebuild() { }
}
