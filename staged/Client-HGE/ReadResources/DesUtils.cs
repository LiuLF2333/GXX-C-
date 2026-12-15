using System;
using System.Buffers.Binary;
using System.Text;

namespace GameOfGeeM2.CSharp.ClientHge.ReadResources;

/// <summary>
/// C# port of Client-HGE/ReadResources/DesUtils.pas.
/// This preserves the custom 20-byte chaining, DES round tables, and key hash.
/// </summary>
public static class DesUtils
{
    private const int BlockSize = 20;
    private static readonly byte[] Shifts2 = { 0, 0, 1, 1, 1, 1, 1, 1, 0, 1, 1, 1, 1, 1, 1, 0 };
    private static readonly uint[][] DesSkb = new uint[][]
    {
        new uint[] { 0x00000000u, 0x00000010u, 0x20000000u, 0x20000010u, 0x00010000u, 0x00010010u, 0x20010000u, 0x20010010u, 0x00000800u, 0x00000810u, 0x20000800u, 0x20000810u, 0x00010800u, 0x00010810u, 0x20010800u, 0x20010810u, 0x00000020u, 0x00000030u, 0x20000020u, 0x20000030u, 0x00010020u, 0x00010030u, 0x20010020u, 0x20010030u, 0x00000820u, 0x00000830u, 0x20000820u, 0x20000830u, 0x00010820u, 0x00010830u, 0x20010820u, 0x20010830u, 0x00080000u, 0x00080010u, 0x20080000u, 0x20080010u, 0x00090000u, 0x00090010u, 0x20090000u, 0x20090010u, 0x00080800u, 0x00080810u, 0x20080800u, 0x20080810u, 0x00090800u, 0x00090810u, 0x20090800u, 0x20090810u, 0x00080020u, 0x00080030u, 0x20080020u, 0x20080030u, 0x00090020u, 0x00090030u, 0x20090020u, 0x20090030u, 0x00080820u, 0x00080830u, 0x20080820u, 0x20080830u, 0x00090820u, 0x00090830u, 0x20090820u, 0x20090830u },
        new uint[] { 0x00000000u, 0x02000000u, 0x00002000u, 0x02002000u, 0x00200000u, 0x02200000u, 0x00202000u, 0x02202000u, 0x00000004u, 0x02000004u, 0x00002004u, 0x02002004u, 0x00200004u, 0x02200004u, 0x00202004u, 0x02202004u, 0x00000400u, 0x02000400u, 0x00002400u, 0x02002400u, 0x00200400u, 0x02200400u, 0x00202400u, 0x02202400u, 0x00000404u, 0x02000404u, 0x00002404u, 0x02002404u, 0x00200404u, 0x02200404u, 0x00202404u, 0x02202404u, 0x10000000u, 0x12000000u, 0x10002000u, 0x12002000u, 0x10200000u, 0x12200000u, 0x10202000u, 0x12202000u, 0x10000004u, 0x12000004u, 0x10002004u, 0x12002004u, 0x10200004u, 0x12200004u, 0x10202004u, 0x12202004u, 0x10000400u, 0x12000400u, 0x10002400u, 0x12002400u, 0x10200400u, 0x12200400u, 0x10202400u, 0x12202400u, 0x10000404u, 0x12000404u, 0x10002404u, 0x12002404u, 0x10200404u, 0x12200404u, 0x10202404u, 0x12202404u },
        new uint[] { 0x00000000u, 0x00000001u, 0x00040000u, 0x00040001u, 0x01000000u, 0x01000001u, 0x01040000u, 0x01040001u, 0x00000002u, 0x00000003u, 0x00040002u, 0x00040003u, 0x01000002u, 0x01000003u, 0x01040002u, 0x01040003u, 0x00000200u, 0x00000201u, 0x00040200u, 0x00040201u, 0x01000200u, 0x01000201u, 0x01040200u, 0x01040201u, 0x00000202u, 0x00000203u, 0x00040202u, 0x00040203u, 0x01000202u, 0x01000203u, 0x01040202u, 0x01040203u, 0x08000000u, 0x08000001u, 0x08040000u, 0x08040001u, 0x09000000u, 0x09000001u, 0x09040000u, 0x09040001u, 0x08000002u, 0x08000003u, 0x08040002u, 0x08040003u, 0x09000002u, 0x09000003u, 0x09040002u, 0x09040003u, 0x08000200u, 0x08000201u, 0x08040200u, 0x08040201u, 0x09000200u, 0x09000201u, 0x09040200u, 0x09040201u, 0x08000202u, 0x08000203u, 0x08040202u, 0x08040203u, 0x09000202u, 0x09000203u, 0x09040202u, 0x09040203u },
        new uint[] { 0x00000000u, 0x00100000u, 0x00000100u, 0x00100100u, 0x00000008u, 0x00100008u, 0x00000108u, 0x00100108u, 0x00001000u, 0x00101000u, 0x00001100u, 0x00101100u, 0x00001008u, 0x00101008u, 0x00001108u, 0x00101108u, 0x04000000u, 0x04100000u, 0x04000100u, 0x04100100u, 0x04000008u, 0x04100008u, 0x04000108u, 0x04100108u, 0x04001000u, 0x04101000u, 0x04001100u, 0x04101100u, 0x04001008u, 0x04101008u, 0x04001108u, 0x04101108u, 0x00020000u, 0x00120000u, 0x00020100u, 0x00120100u, 0x00020008u, 0x00120008u, 0x00020108u, 0x00120108u, 0x00021000u, 0x00121000u, 0x00021100u, 0x00121100u, 0x00021008u, 0x00121008u, 0x00021108u, 0x00121108u, 0x04020000u, 0x04120000u, 0x04020100u, 0x04120100u, 0x04020008u, 0x04120008u, 0x04020108u, 0x04120108u, 0x04021000u, 0x04121000u, 0x04021100u, 0x04121100u, 0x04021008u, 0x04121008u, 0x04021108u, 0x04121108u },
        new uint[] { 0x00000000u, 0x10000000u, 0x00010000u, 0x10010000u, 0x00000004u, 0x10000004u, 0x00010004u, 0x10010004u, 0x20000000u, 0x30000000u, 0x20010000u, 0x30010000u, 0x20000004u, 0x30000004u, 0x20010004u, 0x30010004u, 0x00100000u, 0x10100000u, 0x00110000u, 0x10110000u, 0x00100004u, 0x10100004u, 0x00110004u, 0x10110004u, 0x20100000u, 0x30100000u, 0x20110000u, 0x30110000u, 0x20100004u, 0x30100004u, 0x20110004u, 0x30110004u, 0x00001000u, 0x10001000u, 0x00011000u, 0x10011000u, 0x00001004u, 0x10001004u, 0x00011004u, 0x10011004u, 0x20001000u, 0x30001000u, 0x20011000u, 0x30011000u, 0x20001004u, 0x30001004u, 0x20011004u, 0x30011004u, 0x00101000u, 0x10101000u, 0x00111000u, 0x10111000u, 0x00101004u, 0x10101004u, 0x00111004u, 0x10111004u, 0x20101000u, 0x30101000u, 0x20111000u, 0x30111000u, 0x20101004u, 0x30101004u, 0x20111004u, 0x30111004u },
        new uint[] { 0x00000000u, 0x08000000u, 0x00000008u, 0x08000008u, 0x00000400u, 0x08000400u, 0x00000408u, 0x08000408u, 0x00020000u, 0x08020000u, 0x00020008u, 0x08020008u, 0x00020400u, 0x08020400u, 0x00020408u, 0x08020408u, 0x00000001u, 0x08000001u, 0x00000009u, 0x08000009u, 0x00000401u, 0x08000401u, 0x00000409u, 0x08000409u, 0x00020001u, 0x08020001u, 0x00020009u, 0x08020009u, 0x00020401u, 0x08020401u, 0x00020409u, 0x08020409u, 0x02000000u, 0x0A000000u, 0x02000008u, 0x0A000008u, 0x02000400u, 0x0A000400u, 0x02000408u, 0x0A000408u, 0x02020000u, 0x0A020000u, 0x02020008u, 0x0A020008u, 0x02020400u, 0x0A020400u, 0x02020408u, 0x0A020408u, 0x02000001u, 0x0A000001u, 0x02000009u, 0x0A000009u, 0x02000401u, 0x0A000401u, 0x02000409u, 0x0A000409u, 0x02020001u, 0x0A020001u, 0x02020009u, 0x0A020009u, 0x02020401u, 0x0A020401u, 0x02020409u, 0x0A020409u },
        new uint[] { 0x00000000u, 0x00000100u, 0x00080000u, 0x00080100u, 0x01000000u, 0x01000100u, 0x01080000u, 0x01080100u, 0x00000010u, 0x00000110u, 0x00080010u, 0x00080110u, 0x01000010u, 0x01000110u, 0x01080010u, 0x01080110u, 0x00200000u, 0x00200100u, 0x00280000u, 0x00280100u, 0x01200000u, 0x01200100u, 0x01280000u, 0x01280100u, 0x00200010u, 0x00200110u, 0x00280010u, 0x00280110u, 0x01200010u, 0x01200110u, 0x01280010u, 0x01280110u, 0x00000200u, 0x00000300u, 0x00080200u, 0x00080300u, 0x01000200u, 0x01000300u, 0x01080200u, 0x01080300u, 0x00000210u, 0x00000310u, 0x00080210u, 0x00080310u, 0x01000210u, 0x01000310u, 0x01080210u, 0x01080310u, 0x00200200u, 0x00200300u, 0x00280200u, 0x00280300u, 0x01200200u, 0x01200300u, 0x01280200u, 0x01280300u, 0x00200210u, 0x00200310u, 0x00280210u, 0x00280310u, 0x01200210u, 0x01200310u, 0x01280210u, 0x01280310u },
        new uint[] { 0x00000000u, 0x04000000u, 0x00040000u, 0x04040000u, 0x00000002u, 0x04000002u, 0x00040002u, 0x04040002u, 0x00002000u, 0x04002000u, 0x00042000u, 0x04042000u, 0x00002002u, 0x04002002u, 0x00042002u, 0x04042002u, 0x00000020u, 0x04000020u, 0x00040020u, 0x04040020u, 0x00000022u, 0x04000022u, 0x00040022u, 0x04040022u, 0x00002020u, 0x04002020u, 0x00042020u, 0x04042020u, 0x00002022u, 0x04002022u, 0x00042022u, 0x04042022u, 0x00000800u, 0x04000800u, 0x00040800u, 0x04040800u, 0x00000802u, 0x04000802u, 0x00040802u, 0x04040802u, 0x00002800u, 0x04002800u, 0x00042800u, 0x04042800u, 0x00002802u, 0x04002802u, 0x00042802u, 0x04042802u, 0x00000820u, 0x04000820u, 0x00040820u, 0x04040820u, 0x00000822u, 0x04000822u, 0x00040822u, 0x04040822u, 0x00002820u, 0x04002820u, 0x00042820u, 0x04042820u, 0x00002822u, 0x04002822u, 0x00042822u, 0x04042822u }
    };
    private static readonly uint[][] DesSptrans = new uint[][]
    {
        new uint[] { 0x02080800u, 0x00080000u, 0x02000002u, 0x02080802u, 0x02000000u, 0x00080802u, 0x00080002u, 0x02000002u, 0x00080802u, 0x02080800u, 0x02080000u, 0x00000802u, 0x02000802u, 0x02000000u, 0x00000000u, 0x00080002u, 0x00080000u, 0x00000002u, 0x02000800u, 0x00080800u, 0x02080802u, 0x02080000u, 0x00000802u, 0x02000800u, 0x00000002u, 0x00000800u, 0x00080800u, 0x02080002u, 0x00000800u, 0x02000802u, 0x02080002u, 0x00000000u, 0x00000000u, 0x02080802u, 0x02000800u, 0x00080002u, 0x02080800u, 0x00080000u, 0x00000802u, 0x02000800u, 0x02080002u, 0x00000800u, 0x00080800u, 0x02000002u, 0x00080802u, 0x00000002u, 0x02000002u, 0x02080000u, 0x02080802u, 0x00080800u, 0x02080000u, 0x02000802u, 0x02000000u, 0x00000802u, 0x00080002u, 0x00000000u, 0x00080000u, 0x02000000u, 0x02000802u, 0x02080800u, 0x00000002u, 0x02080002u, 0x00000800u, 0x00080802u },
        new uint[] { 0x40108010u, 0x00000000u, 0x00108000u, 0x40100000u, 0x40000010u, 0x00008010u, 0x40008000u, 0x00108000u, 0x00008000u, 0x40100010u, 0x00000010u, 0x40008000u, 0x00100010u, 0x40108000u, 0x40100000u, 0x00000010u, 0x00100000u, 0x40008010u, 0x40100010u, 0x00008000u, 0x00108010u, 0x40000000u, 0x00000000u, 0x00100010u, 0x40008010u, 0x00108010u, 0x40108000u, 0x40000010u, 0x40000000u, 0x00100000u, 0x00008010u, 0x40108010u, 0x00100010u, 0x40108000u, 0x40008000u, 0x00108010u, 0x40108010u, 0x00100010u, 0x40000010u, 0x00000000u, 0x40000000u, 0x00008010u, 0x00100000u, 0x40100010u, 0x00008000u, 0x40000000u, 0x00108010u, 0x40008010u, 0x40108000u, 0x00008000u, 0x00000000u, 0x40000010u, 0x00000010u, 0x40108010u, 0x00108000u, 0x40100000u, 0x40100010u, 0x00100000u, 0x00008010u, 0x40008000u, 0x40008010u, 0x00000010u, 0x40100000u, 0x00108000u },
        new uint[] { 0x04000001u, 0x04040100u, 0x00000100u, 0x04000101u, 0x00040001u, 0x04000000u, 0x04000101u, 0x00040100u, 0x04000100u, 0x00040000u, 0x04040000u, 0x00000001u, 0x04040101u, 0x00000101u, 0x00000001u, 0x04040001u, 0x00000000u, 0x00040001u, 0x04040100u, 0x00000100u, 0x00000101u, 0x04040101u, 0x00040000u, 0x04000001u, 0x04040001u, 0x04000100u, 0x00040101u, 0x04040000u, 0x00040100u, 0x00000000u, 0x04000000u, 0x00040101u, 0x04040100u, 0x00000100u, 0x00000001u, 0x00040000u, 0x00000101u, 0x00040001u, 0x04040000u, 0x04000101u, 0x00000000u, 0x04040100u, 0x00040100u, 0x04040001u, 0x00040001u, 0x04000000u, 0x04040101u, 0x00000001u, 0x00040101u, 0x04000001u, 0x04000000u, 0x04040101u, 0x00040000u, 0x04000100u, 0x04000101u, 0x00040100u, 0x04000100u, 0x00000000u, 0x04040001u, 0x00000101u, 0x04000001u, 0x00040101u, 0x00000100u, 0x04040000u },
        new uint[] { 0x00401008u, 0x10001000u, 0x00000008u, 0x10401008u, 0x00000000u, 0x10400000u, 0x10001008u, 0x00400008u, 0x10401000u, 0x10000008u, 0x10000000u, 0x00001008u, 0x10000008u, 0x00401008u, 0x00400000u, 0x10000000u, 0x10400008u, 0x00401000u, 0x00001000u, 0x00000008u, 0x00401000u, 0x10001008u, 0x10400000u, 0x00001000u, 0x00001008u, 0x00000000u, 0x00400008u, 0x10401000u, 0x10001000u, 0x10400008u, 0x10401008u, 0x00400000u, 0x10400008u, 0x00001008u, 0x00400000u, 0x10000008u, 0x00401000u, 0x10001000u, 0x00000008u, 0x10400000u, 0x10001008u, 0x00000000u, 0x00001000u, 0x00400008u, 0x00000000u, 0x10400008u, 0x10401000u, 0x00001000u, 0x10000000u, 0x10401008u, 0x00401008u, 0x00400000u, 0x10401008u, 0x00000008u, 0x10001000u, 0x00401008u, 0x00400008u, 0x00401000u, 0x10400000u, 0x10001008u, 0x00001008u, 0x10000000u, 0x10000008u, 0x10401000u },
        new uint[] { 0x08000000u, 0x00010000u, 0x00000400u, 0x08010420u, 0x08010020u, 0x08000400u, 0x00010420u, 0x08010000u, 0x00010000u, 0x00000020u, 0x08000020u, 0x00010400u, 0x08000420u, 0x08010020u, 0x08010400u, 0x00000000u, 0x00010400u, 0x08000000u, 0x00010020u, 0x00000420u, 0x08000400u, 0x00010420u, 0x00000000u, 0x08000020u, 0x00000020u, 0x08000420u, 0x08010420u, 0x00010020u, 0x08010000u, 0x00000400u, 0x00000420u, 0x08010400u, 0x08010400u, 0x08000420u, 0x00010020u, 0x08010000u, 0x00010000u, 0x00000020u, 0x08000020u, 0x08000400u, 0x08000000u, 0x00010400u, 0x08010420u, 0x00000000u, 0x00010420u, 0x08000000u, 0x00000400u, 0x00010020u, 0x08000420u, 0x00000400u, 0x00000000u, 0x08010420u, 0x08010020u, 0x08010400u, 0x00000420u, 0x00010000u, 0x00010400u, 0x08010020u, 0x08000400u, 0x00000420u, 0x00000020u, 0x00010420u, 0x08010000u, 0x08000020u },
        new uint[] { 0x80000040u, 0x00200040u, 0x00000000u, 0x80202000u, 0x00200040u, 0x00002000u, 0x80002040u, 0x00200000u, 0x00002040u, 0x80202040u, 0x00202000u, 0x80000000u, 0x80002000u, 0x80000040u, 0x80200000u, 0x00202040u, 0x00200000u, 0x80002040u, 0x80200040u, 0x00000000u, 0x00002000u, 0x00000040u, 0x80202000u, 0x80200040u, 0x80202040u, 0x80200000u, 0x80000000u, 0x00002040u, 0x00000040u, 0x00202000u, 0x00202040u, 0x80002000u, 0x00002040u, 0x80000000u, 0x80002000u, 0x00202040u, 0x80202000u, 0x00200040u, 0x00000000u, 0x80002000u, 0x80000000u, 0x00002000u, 0x80200040u, 0x00200000u, 0x00200040u, 0x80202040u, 0x00202000u, 0x00000040u, 0x80202040u, 0x00202000u, 0x00200000u, 0x80002040u, 0x80000040u, 0x80200000u, 0x00202040u, 0x00000000u, 0x00002000u, 0x80000040u, 0x80002040u, 0x80202000u, 0x80200000u, 0x00002040u, 0x00000040u, 0x80200040u },
        new uint[] { 0x00004000u, 0x00000200u, 0x01000200u, 0x01000004u, 0x01004204u, 0x00004004u, 0x00004200u, 0x00000000u, 0x01000000u, 0x01000204u, 0x00000204u, 0x01004000u, 0x00000004u, 0x01004200u, 0x01004000u, 0x00000204u, 0x01000204u, 0x00004000u, 0x00004004u, 0x01004204u, 0x00000000u, 0x01000200u, 0x01000004u, 0x00004200u, 0x01004004u, 0x00004204u, 0x01004200u, 0x00000004u, 0x00004204u, 0x01004004u, 0x00000200u, 0x01000000u, 0x00004204u, 0x01004000u, 0x01004004u, 0x00000204u, 0x00004000u, 0x00000200u, 0x01000000u, 0x01004004u, 0x01000204u, 0x00004204u, 0x00004200u, 0x00000000u, 0x00000200u, 0x01000004u, 0x00000004u, 0x01000200u, 0x00000000u, 0x01000204u, 0x01000200u, 0x00004200u, 0x00000204u, 0x00004000u, 0x01004204u, 0x01000000u, 0x01004200u, 0x00000004u, 0x00004004u, 0x01004204u, 0x01000004u, 0x01004200u, 0x01004000u, 0x00004004u },
        new uint[] { 0x20800080u, 0x20820000u, 0x00020080u, 0x00000000u, 0x20020000u, 0x00800080u, 0x20800000u, 0x20820080u, 0x00000080u, 0x20000000u, 0x00820000u, 0x00020080u, 0x00820080u, 0x20020080u, 0x20000080u, 0x20800000u, 0x00020000u, 0x00820080u, 0x00800080u, 0x20020000u, 0x20820080u, 0x20000080u, 0x00000000u, 0x00820000u, 0x20000000u, 0x00800000u, 0x20020080u, 0x20800080u, 0x00800000u, 0x00020000u, 0x20820000u, 0x00000080u, 0x00800000u, 0x00020000u, 0x20000080u, 0x20820080u, 0x00020080u, 0x20000000u, 0x00000000u, 0x00820000u, 0x20800080u, 0x20020080u, 0x20020000u, 0x00800080u, 0x20820000u, 0x00000080u, 0x00800080u, 0x20020000u, 0x20820080u, 0x00800000u, 0x20800000u, 0x20000080u, 0x00820000u, 0x00020080u, 0x20020080u, 0x20800000u, 0x00000080u, 0x20820000u, 0x00820080u, 0x00000000u, 0x20000000u, 0x20800080u, 0x00020000u, 0x00820080u }
    };

    /// <summary>
    /// Encrypts the data using the legacy custom DES mode. The output must have at least
    /// the same length as the input. Input and output may overlap.
    /// </summary>
    public static void EncryptDesNew(ReadOnlySpan<byte> input, Span<byte> output, string key)
        => Transform(input, output, key, decrypt: false);

    /// <summary>Decrypts data produced by <see cref="EncryptDesNew"/>.</summary>
    public static void DecryptDesNew(ReadOnlySpan<byte> input, Span<byte> output, string key)
        => Transform(input, output, key, decrypt: true);

    private static void Transform(ReadOnlySpan<byte> input, Span<byte> output, string key, bool decrypt)
    {
        if (output.Length < input.Length)
            throw new ArgumentException("Output buffer is shorter than input.", nameof(output));
        if (input.Overlaps(output, out int offset) && offset != 0)
        {
            byte[] copy = input.ToArray();
            TransformCore(copy, output, key, decrypt);
            return;
        }
        TransformCore(input, output, key, decrypt);
    }

    private static void TransformCore(ReadOnlySpan<byte> input, Span<byte> output, string key, bool decrypt)
    {
        uint[] keyData = CreateKeySchedule(DeriveKey(key));
        byte[] chain = new byte[BlockSize];
        Array.Fill(chain, (byte)0x8F);
        EncryptBlock(chain.AsSpan(0, 8), keyData, initializationVector: true);

        int fullBlocks = input.Length / BlockSize;
        for (int block = 0; block < fullBlocks; block++)
        {
            int offset = block * BlockSize;
            ReadOnlySpan<byte> source = input.Slice(offset, BlockSize);
            Span<byte> destination = output.Slice(offset, BlockSize);
            if (decrypt)
            {
                byte[] ciphertext = source.ToArray();
                source.CopyTo(destination);
                DecryptBlock(destination[..8], keyData);
                XorInPlace(destination, chain);
                ciphertext.CopyTo(chain, 0);
            }
            else
            {
                source.CopyTo(destination);
                XorInPlace(destination, chain);
                EncryptBlock(destination[..8], keyData);
                destination.CopyTo(chain);
            }
        }

        int remainder = input.Length % BlockSize;
        if (remainder != 0)
        {
            EncryptBlock(chain.AsSpan(0, 8), keyData);
            int offset = fullBlocks * BlockSize;
            for (int i = 0; i < remainder; i++)
                output[offset + i] = (byte)(input[offset + i] ^ chain[i]);
        }
    }

    private static void XorInPlace(Span<byte> data, ReadOnlySpan<byte> mask)
    {
        for (int i = 0; i < data.Length; i++)
            data[i] ^= mask[i];
    }

    // The Pascal routine builds Key64 but calls DoInit(@KeyB), reading eight bytes
    // from a LongWord stack local. That depends on Delphi compiler stack layout and
    // cannot be reproduced deterministically in managed code. This port uses the
    // explicitly assembled Key64 bytes; confirm against known ciphertext fixtures
    // from the target Delphi build before relying on binary compatibility.
    private static byte[] DeriveKey(string key)
    {
        // Delphi 10.2's string is UTF-16. In this unit it is also exposed as PByte
        // for the CRC loop, while Length counts UTF-16 code units; mirror that exact
        // raw-memory view instead of encoding the string as UTF-8 or ANSI.
        byte[] utf16 = Encoding.Unicode.GetBytes(key);
        ReadOnlySpan<byte> crcInput = utf16.AsSpan(0, key.Length);
        uint keyA = 0;
        uint keyB = 0;
        if (key.Length != 0)
        {
            keyA = Crc32(crcInput, 0xDBC66688u);
            (uint a, uint b, uint c) = LookupHash(key);
            keyB = c;
            keyA ^= keyB;
        }

        byte[] key64 = new byte[8];
        BinaryPrimitives.WriteUInt32LittleEndian(key64.AsSpan(0, 4), keyA);
        BinaryPrimitives.WriteUInt32LittleEndian(key64.AsSpan(4, 4), keyB);
        return key64;
    }

    private static uint Crc32(ReadOnlySpan<byte> bytes, uint seed)
    {
        uint crc = seed ^ 0xFFFFFFFFu;
        foreach (byte value in bytes)
            crc = (crc >> 8) ^ CrcTable[(crc ^ value) & 0xFF];
        return crc ^ 0xFFFFFFFFu;
    }

    private static readonly uint[] CrcTable = BuildCrcTable();
    private static uint[] BuildCrcTable()
    {
        uint[] table = new uint[256];
        for (uint i = 0; i < table.Length; i++)
        {
            uint c = i;
            for (int bit = 0; bit < 8; bit++)
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[i] = c;
        }
        return table;
    }

    private static (uint A, uint B, uint C) LookupHash(string key)
    {
        uint a = 0xAD2832E3u, b = 0x50FF46DEu, c = 0xF07BB613u;
        int offset = 0, remaining = key.Length;
        while (remaining >= 12)
        {
            a = unchecked(a + U32(key[offset], key[offset + 1], key[offset + 2], key[offset + 3]));
            // Preserve the source's byte order, including its swapped positions.
            b = unchecked(b + ((uint)key[offset + 5] | ((uint)key[offset + 4] << 8) |
                ((uint)key[offset + 6] << 16) | ((uint)key[offset + 7] << 24)));
            c = unchecked(c + U32(key[offset + 8], key[offset + 9], key[offset + 10], key[offset + 11]));
            Mix(ref a, ref b, ref c, chunk: true);
            offset += 12;
            remaining -= 12;
        }

        c = unchecked(c + (uint)key.Length);
        if (remaining >= 11) c = unchecked(c + ((uint)key[offset + 10] << 24));
        if (remaining >= 10) c = unchecked(c + ((uint)key[offset + 9] << 16));
        if (remaining >= 9) c = unchecked(c + ((uint)key[offset + 8] << 8));
        if (remaining >= 8) b = unchecked(b + ((uint)key[offset + 7] << 24));
        if (remaining >= 7) b = unchecked(b + ((uint)key[offset + 6] << 16));
        if (remaining >= 6) b = unchecked(b + ((uint)key[offset + 4] << 8));
        if (remaining >= 5) b = unchecked(b + key[offset + 5]);
        if (remaining >= 4) a = unchecked(a + ((uint)key[offset + 3] << 24));
        if (remaining >= 3) a = unchecked(a + ((uint)key[offset + 2] << 16));
        if (remaining >= 2) a = unchecked(a + ((uint)key[offset + 1] << 8));
        if (remaining >= 1) a = unchecked(a + key[offset]);
        Mix(ref a, ref b, ref c, chunk: false);
        return (a, b, c);
    }

    private static uint U32(byte x0, byte x1, byte x2, byte x3) =>
        (uint)x0 | ((uint)x1 << 8) | ((uint)x2 << 16) | ((uint)x3 << 24);

    private static uint U32(char x0, char x1, char x2, char x3)
        => (uint)x0 | ((uint)x1 << 8) | ((uint)x2 << 16) | ((uint)x3 << 24);

    private static void Mix(ref uint a, ref uint b, ref uint c, bool chunk)
    {
        unchecked
        {
            a -= b; a -= c; a ^= c >> 13;
            b -= c; b -= a; b ^= a << 8;
            c -= a; c -= b; c ^= b >> (chunk ? 19 : 11);
            a -= b; a -= c; a ^= c >> 12;
            b -= c; b -= a; b ^= a << (chunk ? 11 : 17);
            c -= a; c -= b; c ^= b >> 5;
            a -= b; a -= c; a ^= c >> 3;
            b -= c; b -= a; b ^= a << 10;
            c -= a; c -= b; c ^= b >> 15;
        }
    }

    private static uint[] CreateKeySchedule(ReadOnlySpan<byte> key)
    {
        uint c = U32(key[0], key[1], key[2], key[3]);
        uint d = U32(key[4], key[5], key[6], key[7]);
        uint t;
        Permute(ref d, ref c, out t, 4, 0x0F0F0F0Fu);
        HPermute(ref c, out t, -2, 0xCCCC0000u);
        HPermute(ref d, out t, -2, 0xCCCC0000u);
        Permute(ref d, ref c, out t, 1, 0x55555555u);
        Permute(ref c, ref d, out t, 8, 0x00FF00FFu);
        Permute(ref d, ref c, out t, 1, 0x55555555u);
        d = ((d & 0xFFu) << 16) | (d & 0xFF00u) | ((d & 0xFF0000u) >> 16) | ((c & 0xF0000000u) >> 4);
        c &= 0x0FFFFFFFu;
        uint[] schedule = new uint[32];
        for (int i = 0; i < 16; i++)
        {
            if (Shifts2[i] != 0)
            {
                c = (c >> 2) | (c << 26);
                d = (d >> 2) | (d << 26);
            }
            else
            {
                c = (c >> 1) | (c << 27);
                d = (d >> 1) | (d << 27);
            }
            c &= 0x0FFFFFFFu;
            d &= 0x0FFFFFFFu;
            uint s = DesSkb[0][(int)(c & 0x3F)] |
                DesSkb[1][(int)(((c >> 6) & 0x03) | ((c >> 7) & 0x3C))] |
                DesSkb[2][(int)(((c >> 13) & 0x0F) | ((c >> 14) & 0x30))] |
                DesSkb[3][(int)(((c >> 20) & 0x01) | ((c >> 21) & 0x06) | ((c >> 22) & 0x38))];
            uint keyPart = DesSkb[4][(int)(d & 0x3F)] |
                DesSkb[5][(int)(((d >> 7) & 0x03) | ((d >> 8) & 0x3C))] |
                DesSkb[6][(int)((d >> 15) & 0x3F)] |
                DesSkb[7][(int)(((d >> 21) & 0x0F) | ((d >> 22) & 0x30))];
            uint t2 = (keyPart << 16) | (s & 0xFFFFu);
            schedule[2 * i] = (t2 << 2) | (t2 >> 30);
            t2 = (s >> 16) | (keyPart & 0xFFFF0000u);
            schedule[2 * i + 1] = (t2 << 6) | (t2 >> 26);
        }
        return schedule;
    }

    private static void HPermute(ref uint a, out uint t, int n, uint mask)
    {
        int shift = 16 - n;
        t = ((a << shift) ^ a) & mask;
        a ^= t ^ (t >> shift);
    }

    private static void Permute(ref uint a, ref uint b, out uint t, int n, uint mask)
    {
        t = ((a >> n) ^ b) & mask;
        b ^= t;
        a ^= t << n;
    }

    private static uint RoundFunction(uint value, uint key0, uint key1)
    {
        uint u = value ^ key0;
        uint t = RotateRight(value ^ key1, 4);
        return DesSptrans[0][(int)((u >> 2) & 0x3F)] ^ DesSptrans[2][(int)((u >> 10) & 0x3F)] ^
            DesSptrans[4][(int)((u >> 18) & 0x3F)] ^ DesSptrans[6][(int)((u >> 26) & 0x3F)] ^
            DesSptrans[1][(int)((t >> 2) & 0x3F)] ^ DesSptrans[3][(int)((t >> 10) & 0x3F)] ^
            DesSptrans[5][(int)((t >> 18) & 0x3F)] ^ DesSptrans[7][(int)((t >> 26) & 0x3F)];
    }

    private static uint RotateRight(uint value, int count) => (value >> count) | (value << (32 - count));
    private static uint RotateLeft(uint value, int count) => (value << count) | (value >> (32 - count));

    private static void EncryptBlock(Span<byte> block, uint[] keyData, bool initializationVector = false)
        => TransformBlock(block, keyData, decrypt: false, initializationVector);
    private static void DecryptBlock(Span<byte> block, uint[] keyData) => TransformBlock(block, keyData, decrypt: true);

    private static void TransformBlock(Span<byte> block, uint[] keyData, bool decrypt, bool initializationVector = false)
    {
        uint r = BinaryPrimitives.ReadUInt32LittleEndian(block[..4]);
        uint l = BinaryPrimitives.ReadUInt32LittleEndian(block.Slice(4, 4));
        uint t = ((l >> 4) ^ r) & 0x0F0F0F0Fu; r ^= t; l ^= t << 4;
        t = ((r >> 16) ^ l) & 0x0000FFFFu; l ^= t; r ^= t << 16;
        t = ((l >> 2) ^ r) & (initializationVector ? 0x33333333u : 0x33333331u); r ^= t; l ^= t << 2;
        t = ((r >> 8) ^ l) & 0x00FF00FFu; l ^= t; r ^= t << 8;
        t = ((l >> 1) ^ r) & 0x55555555u; r ^= t; l ^= t << 1;
        r = RotateLeft(r, 3); l = RotateLeft(l, 3);

        for (int round = 0; round < 16; round++)
        {
            int keyOffset = (decrypt ? 15 - round : round) * 2;
            if ((round & 1) == 0)
                l ^= RoundFunction(r, keyData[keyOffset], keyData[keyOffset + 1]);
            else
                r ^= RoundFunction(l, keyData[keyOffset], keyData[keyOffset + 1]);
        }

        r = RotateRight(r, 3); l = RotateRight(l, 3);
        t = ((r >> 1) ^ l) & 0x55555555u; l ^= t; r ^= t << 1;
        t = ((l >> 8) ^ r) & 0x00FF00FFu; r ^= t; l ^= t << 8;
        t = ((r >> 2) ^ l) & (initializationVector ? 0x33333333u : 0x33333331u); l ^= t; r ^= t << 2;
        t = ((l >> 16) ^ r) & 0x0000FFFFu; r ^= t; l ^= t << 16;
        t = ((r >> 4) ^ l) & 0x0F0F0F0Fu; l ^= t; r ^= t << 4;
        BinaryPrimitives.WriteUInt32LittleEndian(block[..4], l);
        BinaryPrimitives.WriteUInt32LittleEndian(block.Slice(4, 4), r);
    }
}
