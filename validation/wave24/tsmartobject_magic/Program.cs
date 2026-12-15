using GameOfGeeM2.CSharp.M2Engine;

void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

var smartObject = new TSmartObject();
var magic = new TUserMagic { MagicInfo = new TMagic(), btLevel = 4 };
smartObject.m_MagicList.Add(magic);
Check(smartObject.m_MagicList.Count == 1, "Delphi TList Count is projected");
Check(ReferenceEquals(smartObject.m_MagicList.Items[0], magic), "TList Items preserve managed record identity");

smartObject.m_SayList.Add("later", (uint)20);
smartObject.m_SayList.Add("earlier", (uint)10);
smartObject.m_SayList.CustomSort(TSmartObject.ObjLongWordSort_2);
Check(smartObject.m_SayList.Strings[0] == "earlier", "ObjLongWordSort_2 sorts ascending by associated tick");
Check(Convert.ToUInt32(smartObject.m_SayList.Objects[0]) == 10, "sort keeps TStringList text/object pairs together");
smartObject.m_SayList.Objects[0] = (uint)30;
Check(Convert.ToUInt32(smartObject.m_SayList.Objects[0]) == 30, "TStringList Objects setter updates the stored association");
Check(TSmartObject.ObjLongWordSort_2(new("bad", "not a tick"), new("ok", (uint)1)) == 0,
    "legacy object-to-LongWord conversion exceptions are swallowed");

Console.WriteLine("TSmartObject magic and say-list state checks passed.");

