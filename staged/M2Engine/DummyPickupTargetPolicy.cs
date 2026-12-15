namespace GameOfGeeM2.CSharp.M2Engine;

public enum DummyPickupTargetAction
{
    Reselect,
    MoveToItem,
    PickUp
}

/// <summary>Determines which action Delphi StartPickUpItem takes for its current selection.</summary>
public static class DummyPickupTargetPolicy
{
    public static DummyPickupTargetAction Select(bool moveToItem, bool alreadyAtItem)
    {
        if (alreadyAtItem) return DummyPickupTargetAction.PickUp;
        return moveToItem ? DummyPickupTargetAction.MoveToItem : DummyPickupTargetAction.Reselect;
    }
}
