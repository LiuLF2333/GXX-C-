namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredSlices;

/// <summary>
/// Store operations used by the M2Engine item-drop configuration slice. Implementations
/// should provide Delphi TIniFile-style reads and writes for the Setup section.
/// </summary>
public interface IGameConfigItemDropStore
{
    bool ReadBool(string section, string key, bool defaultValue);
    int ReadInteger(string section, string key, int defaultValue);
    void WriteBool(string section, string key, bool value);
    void WriteInteger(string section, string key, int value);
}

/// <summary>Host-owned values for the standalone-equipment death-drop settings.</summary>
public sealed class GameConfigItemDropValues
{
    public const int RateSlotCount = 30; // THumanUseItems = 0..MAX_USE_ITEM_COUNT-1.
    private readonly int[] _rates;

    public bool DropUseItem { get; set; }
    public int DieRedDropUseItemOneRate { get; set; }
    public IReadOnlyList<int> DieDropUseItemRates => _rates;

    public GameConfigItemDropValues()
    {
        _rates = new int[RateSlotCount];
        Array.Fill(_rates, 30);
        DieRedDropUseItemOneRate = 20;
    }

    private GameConfigItemDropValues(bool dropUseItem, int oneRate, int[] rates)
    {
        if (rates.Length != RateSlotCount)
            throw new ArgumentException($"Expected exactly {RateSlotCount} drop-rate slots.", nameof(rates));
        DropUseItem = dropUseItem;
        DieRedDropUseItemOneRate = oneRate;
        _rates = (int[])rates.Clone();
    }

    /// <summary>
    /// Matches M2Share's Delphi global initialization: DropUseItem false, the red-name
    /// one-item rate 20, and all 30 item-category rates 30.
    /// </summary>
    public static GameConfigItemDropValues DelphiDefaults() =>
        new();

    /// <summary>Creates values returned by an external config loader, enforcing the Delphi fixed-array size.</summary>
    public static GameConfigItemDropValues FromValues(bool dropUseItem, int oneRate, IReadOnlyList<int> rates)
    {
        ArgumentNullException.ThrowIfNull(rates);
        if (rates.Count != RateSlotCount)
            throw new ArgumentException($"Expected exactly {RateSlotCount} drop-rate slots.", nameof(rates));
        return new GameConfigItemDropValues(dropUseItem, oneRate, rates.ToArray());
    }

    public int GetRate(int index)
    {
        ValidateIndex(index);
        return _rates[index];
    }

    public void SetRate(int index, int value)
    {
        ValidateIndex(index);
        _rates[index] = value;
    }

    public GameConfigItemDropValues Copy() =>
        new(DropUseItem, DieRedDropUseItemOneRate, _rates);

    private static void ValidateIndex(int index)
    {
        if ((uint)index >= RateSlotCount)
            throw new ArgumentOutOfRangeException(nameof(index), index, $"Rate slot must be in 0..{RateSlotCount - 1}.");
    }
}

/// <summary>
/// Behavior slice for GameConfig's item-drop percentages. Values are the same live
/// g_Config fields changed by the form events; persistence order and clean-state timing
/// mirror ButtonDieDropUseItemSaveClick and uModValue.
/// </summary>
public sealed class GameConfigItemDropPersistence
{
    private readonly IGameConfigItemDropStore _store;

    public GameConfigItemDropPersistence(IGameConfigItemDropStore store, GameConfigItemDropValues values)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        Values = values ?? throw new ArgumentNullException(nameof(values));
    }

    public GameConfigItemDropValues Values { get; }
    public bool IsOpen { get; private set; }
    public bool IsDirty { get; private set; }
    public bool ShouldSendServerConfig { get; private set; }

    /// <summary>Models the form's boOpened guard. Opening the page resets its dirty flags.</summary>
    public void Open()
    {
        IsOpen = false;
        IsDirty = false;
        ShouldSendServerConfig = false;
        IsOpen = true;
    }

    public void Close() => IsOpen = false;

    public void SetDropUseItem(bool value)
    {
        if (!IsOpen) return;
        Values.DropUseItem = value;
        MarkModified();
    }

    public void SetDieRedDropUseItemOneRate(int value)
    {
        if (!IsOpen) return;
        Values.DieRedDropUseItemOneRate = value;
        MarkModified();
    }

    /// <summary>
    /// Handles ScrollBarDieDropUseItemRate0Change for any Tag. DFM has controls for
    /// tags 0..18; the backing Delphi array and persistence keys cover all 30 slots.
    /// </summary>
    public void SetDieDropUseItemRate(int tag, int position)
    {
        if (!IsOpen) return;
        Values.SetRate(tag, position);
        MarkModified();
    }

    /// <summary>
    /// Mirrors M2Share's existing-key fallback: negative values first cause the live
    /// default to be written, then the key is read again. Boolean DropUseItem is read
    /// with the current global value as its default and is not materialized if missing.
    /// </summary>
    public void Load()
    {
        const string section = "Setup";
        Values.DropUseItem = _store.ReadBool(section, "DropUseItem", Values.DropUseItem);

        if (_store.ReadInteger(section, "DieRedDropUseItemOneRate", -1) < 0)
            _store.WriteInteger(section, "DieRedDropUseItemOneRate", Values.DieRedDropUseItemOneRate);
        Values.DieRedDropUseItemOneRate = _store.ReadInteger(
            section, "DieRedDropUseItemOneRate", Values.DieRedDropUseItemOneRate);

        for (int i = 0; i < GameConfigItemDropValues.RateSlotCount; i++)
        {
            string key = RateKey(i);
            if (_store.ReadInteger(section, key, -1) < 0)
                _store.WriteInteger(section, key, Values.GetRate(i));
            Values.SetRate(i, _store.ReadInteger(section, key, Values.GetRate(i)));
        }
    }

    /// <summary>
    /// Writes bool, one-rate, then 30 indexed rates in ascending index order. The source
    /// calls uModValue only after every write; a write exception propagates and leaves
    /// IsDirty/ShouldSendServerConfig untouched, with later keys not attempted.
    /// </summary>
    public void Save()
    {
        const string section = "Setup";
        _store.WriteBool(section, "DropUseItem", Values.DropUseItem);
        _store.WriteInteger(section, "DieRedDropUseItemOneRate", Values.DieRedDropUseItemOneRate);
        for (int i = 0; i < GameConfigItemDropValues.RateSlotCount; i++)
            _store.WriteInteger(section, RateKey(i), Values.GetRate(i));

        // Equivalent to uModValue after successful persistence.
        IsDirty = false;
        ShouldSendServerConfig = false;
    }

    public static string RateKey(int index)
    {
        if ((uint)index >= GameConfigItemDropValues.RateSlotCount)
            throw new ArgumentOutOfRangeException(nameof(index));
        return "DieDropUseItemRates" + index;
    }

    private void MarkModified() => IsDirty = true;
}
