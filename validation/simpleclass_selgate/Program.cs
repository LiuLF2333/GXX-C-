using System;
using GameOfGeeM2.CSharp.SelGate;

static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }

using (var q = new TQueue(3))
{
    Require(q.Push((IntPtr)1), "push 1");
    Require(q.Push((IntPtr)2), "push 2");
    Require(q.Push((IntPtr)3), "push 3");
    Require(!q.Push((IntPtr)4), "full queue");
    Require(q[0] == (IntPtr)1 && q.Pop() == (IntPtr)1, "queue FIFO");
    Require(q.Push((IntPtr)4), "ring reuse");
    Require(q[0] == (IntPtr)2 && q[2] == (IntPtr)4, "queue wrap");
    Require(q.Peek().Data == (IntPtr)4, "Delphi Peek node pointer equivalent");
    int freed = 0;
    q.OnFreeEvent = (_, _) => freed++;
    q.Dispose();
    Require(freed == 3, "destructor drain");
}

var stack = new TStack(2);
Require(stack.IsEmpty && stack.Push((IntPtr)9) && stack.Push((IntPtr)10), "stack push");
Require(!stack.Push((IntPtr)11) && stack.Peek() == (IntPtr)10 && stack.Pop() == (IntPtr)10, "stack LIFO");
Require(stack[0] == IntPtr.Zero, "source sentinel index behavior");

var vector = new TVector(2);
vector.push_back((IntPtr)1); vector.push_back((IntPtr)2); vector.insert(1, (IntPtr)3);
Require(vector.Count == 3 && vector[1] == (IntPtr)3, "vector insert");
vector.Move(1, 2);
Require(vector[2] == (IntPtr)3, "vector move");
vector.Sort((a, b) => a.ToInt64().CompareTo(b.ToInt64()));
Require(vector[0] == (IntPtr)1 && vector[2] == (IntPtr)3, "vector sort");

var list = new TList(5);
var a = list.push_back((IntPtr)1)!;
var b = list.push_back((IntPtr)2)!;
var c = list.insert(a, (IntPtr)3)!;
Require(list.size == 3 && a.Next == b && b.Next == c, "insert at Begin follows Delphi push_back semantics");
Require(list.find((IntPtr)2) == b && list.erase(c) && list.size == 2, "list find/erase");
var otherList = new TList(2);
var foreign = otherList.push_back((IntPtr)99)!;
Require(!list.erase(foreign) && otherList.Ibegin == foreign && foreign.Next == otherList.Iend,
    "erase rejects iterators owned by another list");
Require(!list.erase(c), "erase rejects an iterator that has already been released");

Require(SimpleClassIntegerHelpers.StrToIntEx("123") == 123, "integer parse");
Require(SimpleClassIntegerHelpers.StrToIntEx("-214") == -214, "negative integer parse");
try { _ = SimpleClassIntegerHelpers.StrToIntEx("9"); throw new Exception("digit 9 should follow source error behavior"); }
catch (EStrToInt) { }
try { _ = SimpleClassIntegerHelpers.StrToIntEx("12345678901"); throw new Exception("length guard"); }
catch (EStrToInt) { }
Require(SimpleClassIntegerHelpers.IntToStrEx(7) is null && SimpleClassIntegerHelpers.IntToStrLEx(7) == 0, "source stubs");
Console.WriteLine("PASS");
