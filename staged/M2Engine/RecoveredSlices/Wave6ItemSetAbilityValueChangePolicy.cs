namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

public interface IItemSetAbilityValueChangeHost
{
    void FocusItemTypeSelector();
    void ShowNoItemTypeWarning(string message, string caption);
    void WriteAbilityValue(int itemTypeIndex, string valueKind, int value);
    void MarkItemSetModified();
}

/// <summary>Ports ItemSet.pas new-ability numeric edit change handlers.</summary>
public static class Wave6ItemSetAbilityValueChangePolicy
{
    public const string WarningMessage = "请选择一个装备类型！";
    public const string WarningCaption = "提示信息";

    /// <summary>
    /// The Delphi event first checks form-open state, then tests for a selected
    /// item type. On a missing selection it focuses before showing the warning;
    /// otherwise it writes the config value before marking the dialog modified.
    /// </summary>
    public static bool Change(bool formIsOpen, int selectedItemType, string valueKind, int value,
        IItemSetAbilityValueChangeHost host)
    {
        ArgumentNullException.ThrowIfNull(valueKind);
        ArgumentNullException.ThrowIfNull(host);
        if (!formIsOpen)
            return false;

        if (selectedItemType < 0)
        {
            host.FocusItemTypeSelector();
            host.ShowNoItemTypeWarning(WarningMessage, WarningCaption);
            return false;
        }

        host.WriteAbilityValue(selectedItemType, valueKind, value);
        host.MarkItemSetModified();
        return true;
    }
}
