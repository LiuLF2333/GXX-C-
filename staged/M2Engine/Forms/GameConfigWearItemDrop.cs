namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>Host-owned settings for GameConfig's worn-equipment drop-rate page.</summary>
public sealed class GameConfigWearItemDropSettings
{
    public const int WearItemCount = 30; // MAX_USE_ITEM_COUNT in Common/Grobal2.pas
    public bool DropUseItem { get; set; }
    public int DieRedDropUseItemOneRate { get; set; } = 20;
    public int[] DieDropUseItemRates { get; set; } = Enumerable.Repeat(30, WearItemCount).ToArray();

    public GameConfigWearItemDropSettings Copy() => new()
    {
        DropUseItem = DropUseItem,
        DieRedDropUseItemOneRate = DieRedDropUseItemOneRate,
        DieDropUseItemRates = (int[])DieDropUseItemRates.Clone()
    };
}

public readonly record struct GameConfigRateSlider(int Tag, int Minimum, int Maximum, int Position);

public interface IGameConfigWearItemDropHost
{
    void WriteBool(string section, string key, bool value);
    void WriteInteger(string section, string key, int value);
}

/// <summary>
/// Isolated behavior slice for the wear-item drop probability controls in
/// GameConfig.pas. The Delphi form displays tags 0..18; the persisted setting
/// array still contains 30 entries and the save handler writes all of them.
/// </summary>
public sealed class GameConfigWearItemDropEditor
{
    public const int FirstVisibleTag = 0;
    public const int LastVisibleTag = 18;
    public const int SliderMinimum = 1;
    public const int SliderMaximum = 1000;

    private readonly IGameConfigWearItemDropHost _host;

    public GameConfigWearItemDropEditor(IGameConfigWearItemDropHost host) =>
        _host = host ?? throw new ArgumentNullException(nameof(host));

    public GameConfigWearItemDropSettings Settings { get; private set; } = new();
    public bool IsOpen { get; private set; }
    public bool IsDirty { get; private set; }
    public IReadOnlyDictionary<int, string> SliderText { get; private set; } = new Dictionary<int, string>();

    public void Open(GameConfigWearItemDropSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.DieDropUseItemRates is null || settings.DieDropUseItemRates.Length != GameConfigWearItemDropSettings.WearItemCount)
            throw new ArgumentException($"Expected exactly {GameConfigWearItemDropSettings.WearItemCount} wear-item rates.", nameof(settings));

        IsOpen = false;
        IsDirty = false;
        Settings = settings;

        // The form sets Min/Max to 1/1000 for every actual TScrollBar, then
        // assigns its value by Tag. Thus the static save array includes 30
        // entries, but only the 19 visible controls get slider/text state.
        var text = new Dictionary<int, string>();
        for (var tag = FirstVisibleTag; tag <= LastVisibleTag; tag++)
            text.Add(tag, Clamp(Settings.DieDropUseItemRates[tag]).ToString(System.Globalization.CultureInfo.InvariantCulture));
        SliderText = text;
        IsOpen = true;
    }

    public IReadOnlyList<GameConfigRateSlider> VisibleSliders() =>
        Enumerable.Range(FirstVisibleTag, LastVisibleTag - FirstVisibleTag + 1)
            .Select(tag => new GameConfigRateSlider(tag, SliderMinimum, SliderMaximum,
                Clamp(Settings.DieDropUseItemRates[tag])))
            .ToArray();

    /// <summary>
    /// Mirrors ScrollBarDieDropUseItemRate0Change: display text is updated
    /// even before the form is fully open; shared config and dirty state are
    /// changed only after boOpened becomes true.
    /// </summary>
    public void SetRate(int tag, int position)
    {
        if (tag < FirstVisibleTag || tag > LastVisibleTag)
            throw new ArgumentOutOfRangeException(nameof(tag), "No visible scrollbar exists for this tag.");
        var value = Clamp(position);
        var text = new Dictionary<int, string>(SliderText)
        {
            [tag] = value.ToString(System.Globalization.CultureInfo.InvariantCulture)
        };
        SliderText = text;
        if (!IsOpen) return;
        Settings.DieDropUseItemRates[tag] = value;
        IsDirty = true;
    }

    public void SetDropUseItem(bool enabled)
    {
        if (!IsOpen) return;
        Settings.DropUseItem = enabled;
        IsDirty = true;
    }

    public void SetRedDropOneRate(int value)
    {
        if (!IsOpen) return;
        Settings.DieRedDropUseItemOneRate = value;
        IsDirty = true;
    }

    public void Save()
    {
        if (!IsOpen) return;
        _host.WriteBool("Setup", "DropUseItem", Settings.DropUseItem);
        _host.WriteInteger("Setup", "DieRedDropUseItemOneRate", Settings.DieRedDropUseItemOneRate);
        for (var i = 0; i < GameConfigWearItemDropSettings.WearItemCount; i++)
            _host.WriteInteger("Setup", $"DieDropUseItemRates{i}", Settings.DieDropUseItemRates[i]);
        IsDirty = false;
    }

    private static int Clamp(int value) => Math.Clamp(value, SliderMinimum, SliderMaximum);
}
