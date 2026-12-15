using System;
using System.Drawing;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Delphi TShiftState set bits used by the mouse header callback.</summary>
[Flags]
public enum ItemHintHeaderShiftState : uint
{
    None = 0,
    Shift = 1u << 0,
    Alt = 1u << 1,
    Ctrl = 1u << 2,
    Left = 1u << 3,
    Right = 1u << 4,
    Middle = 1u << 5,
    Double = 1u << 6,
    Touch = 1u << 7,
    Pen = 1u << 8
}

/// <summary>Subset of TVTHeaderHitInfo used by TfrmGUI.vstItemHintTextHeaderClick.</summary>
public readonly record struct ItemHintTextHeaderHitInfo(ItemHintHeaderShiftState Shift);

/// <summary>Adapter for Sender.Columns[index].Left.</summary>
public interface IItemHintTextHeader
{
    IItemHintTextHeaderTree Treeview { get; }
    int GetColumnLeft(int index);
}

/// <summary>Adapter for TVirtualStringTree.ClientToScreen(Point).</summary>
public interface IItemHintTextHeaderTree
{
    Point ClientToScreen(Point point);
}

/// <summary>Adapter for pmRestoreText.Popup(screenX, screenY).</summary>
public interface IRestoreItemHintTextPopup
{
    void Popup(int screenX, int screenY);
}

/// <summary>
/// Exact recovered translation of the header handler: only Shift+Left (and no other shift
/// state bits) opens the restore-text popup, positioned at column 3's left edge and client Y=3.
/// All other clicks leave the header and popup untouched.
/// </summary>
public static class TfrmGUI_vstItemHintTextHeaderClick
{
    public const int HintTextColumnIndex = 3;
    public const int PopupClientY = 3;
    public const ItemHintHeaderShiftState RequiredShift =
        ItemHintHeaderShiftState.Shift | ItemHintHeaderShiftState.Left;

    public static bool Execute(IItemHintTextHeader sender, ItemHintTextHeaderHitInfo hitInfo,
        IRestoreItemHintTextPopup restoreTextPopup)
    {
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(restoreTextPopup);

        if (hitInfo.Shift != RequiredShift) return false;

        IItemHintTextHeaderTree tree = sender.Treeview ??
            throw new InvalidOperationException("The header must be attached to its virtual tree.");
        Point clientPoint = new(sender.GetColumnLeft(HintTextColumnIndex), PopupClientY);
        Point screenPoint = tree.ClientToScreen(clientPoint);
        restoreTextPopup.Popup(screenPoint.X, screenPoint.Y);
        return true;
    }
}
