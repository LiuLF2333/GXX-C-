using GameOfGeeM2.CSharp.ClientHge.GameConfig.Common;

namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>
/// Source-backed projection of GameConfigDlgs.LoadPlugIn's JSY config flags.
/// ClientConfigs[51] is the persisted scene-shake value, whose dialog enum slot
/// is ckSceneShake (ordinal 53); it is not the dialog slot at ordinal 51.
/// </summary>
public static class Wave9_011_JsyConfigFlagProjection
{
    public const int SceneShakeClientConfigIndex = 51;
    public const int SceneShakeDialogConfigIndex = (int)TConfigChecked.ckSceneShake;

    public static void Apply(IGameConfigDialog dialog, IReadOnlyList<bool> clientConfigFlags)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        ArgumentNullException.ThrowIfNull(clientConfigFlags);

        for (int index = 0; index < clientConfigFlags.Count; index++)
            dialog.SetConfigChecked(index, clientConfigFlags[index]);

        if (clientConfigFlags.Count > SceneShakeClientConfigIndex)
            dialog.SetConfigChecked(SceneShakeDialogConfigIndex, clientConfigFlags[SceneShakeClientConfigIndex]);
    }
}
