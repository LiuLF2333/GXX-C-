using System;
using GameOfGeeM2.CSharp.ClientHge;

var value = new TClientBuffList();
if (value.m_nButtonTop != 0 || value.m_nClientBuffTop != 0)
    throw new InvalidOperationException("ClientBuff fields must default to zero.");
value.m_nButtonTop = 11;
value.m_nClientBuffTop = 29;
if (value.m_nButtonTop != 11 || value.m_nClientBuffTop != 29)
    throw new InvalidOperationException("ClientBuff fields must remain mutable.");
Console.WriteLine("ClientBuff parity OK");
