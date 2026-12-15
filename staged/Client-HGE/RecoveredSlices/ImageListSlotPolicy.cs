using System;

namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>Host-owned archive lifecycle exposed by an entry in MShare.TImageList.ImagesArr.</summary>
public interface IImageListSlotResource
{
    void InitializeImages();
    void FinalizeImages();
    void Free();
}

/// <summary>
/// Array-slot semantics recovered from MShare.TImageList. Valid SetIndex assignments are
/// direct pointer replacements (including nil and an already-used reference); invalid
/// indexes are ignored. ReleaseOwnedSlots mirrors the base destructor's per-slot
/// Finalize/FreeAndNil sequence, including duplicate references and exception propagation.
/// </summary>
public sealed class ImageListSlotPolicy
{
    private readonly IImageListSlotResource?[] _slots;

    public ImageListSlotPolicy(IEnumerable<IImageListSlotResource?>? slots = null) =>
        _slots = slots?.ToArray() ?? [];

    public int Count => _slots.Length;

    /// <summary>Equivalent storage view of a slot; negative and out-of-range indexes return nil.</summary>
    public IImageListSlotResource? GetSlot(int index) =>
        (uint)index < (uint)_slots.Length ? _slots[index] : null;

    /// <summary>
    /// Exact SetIndex guard: assign only when Index is between Low(ImagesArr) and
    /// High(ImagesArr), inclusive. The array is zero-based; a valid null/duplicate assignment
    /// is not normalized and replacing a slot does not finalize its previous object.
    /// </summary>
    public void SetSlot(int index, IImageListSlotResource? resource)
    {
        if ((uint)index < (uint)_slots.Length)
            _slots[index] = resource;
    }

    /// <summary>
    /// Matches TMonImageList.Initialize: keep each existing slot untouched; for each nil
    /// slot, store the newly created object first and then initialize the object read back
    /// from that slot. The array loop bounds are captured before iteration. A null factory
    /// result reaches the dereference and throws, while the nil assignment remains visible.
    /// </summary>
    public void InitializeMissingSlots(Func<int, IImageListSlotResource?> create)
    {
        ArgumentNullException.ThrowIfNull(create);
        int count = _slots.Length;
        for (int index = 0; index < count; index++)
        {
            if (_slots[index] is null)
            {
                _slots[index] = create(index);
                _slots[index]!.InitializeImages();
            }
        }
    }

    /// <summary>
    /// Mirrors TImageList.Destroy. The original for-loop captures its upper bound on entry,
    /// visits current slots in order, skips nil, calls Finalize, then performs FreeAndNil on
    /// that slot. There is intentionally no identity deduplication or exception handling.
    /// </summary>
    public void ReleaseOwnedSlots()
    {
        int count = _slots.Length;
        for (int index = 0; index < count; index++)
        {
            IImageListSlotResource? current = _slots[index];
            if (current is null)
                continue;

            current.FinalizeImages();

            // FreeAndNil reads the var argument after Finalize returns, sets the slot to nil,
            // then frees that current reference. This preserves replacement/nil mutations
            // made by a host Finalize callback as well as the source's visible ordering.
            IImageListSlotResource? toFree = _slots[index];
            _slots[index] = null;
            toFree?.Free();
        }
    }
}
