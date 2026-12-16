using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        var host = new StubPetEditorHost();
        using var form = new GamePetEditorForm(host);
        Dictionary<string, Control> fields = GetFields(form);
        ComboBox firstEffectList = (ComboBox)fields["ShowFile1"];
        ComboBox secondEffectList = (ComboBox)fields["ShowFile2"];
        CheckSaveState(form, pets: true, settings: true, experience: true, "initial controls");

        TabControl tabs = (TabControl)form.Controls[0];

        int shownCount = 0;
        form.Shown += (_, _) =>
        {
            try
            {
                shownCount++;
                if (shownCount == 1)
                {
                    CheckSaveState(form, pets: false, settings: false, experience: true, "first open");

                    tabs.SelectedIndex = 2;
                    CheckBox openPets = (CheckBox)fields["boOpenGamePet"];
                    openPets.Checked = !openPets.Checked;
                    CheckSaveState(form, pets: true, settings: true, experience: true, "setting edit");

                    Invoke(form, "SaveSettings");
                    CheckSaveState(form, pets: true, settings: false, experience: true, "save settings");

                    tabs.SelectedIndex = 0;
                    Invoke(form, "SavePets");
                    CheckSaveState(form, pets: false, settings: false, experience: true, "save pets");

                    tabs.SelectedIndex = 1;
                    Invoke(form, "SaveExperience");
                    CheckSaveState(form, pets: false, settings: false, experience: false, "save experience");
                }
                else
                {
                    CheckSaveState(form, pets: false, settings: false, experience: false, "reopen after experience save");
                }
            }
            finally
            {
                form.Close();
            }
        };

        form.DoOpen();
        Check(shownCount == 1, "first DoOpen shows the actual WinForms form");
        CheckEffectImages(firstEffectList, "first animation choice list");
        CheckEffectImages(secondEffectList, "second animation choice list");

        form.DoOpen();
        Check(shownCount == 2, "second DoOpen shows the same form instance again");
        CheckEffectImages(firstEffectList, "first animation choice list after reopening");
        CheckEffectImages(secondEffectList, "second animation choice list after reopening");

        Console.WriteLine("GamePetEditor reopen checks passed.");
    }

    private static Dictionary<string, Control> GetFields(GamePetEditorForm form)
    {
        FieldInfo? field = typeof(GamePetEditorForm).GetField("fields", BindingFlags.Instance | BindingFlags.NonPublic);
        if (field?.GetValue(form) is not Dictionary<string, Control> controls)
            throw new InvalidOperationException("Could not access the real form's animation controls.");
        return controls;
    }

    private static Button GetButton(GamePetEditorForm form, string name)
    {
        FieldInfo? field = typeof(GamePetEditorForm).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        return field?.GetValue(form) as Button ?? throw new InvalidOperationException($"Could not access {name}.");
    }

    private static void Invoke(GamePetEditorForm form, string methodName)
    {
        MethodInfo? method = typeof(GamePetEditorForm).GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
        if (method is null) throw new InvalidOperationException($"Could not access {methodName}.");
        method.Invoke(form, null);
    }

    private static void CheckSaveState(GamePetEditorForm form, bool pets, bool settings, bool experience, string label)
    {
        Check(GetButton(form, "savePetsButton").Enabled == pets, $"{label}: unexpected pet-save enabled state");
        Check(GetButton(form, "saveSettingsButton").Enabled == settings, $"{label}: unexpected settings-save enabled state");
        Check(GetButton(form, "saveExperienceButton").Enabled == experience, $"{label}: unexpected experience-save enabled state");
    }

    private static void CheckEffectImages(ComboBox choices, string label)
    {
        string[] expected = ["根据Appr计算", "effect-a", "effect-b"];
        if (!choices.Items.Cast<string>().SequenceEqual(expected, StringComparer.Ordinal))
            throw new InvalidOperationException($"{label}: expected [{string.Join(", ", expected)}], got [{string.Join(", ", choices.Items.Cast<string>())}]");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

internal sealed class StubPetEditorHost : IPetEditorHost
{
    public IReadOnlyList<MonsterInfo> Monsters { get; } = Array.Empty<MonsterInfo>();
    public IReadOnlyList<string> EffectImages { get; } = ["effect-a", "effect-b"];
    public IList<GamePetConfig> GamePetConfigs { get; } = new List<GamePetConfig>();
    public IDictionary<string, object> Settings { get; } = new Dictionary<string, object>(StringComparer.Ordinal);
    public uint[] PetNeedExps { get; } = new uint[1001];
    public uint[] OldPetNeedExps { get; } = new uint[1001];
    public bool ClientPickItemsKeyEnabled => true;
    public void SaveGamePetsConfig() { }
    public void WriteSetupValue(string key, object value) { }
    public void WritePetExperience(string key, uint value) { }
    public void SendServerConfig() { }
}
