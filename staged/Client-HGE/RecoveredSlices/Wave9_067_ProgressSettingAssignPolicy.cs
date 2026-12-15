using GameOfGeeM2.CSharp.ClientHge.DxComponent;

namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>
/// Field projection for Delphi TProgressSetting.Assign. The source copies the
/// renderer/font/value fields but deliberately does not copy
/// FImageProgressX/FImageProgressY; those two offsets remain on the target.
/// This isolated policy makes that assignment boundary explicit.
/// </summary>
public sealed record Wave9_067_ProgressFontFields(
    string Name,
    int Size,
    int Style,
    int Color,
    int BackgroundColor,
    bool Bold);

public sealed record Wave9_067_ProgressSettingFields(
    GetImageHandler? OnGetImage,
    ImageType ImageType,
    Wave9_067_ProgressFontFields Font,
    int ImageBG,
    int ImageProgress,
    ProgressValueType ValueType,
    string ValueSplite,
    DxProgressValueAlignment ValueAlignment,
    string ValuePrefix,
    string ValueSuffix,
    uint Max,
    uint Min,
    uint Value,
    int ImageProgressX,
    int ImageProgressY);

public static class Wave9_067_ProgressSettingAssignPolicy
{
    public static Wave9_067_ProgressSettingFields Assign(
        Wave9_067_ProgressSettingFields destination,
        Wave9_067_ProgressSettingFields source)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(source);

        return destination with
        {
            OnGetImage = source.OnGetImage,
            ImageType = source.ImageType,
            Font = source.Font,
            ImageBG = source.ImageBG,
            ImageProgress = source.ImageProgress,
            ValueType = source.ValueType,
            ValueSplite = source.ValueSplite,
            ValueAlignment = source.ValueAlignment,
            ValuePrefix = source.ValuePrefix,
            ValueSuffix = source.ValueSuffix,
            Max = source.Max,
            Min = source.Min,
            Value = source.Value
            // Delphi does not assign ImageProgressX or ImageProgressY.
        };
    }
}
