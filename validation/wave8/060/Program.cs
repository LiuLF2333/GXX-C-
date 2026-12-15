using GameOfGeeM2.CSharp.ClientHge;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var initial = new DropItemEffect { ItemEffectIndex = 17, FileIndex = 3, Time = 10 };
var pointer = new DropItemEffectPointerCell(initial);

// Pascal PDropItemEffect aliases the whole packed record, including individual fields.
pointer.Value.Time = 99;
pointer.Value.OffsetX = -12;
Require(pointer.Value.Time == 99 && pointer.Value.OffsetX == -12,
    "writes through a returned pointer must mutate the same record");

// Delphi Add updates the existing allocation in place for an existing ItemEffectIndex.
var observer = pointer;
pointer.Replace(new DropItemEffect { ItemEffectIndex = 17, FileIndex = -4, Time = 250 });
Require(ReferenceEquals(pointer, observer), "duplicate Add must preserve the allocation identity");
Require(observer.Value.FileIndex == -4 && observer.Value.Time == 250,
    "existing pointer observers must see the replacement record");

Console.WriteLine("Drop-item effect pointer alias semantics passed.");
