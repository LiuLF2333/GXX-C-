using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void ExpectThrows<TException>(Action action, string message) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException(message);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uCustomHeroMagic.pas"));
Check(source.Contains("try\r\n      HeroMagicCount := IniFile.ReadInteger", StringComparison.Ordinal) ||
      source.Contains("try\n      HeroMagicCount := IniFile.ReadInteger", StringComparison.Ordinal),
    "Delphi protects INI load with a try/finally lifetime boundary");
Check(source.Contains("finally\r\n      IniFile.Free", StringComparison.Ordinal) ||
      source.Contains("finally\n      IniFile.Free", StringComparison.Ordinal),
    "Delphi frees the INI object when loading raises");
Check(source.Contains("if not DirectoryExists(g_Config.sEnvirDir) then", StringComparison.Ordinal) &&
      source.Contains("ForceDirectories(g_Config.sEnvirDir)", StringComparison.Ordinal) &&
      source.Contains("FileName := g_Config.sEnvirDir + 'CustomHeroMagic.ini'", StringComparison.Ordinal),
    "Delphi save creates the environment directory before opening the INI file");

var loadHost = new FakeHost { Exists = true };
loadHost.Ini.ThrowOnRead = (section, key) => section == "HeroMagic1" && key == "LevelChecked";
var loading = new CustomHeroMagicManager(loadHost);
ExpectThrows<IOException>(loading.LoadFromFile, "an INI read error propagates from LoadFromFile");
Check(loadHost.Ini.DisposeCount == 1, "the INI is disposed on exceptional load");
Check(loading.Count == 1 && loading[0] is { MagicId: 700, IsCustomMagic: true, UseRate: 9 },
    "entries already appended before a later Delphi read failure remain visible");
Check(loading.Count == 1, "default registration is skipped when the INI read raises");

var saveHost = new FakeHost { DirectoryExistsValue = false };
var saving = new CustomHeroMagicManager(saveHost);
HeroMagicDefinition item = saving.Add();
item.MagicId = 123;
item.IsChanged = true;
saving.SaveToFile();
Check(saveHost.CreateDirectoryCalls == 1 && saveHost.OpenCalls == 1 &&
      saveHost.LastOpenedPath == "C:\\Env\\CustomHeroMagic.ini",
    "save creates a missing directory before opening the expected INI path");
Check(saveHost.Ini.ReadInteger("Setup", "MagicCount", -1) == 1 && !item.IsChanged && saveHost.Ini.DisposeCount == 1,
    "a completed save writes count, clears item dirty state, and disposes the INI");

var failingSaveHost = new FakeHost { DirectoryExistsValue = false, ThrowOnCreateDirectory = true };
var failingSave = new CustomHeroMagicManager(failingSaveHost);
HeroMagicDefinition unsaved = failingSave.Add();
unsaved.IsChanged = true;
ExpectThrows<UnauthorizedAccessException>(failingSave.SaveToFile, "directory-creation errors propagate from SaveToFile");
Check(failingSaveHost.OpenCalls == 0 && unsaved.IsChanged,
    "failed directory creation prevents INI writes and does not clear the record dirty flag");

Console.WriteLine("Wave37/026 hero-magic load and save failure-boundary checks passed.");

sealed class FakeHost : ICustomHeroMagicHost
{
    public MemoryIni Ini { get; } = new();
    public bool Exists { get; set; }
    public bool DirectoryExistsValue { get; set; } = true;
    public bool ThrowOnCreateDirectory { get; set; }
    public int CreateDirectoryCalls { get; private set; }
    public int OpenCalls { get; private set; }
    public string? LastOpenedPath { get; private set; }
    public string EnvironmentDirectory => "C:\\Env\\";
    public bool FileExists(string path) => Exists;
    public bool DirectoryExists(string path) => DirectoryExistsValue;
    public void CreateDirectory(string path)
    {
        CreateDirectoryCalls++;
        if (ThrowOnCreateDirectory) throw new UnauthorizedAccessException(path);
    }
    public IHeroMagicIniFile OpenIni(string path)
    {
        OpenCalls++;
        LastOpenedPath = path;
        return Ini;
    }
    public bool IsCustomMagic(int magicId) => magicId == 700;
    public bool HasCustomHeroMagic(int magicId) => magicId == 700;
    public bool HasStandardHeroMagic(int magicId) => false;
}

sealed class MemoryIni : IHeroMagicIniFile
{
    private readonly Dictionary<(string Section, string Key), int> _integers = new();
    private readonly Dictionary<(string Section, string Key), bool> _booleans = new();
    public Func<string, string, bool>? ThrowOnRead { get; set; }
    public int DisposeCount { get; private set; }

    public int ReadInteger(string section, string key, int defaultValue)
    {
        MaybeThrow(section, key);
        if (_integers.TryGetValue((section, key), out int value)) return value;
        if (section == "Setup" && key == "MagicCount") return 2;
        if (section == "HeroMagic1" && key == "MagicID") return 700;
        if (section == "HeroMagic1" && key == "MagicType") return (int)UCustomHeroMagicType.WizardAttack;
        if (section == "HeroMagic1" && key == "UseRate") return 9;
        return defaultValue;
    }

    public bool ReadBoolean(string section, string key, bool defaultValue)
    {
        MaybeThrow(section, key);
        return _booleans.TryGetValue((section, key), out bool value) ? value : defaultValue;
    }

    public void WriteInteger(string section, string key, int value) => _integers[(section, key)] = value;
    public void WriteBoolean(string section, string key, bool value) => _booleans[(section, key)] = value;
    public void Dispose() => DisposeCount++;

    private void MaybeThrow(string section, string key)
    {
        if (ThrowOnRead?.Invoke(section, key) == true) throw new IOException($"read failed at {section}/{key}");
    }
}
