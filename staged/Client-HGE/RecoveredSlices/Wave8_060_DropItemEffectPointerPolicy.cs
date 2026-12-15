namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>
/// Reference-cell projection for Delphi's PDropItemEffect return values. Delphi callers
/// can mutate any record field through an Item/ Get/ Add pointer, and an Add for an
/// existing index overwrites the same allocated record rather than replacing its address.
/// </summary>
public sealed class DropItemEffectPointerCell
{
    public DropItemEffect Value;

    public DropItemEffectPointerCell(DropItemEffect value) => Value = value;

    public void Replace(DropItemEffect value) => Value = value;
}
