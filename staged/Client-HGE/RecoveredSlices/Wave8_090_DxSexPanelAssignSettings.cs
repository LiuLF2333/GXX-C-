namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

/// <summary>
/// Preserves the sex-setting portion of TDxSexPanel.Assign. Delphi copies the
/// two TSexImageSetting objects but leaves the destination IsMale and
/// UseSetting2 state untouched.
/// </summary>
public static class Wave8_090_DxSexPanelAssignSettings
{
    public static void CopySettings(DxSexPanel destination, DxSexPanel source)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(source);

        destination.SexImageSetting.Assign(source.SexImageSetting);
        destination.SexImageSetting2.Assign(source.SexImageSetting2);
    }
}
