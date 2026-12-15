namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Reads the fixed HeroBagItemCounts array from the shared M2 configuration.</summary>
public interface IHeroBagItemCountSettings
{
    int GetValue(int index);
}

/// <summary>Sink corresponding to ComboBoxBagItemCount.Items in the original form.</summary>
public interface IHeroBagItemCountOptionSink
{
    void Clear();
    void AddObject(string caption, int objectValue);
}

/// <summary>
/// The independently portable HeroBagItemCounts projection from
/// TfrmFunctionConfig.DoOpen. Other form fields and RefGeneral/RefMagicSkill remain
/// part of the larger FunctionConfig host and are deliberately outside this slice.
/// </summary>
public static class FunctionConfigOpenPolicy
{
    private static readonly string[] HeroBagItemCountCaptions = ["10格", "20格", "30格", "35格", "40格"];

    /// <summary>
    /// Clears existing options first, then adds each fixed configuration entry in array order.
    /// The caption is positional and intentionally independent of the stored level; for example,
    /// the first option is captioned "10格" while the default stored value is 1.
    /// </summary>
    public static void PopulateHeroBagItemCountOptions(
        IHeroBagItemCountSettings settings,
        IHeroBagItemCountOptionSink options)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(options);

        options.Clear();
        for (int index = 0; index < HeroBagItemCountCaptions.Length; index++)
        {
            string caption = HeroBagItemCountCaptions[index];
            int configuredLevel = settings.GetValue(index);
            options.AddObject(caption, configuredLevel);
        }
    }
}
