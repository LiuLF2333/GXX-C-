using System;
using System.Collections.Generic;
using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>One source TItemEffect row; identity carries the original pointer/tag value.</summary>
public sealed record TViewList2EffectCatalogSourceItem(int Index, object Identity);

/// <summary>One source TFoundryItem row.</summary>
public sealed record TViewList2FoundryCatalogSourceItem(
    string ItemName, int ItemCount, int ItemRate, object Identity);

/// <summary>Read boundary for the global g_ItemEffects and g_FoundryItemList collections.</summary>
public interface IViewList2EffectCatalogSource
{
    IReadOnlyList<TViewList2EffectCatalogSourceItem> GetItemEffects();

    /// <remarks>Null represents Delphi's g_FoundryItemList = nil.</remarks>
    IReadOnlyList<TViewList2FoundryCatalogSourceItem>? GetFoundryItems();
}

/// <summary>Presentation boundary for list boxes and the foundry list view.</summary>
public interface IViewList2EffectCatalogPresentation
{
    int EffectListSelectedIndex { get; }
    int EffectComboSelectedIndex { get; }

    // RefItemEffectList reads this distinct list's count for its list-selection guard.
    int EffectItemAuxiliaryListCount { get; }

    int FoundrySelectedIndex { get; }

    void ClearEffectList();
    void AddEffectListItem(string text, object sourceIdentity);
    void SetEffectListSelectedIndex(int index);

    void ClearEffectCombo();
    void AddEffectComboItem(string text, object sourceIdentity);
    void SetEffectComboSelectedIndex(int index);

    void BeginFoundryUpdate();
    void ClearFoundryItems();
    void AddFoundryRow(string caption, object rowIdentity, string itemName,
        object subItemIdentity, string itemCount, string itemRate);
    void SetFoundrySelectedIndex(int index);
    void EndFoundryUpdate();
}

/// <summary>
/// The missing list-building behavior from TFrmViewList2.RefItemEffectList and
/// RefFoundryItemList. Collection order and source-object identity are retained. The
/// separate auxiliary-list bound check and the combo selection guard intentionally
/// reproduce the source routine's observable index behavior.
/// </summary>
public sealed class ViewList2EffectCatalog
{
    private readonly IViewList2EffectCatalogSource _source;
    private readonly IViewList2EffectCatalogPresentation _view;

    public ViewList2EffectCatalog(IViewList2EffectCatalogSource source,
        IViewList2EffectCatalogPresentation view)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _view = view ?? throw new ArgumentNullException(nameof(view));
    }

    public void RefItemEffectList()
    {
        int selectedEffect = _view.EffectListSelectedIndex;
        int selectedCombo = _view.EffectComboSelectedIndex;
        IReadOnlyList<TViewList2EffectCatalogSourceItem> effects = _source.GetItemEffects();

        _view.ClearEffectList();
        _view.ClearEffectCombo();
        foreach (TViewList2EffectCatalogSourceItem effect in effects)
        {
            string text = "特效编号:" + effect.Index.ToString(CultureInfo.InvariantCulture);
            _view.AddEffectListItem(text, effect.Identity);
            _view.AddEffectComboItem(text, effect.Identity);
        }

        // Delphi checks ListBoxEffectItemList.Count, not lstEffectList.Count.
        if (selectedEffect >= 0 && selectedEffect < _view.EffectItemAuxiliaryListCount)
            _view.SetEffectListSelectedIndex(selectedEffect);

        // Delphi guards using selectedEffect, then restores selectedCombo.
        if (selectedEffect >= 0 && selectedEffect < effects.Count)
            _view.SetEffectComboSelectedIndex(selectedCombo);
    }

    public void RefFoundryItemList()
    {
        int selected = _view.FoundrySelectedIndex;
        IReadOnlyList<TViewList2FoundryCatalogSourceItem>? items = _source.GetFoundryItems();

        _view.BeginFoundryUpdate();
        try
        {
            _view.ClearFoundryItems();
            if (items is not null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    TViewList2FoundryCatalogSourceItem item = items[i];
                    _view.AddFoundryRow(
                        i.ToString(CultureInfo.InvariantCulture),
                        item.Identity,
                        item.ItemName,
                        item.Identity,
                        item.ItemCount.ToString(CultureInfo.InvariantCulture),
                        item.ItemRate.ToString(CultureInfo.InvariantCulture));
                }
            }

            if (selected >= 0 && items is not null && selected < items.Count)
                _view.SetFoundrySelectedIndex(selected);
        }
        finally
        {
            _view.EndFoundryUpdate();
        }
    }
}
