using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.ClientHge;

DropItemEffectLayout.Validate();
if (Marshal.SizeOf<DropItemEffect>() != 16) throw new Exception("record size");

using var list = new DropItemEffectList();
var first = list.Add(new DropItemEffect { ItemEffectIndex = 12, FileIndex = -1, Time = 25 });
list.Add(new DropItemEffect { ItemEffectIndex = 2, StartIndex = 100 });
list.Add(new DropItemEffect { ItemEffectIndex = ushort.MaxValue, ImageCount = 1 });
if (list.Count != 3 || list.IndexOf(12) != 0) throw new Exception("unsorted lookup");

var replacement = list.Add(new DropItemEffect { ItemEffectIndex = 12, FileIndex = 5, Time = 90 });
if (!ReferenceEquals(first, replacement) || list.Count != 3 || list[0]!.Value.FileIndex != 5)
    throw new Exception("duplicate replacement / stable reference");

// Delphi Items[index] and Get return PDropItemEffect. Writes through the returned
// pointer mutate the list's stored record, rather than a copied record value.
replacement.Value.FileIndex = 17;
replacement.Value.DrawCenter = true;
if (list.Get(12)!.Value.FileIndex != 17 || !list[0]!.Value.DrawCenter)
    throw new Exception("entry exposes the stored record by reference");

list.Sort();
for (int i = 1; i < list.Count; i++)
    if (list[i - 1]!.Value.ItemEffectIndex > list[i]!.Value.ItemEffectIndex)
        throw new Exception("sort order");
if (list.Get(ushort.MaxValue) is null || list[-1] is not null || list[list.Count] is not null)
    throw new Exception("boundaries");

list.Clear();
if (list.Count != 0 || list.IndexOf(12) != -1) throw new Exception("clear");
Console.WriteLine("Drop item effect layout and collection checks passed.");
