using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

ApplicationConfiguration.Initialize();

var host = new FakeHost();
var pet = new GamePetConfig { Name = "Wolf" };
pet.Values["ShowFile1"] = 1;
pet.Values["ShowFile2"] = 2;
host.GamePetConfigs.Add(pet);
host.Settings["boEnabledPetAttack"] = true;
host.Settings["boPetPickupToMaster"] = true;
host.Settings["boPetPickupFullToMaster"] = false;

using var form = new GamePetEditorForm(host);
Dictionary<string, Control> fields = GetFields(form);
Button editPet = GetButton(form, "editPetButton");
Button savePets = GetButton(form, "savePetsButton");
Button saveSettings = GetButton(form, "saveSettingsButton");
int shownCount = 0;

form.Shown += (_, _) =>
{
    try
    {
        shownCount++;
        if (shownCount == 1)
        {
            Require(((CheckBox)fields["boEnabledPetAttack"]).Checked, "DoOpen loads the attack checkbox from host settings");
            Require(((CheckBox)fields["boPetPickupToMaster"]).Checked, "DoOpen loads pickup-to-master checkbox from host settings");
            Require(!fields["boPetPickupFullToMaster"].Enabled, "pickup-to-master disables the dependent checkbox");

            var firstAnimation = (ComboBox)fields["ShowFile1"];
            var secondAnimation = (ComboBox)fields["ShowFile2"];
            Require(firstAnimation.SelectedIndex == 1, "DoOpen loads the first pet animation selection");
            Require(secondAnimation.SelectedIndex == 2, "DoOpen loads the second pet animation selection");

            firstAnimation.SelectedIndex = 2;
            editPet.PerformClick();
            Require(savePets.Enabled, "editing the selected pet enables its save action");
            savePets.PerformClick();
            Require(!savePets.Enabled, "saving the selected pet clears the pet dirty state");

            ((CheckBox)fields["boEnabledPetAttack"]).Checked = false;
            ((CheckBox)fields["boEnabledPetPickup"]).Checked = true;
            Require(saveSettings.Enabled, "changing settings enables the settings save action");
            form.Controls.OfType<TabControl>().Single().SelectedIndex = 2;
            saveSettings.PerformClick();
            Require(!saveSettings.Enabled, "saving settings clears the settings dirty state");
        }
        else
        {
            Require(((CheckBox)fields["boEnabledPetAttack"]).Checked == false, "reopening reloads the saved attack checkbox state");
            Require(((CheckBox)fields["boEnabledPetPickup"]).Checked, "reopening reloads the saved pickup checkbox state");
            Require(((ComboBox)fields["ShowFile1"]).SelectedIndex == 2, "reopening reloads the saved pet animation selection");
        }
    }
    finally
    {
        form.Close();
    }
};

DialogResult firstClose = form.DoOpen();
Require(shownCount == 1, "DoOpen shows the real modal form once");
Require(firstClose == DialogResult.Cancel, "closing the form returns the modal cancel result");
Require(host.Settings["boEnabledPetAttack"] is false, "checkbox change persists in host settings");
Require(host.Settings["boEnabledPetPickup"] is true, "second checkbox change persists in host settings");
Require(host.SetupValues["EnabledPetAttack"] is false, "settings save writes the engine setup key");
Require(host.SetupValues["EnabledPetPickup"] is true, "settings save writes the second engine setup key");
Require(host.SendCount == 1, "settings save sends one server config update");
Require(pet.Values["ShowFile1"] is int firstIndex && firstIndex == 2, "pet edit persists the selected animation index");
Require(host.SavePetCount == 1, "pet save calls the host persistence hook once");

DialogResult secondClose = form.DoOpen();
Require(shownCount == 2, "DoOpen can reopen the same form instance after close");
Require(secondClose == DialogResult.Cancel, "reopened form also closes with the modal cancel result");

Console.WriteLine("Wave12/037 GamePetEditor form settings, pet selection, and close checks passed.");

static Dictionary<string, Control> GetFields(GamePetEditorForm form)
{
    FieldInfo? field = typeof(GamePetEditorForm).GetField("fields", BindingFlags.Instance | BindingFlags.NonPublic);
    if (field?.GetValue(form) is not Dictionary<string, Control> controls)
        throw new InvalidOperationException("Could not access the real form controls.");
    return controls;
}

static Button GetButton(GamePetEditorForm form, string name)
{
    FieldInfo? field = typeof(GamePetEditorForm).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
    if (field?.GetValue(form) is not Button button)
        throw new InvalidOperationException($"Could not access the real form button {name}.");
    return button;
}

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeHost : IPetEditorHost
{
    public IReadOnlyList<MonsterInfo> Monsters { get; } = [new MonsterInfo("Wolf", 50)];
    public IReadOnlyList<string> EffectImages { get; } = ["effect-a", "effect-b"];
    public IList<GamePetConfig> GamePetConfigs { get; } = new List<GamePetConfig>();
    public IDictionary<string, object> Settings { get; } = new Dictionary<string, object>(StringComparer.Ordinal);
    public Dictionary<string, object> SetupValues { get; } = new(StringComparer.Ordinal);
    public uint[] PetNeedExps { get; } = new uint[1001];
    public uint[] OldPetNeedExps { get; } = new uint[1001];
    public bool ClientPickItemsKeyEnabled => true;
    public int SavePetCount { get; private set; }
    public int SendCount { get; private set; }
    public void SaveGamePetsConfig() => SavePetCount++;
    public void WriteSetupValue(string key, object value) => SetupValues[key] = value;
    public void WritePetExperience(string key, uint value) { }
    public void SendServerConfig() => SendCount++;
}
