using GameOfGeeM2.CSharp.LoginGate;
var q = new TQueue(2);
if (!q.Push("a") || !q.Push("b") || q.Push("c") || (string?)q.Pop() != "a" || (string?)q.Pop() != "b" || !q.IsEmpty) throw new Exception("queue");
var s = new TStack(2);
if (!s.Push("a") || !s.Push("b") || s.Push("c") || (string?)s.Pop() != "b" || (string?)s.Pop() != "a") throw new Exception("stack");
var l = new TList(3); var one=l.push_back("one"); var two=l.push_back("two");
if(l.size!=2 || l.find("two")!=two || !l.erase(one) || l.size!=1) throw new Exception("list");
var equalA = new EqualValue("same");
var equalB = new EqualValue("same");
var identityList = new TList(3);
var identityNode = identityList.push_back(equalA)!;
if (identityList.find(equalB) is not null || identityList.find(equalA) != identityNode)
    throw new Exception("list lookup must use Pointer identity, not object Equals");
var identityVector = new TVector(2);
identityVector.push_back(equalA);
if (identityVector.IndexOf(equalB) != -1 || identityVector.IndexOf(equalA) != 0)
    throw new Exception("vector lookup must use Pointer identity, not object Equals");
var eraseList = new TList(4);
var eraseOne = eraseList.push_back("one")!;
var eraseTwo = eraseList.push_back("two")!;
var eraseThree = eraseList.push_back("three")!;
var eraseFour = eraseList.push_back("four")!;
if (!eraseList.erase(eraseTwo) || eraseTwo.Prior != eraseOne || eraseTwo.Next != eraseThree)
    throw new Exception("erase preserves iterator links");
if (eraseOne.Next != eraseThree || eraseThree.Prior != eraseOne || eraseList.size != 3)
    throw new Exception("erase relinks active neighbors");
var afterErase = new List<string>();
for (var current = eraseOne; current != null && current != eraseList.Iend;)
{
    if (ReferenceEquals(current, eraseThree)) eraseList.erase(current);
    else afterErase.Add((string)current.Value!);
    current = current.Next;
}
if (!afterErase.SequenceEqual(new[] { "one", "four" }) || eraseThree.Next != eraseFour)
    throw new Exception("advance with Next after erase");
var foreignList = new TList(2);
var foreignNode = foreignList.push_back("foreign")!;
if (eraseList.erase(foreignNode) || foreignList.Ibegin != foreignNode || foreignNode.Next != foreignList.Iend)
    throw new Exception("erase must reject an iterator owned by another list");
if (eraseList.erase(eraseTwo) || eraseList.erase(eraseThree))
    throw new Exception("erase must reject already-freed iterators");
var v=new TVector(0); v.push_back("a"); v.push_back("b"); v.insert(1,"x"); v.Move(1,2);
if((string?)v[1]!="b" || (string?)v[2]!="x") throw new Exception("vector");
if(SimpleNumberConversions.StrToIntEx("12")!=12) throw new Exception("source digit weights");
if(SimpleNumberConversions.StrToIntEx("1234")!=1234) throw new Exception("multi-digit source weights");
Console.WriteLine("PASS");
sealed class EqualValue(string value)
{
    public string Value { get; } = value;
    public override bool Equals(object? obj) => obj is EqualValue other && other.Value == Value;
    public override int GetHashCode() => Value.GetHashCode();
}
