using GameOfGeeM2.CSharp.ClientHge;
var buff = new TClientBuffList();
if (buff.m_nButtonTop != 0 || buff.m_nClientBuffTop != 0) throw new Exception("Default field values differ from Delphi zero initialization.");
buff.m_nButtonTop = -12;
buff.m_nClientBuffTop = int.MaxValue;
if (buff.m_nButtonTop != -12 || buff.m_nClientBuffTop != int.MaxValue) throw new Exception("Mutable integer field round-trip failed.");
Console.WriteLine("ClientBuff field smoke passed.");
