using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace GameOfGeeM2.CSharp.MircroServer.Vendor.Crypto;

/// <summary>
/// Port of the repository's DesUtils.EncryptDes_New / DecryptDes_New routines.
/// The legacy format uses a 20-byte chaining unit, DES on only the first 8
/// bytes of each unit, and XOR chaining across all 20 bytes. The unusual
/// permutation mask in the original routine is retained for compatibility.
/// The original 8-byte key pointer starts at the Delphi KeyB local, so this
/// port makes that compiler-layout-sensitive key region deterministic.
/// </summary>
public static class DesUtils
{
    private const int ChainingUnitSize = 20;
    private const int DesBlockSize = 8;

    private static readonly uint[,] DesKeySelection =
    {
        { 0x00000000u, 0x00000010u, 0x20000000u, 0x20000010u, 0x00010000u, 0x00010010u, 0x20010000u, 0x20010010u, 0x00000800u, 0x00000810u, 0x20000800u, 0x20000810u, 0x00010800u, 0x00010810u, 0x20010800u, 0x20010810u, 0x00000020u, 0x00000030u, 0x20000020u, 0x20000030u, 0x00010020u, 0x00010030u, 0x20010020u, 0x20010030u, 0x00000820u, 0x00000830u, 0x20000820u, 0x20000830u, 0x00010820u, 0x00010830u, 0x20010820u, 0x20010830u, 0x00080000u, 0x00080010u, 0x20080000u, 0x20080010u, 0x00090000u, 0x00090010u, 0x20090000u, 0x20090010u, 0x00080800u, 0x00080810u, 0x20080800u, 0x20080810u, 0x00090800u, 0x00090810u, 0x20090800u, 0x20090810u, 0x00080020u, 0x00080030u, 0x20080020u, 0x20080030u, 0x00090020u, 0x00090030u, 0x20090020u, 0x20090030u, 0x00080820u, 0x00080830u, 0x20080820u, 0x20080830u, 0x00090820u, 0x00090830u, 0x20090820u, 0x20090830u },
        { 0x00000000u, 0x02000000u, 0x00002000u, 0x02002000u, 0x00200000u, 0x02200000u, 0x00202000u, 0x02202000u, 0x00000004u, 0x02000004u, 0x00002004u, 0x02002004u, 0x00200004u, 0x02200004u, 0x00202004u, 0x02202004u, 0x00000400u, 0x02000400u, 0x00002400u, 0x02002400u, 0x00200400u, 0x02200400u, 0x00202400u, 0x02202400u, 0x00000404u, 0x02000404u, 0x00002404u, 0x02002404u, 0x00200404u, 0x02200404u, 0x00202404u, 0x02202404u, 0x10000000u, 0x12000000u, 0x10002000u, 0x12002000u, 0x10200000u, 0x12200000u, 0x10202000u, 0x12202000u, 0x10000004u, 0x12000004u, 0x10002004u, 0x12002004u, 0x10200004u, 0x12200004u, 0x10202004u, 0x12202004u, 0x10000400u, 0x12000400u, 0x10002400u, 0x12002400u, 0x10200400u, 0x12200400u, 0x10202400u, 0x12202400u, 0x10000404u, 0x12000404u, 0x10002404u, 0x12002404u, 0x10200404u, 0x12200404u, 0x10202404u, 0x12202404u },
        { 0x00000000u, 0x00000001u, 0x00040000u, 0x00040001u, 0x01000000u, 0x01000001u, 0x01040000u, 0x01040001u, 0x00000002u, 0x00000003u, 0x00040002u, 0x00040003u, 0x01000002u, 0x01000003u, 0x01040002u, 0x01040003u, 0x00000200u, 0x00000201u, 0x00040200u, 0x00040201u, 0x01000200u, 0x01000201u, 0x01040200u, 0x01040201u, 0x00000202u, 0x00000203u, 0x00040202u, 0x00040203u, 0x01000202u, 0x01000203u, 0x01040202u, 0x01040203u, 0x08000000u, 0x08000001u, 0x08040000u, 0x08040001u, 0x09000000u, 0x09000001u, 0x09040000u, 0x09040001u, 0x08000002u, 0x08000003u, 0x08040002u, 0x08040003u, 0x09000002u, 0x09000003u, 0x09040002u, 0x09040003u, 0x08000200u, 0x08000201u, 0x08040200u, 0x08040201u, 0x09000200u, 0x09000201u, 0x09040200u, 0x09040201u, 0x08000202u, 0x08000203u, 0x08040202u, 0x08040203u, 0x09000202u, 0x09000203u, 0x09040202u, 0x09040203u },
        { 0x00000000u, 0x00100000u, 0x00000100u, 0x00100100u, 0x00000008u, 0x00100008u, 0x00000108u, 0x00100108u, 0x00001000u, 0x00101000u, 0x00001100u, 0x00101100u, 0x00001008u, 0x00101008u, 0x00001108u, 0x00101108u, 0x04000000u, 0x04100000u, 0x04000100u, 0x04100100u, 0x04000008u, 0x04100008u, 0x04000108u, 0x04100108u, 0x04001000u, 0x04101000u, 0x04001100u, 0x04101100u, 0x04001008u, 0x04101008u, 0x04001108u, 0x04101108u, 0x00020000u, 0x00120000u, 0x00020100u, 0x00120100u, 0x00020008u, 0x00120008u, 0x00020108u, 0x00120108u, 0x00021000u, 0x00121000u, 0x00021100u, 0x00121100u, 0x00021008u, 0x00121008u, 0x00021108u, 0x00121108u, 0x04020000u, 0x04120000u, 0x04020100u, 0x04120100u, 0x04020008u, 0x04120008u, 0x04020108u, 0x04120108u, 0x04021000u, 0x04121000u, 0x04021100u, 0x04121100u, 0x04021008u, 0x04121008u, 0x04021108u, 0x04121108u },
        { 0x00000000u, 0x10000000u, 0x00010000u, 0x10010000u, 0x00000004u, 0x10000004u, 0x00010004u, 0x10010004u, 0x20000000u, 0x30000000u, 0x20010000u, 0x30010000u, 0x20000004u, 0x30000004u, 0x20010004u, 0x30010004u, 0x00100000u, 0x10100000u, 0x00110000u, 0x10110000u, 0x00100004u, 0x10100004u, 0x00110004u, 0x10110004u, 0x20100000u, 0x30100000u, 0x20110000u, 0x30110000u, 0x20100004u, 0x30100004u, 0x20110004u, 0x30110004u, 0x00001000u, 0x10001000u, 0x00011000u, 0x10011000u, 0x00001004u, 0x10001004u, 0x00011004u, 0x10011004u, 0x20001000u, 0x30001000u, 0x20011000u, 0x30011000u, 0x20001004u, 0x30001004u, 0x20011004u, 0x30011004u, 0x00101000u, 0x10101000u, 0x00111000u, 0x10111000u, 0x00101004u, 0x10101004u, 0x00111004u, 0x10111004u, 0x20101000u, 0x30101000u, 0x20111000u, 0x30111000u, 0x20101004u, 0x30101004u, 0x20111004u, 0x30111004u },
        { 0x00000000u, 0x08000000u, 0x00000008u, 0x08000008u, 0x00000400u, 0x08000400u, 0x00000408u, 0x08000408u, 0x00020000u, 0x08020000u, 0x00020008u, 0x08020008u, 0x00020400u, 0x08020400u, 0x00020408u, 0x08020408u, 0x00000001u, 0x08000001u, 0x00000009u, 0x08000009u, 0x00000401u, 0x08000401u, 0x00000409u, 0x08000409u, 0x00020001u, 0x08020001u, 0x00020009u, 0x08020009u, 0x00020401u, 0x08020401u, 0x00020409u, 0x08020409u, 0x02000000u, 0x0A000000u, 0x02000008u, 0x0A000008u, 0x02000400u, 0x0A000400u, 0x02000408u, 0x0A000408u, 0x02020000u, 0x0A020000u, 0x02020008u, 0x0A020008u, 0x02020400u, 0x0A020400u, 0x02020408u, 0x0A020408u, 0x02000001u, 0x0A000001u, 0x02000009u, 0x0A000009u, 0x02000401u, 0x0A000401u, 0x02000409u, 0x0A000409u, 0x02020001u, 0x0A020001u, 0x02020009u, 0x0A020009u, 0x02020401u, 0x0A020401u, 0x02020409u, 0x0A020409u },
        { 0x00000000u, 0x00000100u, 0x00080000u, 0x00080100u, 0x01000000u, 0x01000100u, 0x01080000u, 0x01080100u, 0x00000010u, 0x00000110u, 0x00080010u, 0x00080110u, 0x01000010u, 0x01000110u, 0x01080010u, 0x01080110u, 0x00200000u, 0x00200100u, 0x00280000u, 0x00280100u, 0x01200000u, 0x01200100u, 0x01280000u, 0x01280100u, 0x00200010u, 0x00200110u, 0x00280010u, 0x00280110u, 0x01200010u, 0x01200110u, 0x01280010u, 0x01280110u, 0x00000200u, 0x00000300u, 0x00080200u, 0x00080300u, 0x01000200u, 0x01000300u, 0x01080200u, 0x01080300u, 0x00000210u, 0x00000310u, 0x00080210u, 0x00080310u, 0x01000210u, 0x01000310u, 0x01080210u, 0x01080310u, 0x00200200u, 0x00200300u, 0x00280200u, 0x00280300u, 0x01200200u, 0x01200300u, 0x01280200u, 0x01280300u, 0x00200210u, 0x00200310u, 0x00280210u, 0x00280310u, 0x01200210u, 0x01200310u, 0x01280210u, 0x01280310u },
        { 0x00000000u, 0x04000000u, 0x00040000u, 0x04040000u, 0x00000002u, 0x04000002u, 0x00040002u, 0x04040002u, 0x00002000u, 0x04002000u, 0x00042000u, 0x04042000u, 0x00002002u, 0x04002002u, 0x00042002u, 0x04042002u, 0x00000020u, 0x04000020u, 0x00040020u, 0x04040020u, 0x00000022u, 0x04000022u, 0x00040022u, 0x04040022u, 0x00002020u, 0x04002020u, 0x00042020u, 0x04042020u, 0x00002022u, 0x04002022u, 0x00042022u, 0x04042022u, 0x00000800u, 0x04000800u, 0x00040800u, 0x04040800u, 0x00000802u, 0x04000802u, 0x00040802u, 0x04040802u, 0x00002800u, 0x04002800u, 0x00042800u, 0x04042800u, 0x00002802u, 0x04002802u, 0x00042802u, 0x04042802u, 0x00000820u, 0x04000820u, 0x00040820u, 0x04040820u, 0x00000822u, 0x04000822u, 0x00040822u, 0x04040822u, 0x00002820u, 0x04002820u, 0x00042820u, 0x04042820u, 0x00002822u, 0x04002822u, 0x00042822u, 0x04042822u }
    };

    private static readonly uint[,] DesSBoxTransform =
    {
        { 0x02080800u, 0x00080000u, 0x02000002u, 0x02080802u, 0x02000000u, 0x00080802u, 0x00080002u, 0x02000002u, 0x00080802u, 0x02080800u, 0x02080000u, 0x00000802u, 0x02000802u, 0x02000000u, 0x00000000u, 0x00080002u, 0x00080000u, 0x00000002u, 0x02000800u, 0x00080800u, 0x02080802u, 0x02080000u, 0x00000802u, 0x02000800u, 0x00000002u, 0x00000800u, 0x00080800u, 0x02080002u, 0x00000800u, 0x02000802u, 0x02080002u, 0x00000000u, 0x00000000u, 0x02080802u, 0x02000800u, 0x00080002u, 0x02080800u, 0x00080000u, 0x00000802u, 0x02000800u, 0x02080002u, 0x00000800u, 0x00080800u, 0x02000002u, 0x00080802u, 0x00000002u, 0x02000002u, 0x02080000u, 0x02080802u, 0x00080800u, 0x02080000u, 0x02000802u, 0x02000000u, 0x00000802u, 0x00080002u, 0x00000000u, 0x00080000u, 0x02000000u, 0x02000802u, 0x02080800u, 0x00000002u, 0x02080002u, 0x00000800u, 0x00080802u },
        { 0x40108010u, 0x00000000u, 0x00108000u, 0x40100000u, 0x40000010u, 0x00008010u, 0x40008000u, 0x00108000u, 0x00008000u, 0x40100010u, 0x00000010u, 0x40008000u, 0x00100010u, 0x40108000u, 0x40100000u, 0x00000010u, 0x00100000u, 0x40008010u, 0x40100010u, 0x00008000u, 0x00108010u, 0x40000000u, 0x00000000u, 0x00100010u, 0x40008010u, 0x00108010u, 0x40108000u, 0x40000010u, 0x40000000u, 0x00100000u, 0x00008010u, 0x40108010u, 0x00100010u, 0x40108000u, 0x40008000u, 0x00108010u, 0x40108010u, 0x00100010u, 0x40000010u, 0x00000000u, 0x40000000u, 0x00008010u, 0x00100000u, 0x40100010u, 0x00008000u, 0x40000000u, 0x00108010u, 0x40008010u, 0x40108000u, 0x00008000u, 0x00000000u, 0x40000010u, 0x00000010u, 0x40108010u, 0x00108000u, 0x40100000u, 0x40100010u, 0x00100000u, 0x00008010u, 0x40008000u, 0x40008010u, 0x00000010u, 0x40100000u, 0x00108000u },
        { 0x04000001u, 0x04040100u, 0x00000100u, 0x04000101u, 0x00040001u, 0x04000000u, 0x04000101u, 0x00040100u, 0x04000100u, 0x00040000u, 0x04040000u, 0x00000001u, 0x04040101u, 0x00000101u, 0x00000001u, 0x04040001u, 0x00000000u, 0x00040001u, 0x04040100u, 0x00000100u, 0x00000101u, 0x04040101u, 0x00040000u, 0x04000001u, 0x04040001u, 0x04000100u, 0x00040101u, 0x04040000u, 0x00040100u, 0x00000000u, 0x04000000u, 0x00040101u, 0x04040100u, 0x00000100u, 0x00000001u, 0x00040000u, 0x00000101u, 0x00040001u, 0x04040000u, 0x04000101u, 0x00000000u, 0x04040100u, 0x00040100u, 0x04040001u, 0x00040001u, 0x04000000u, 0x04040101u, 0x00000001u, 0x00040101u, 0x04000001u, 0x04000000u, 0x04040101u, 0x00040000u, 0x04000100u, 0x04000101u, 0x00040100u, 0x04000100u, 0x00000000u, 0x04040001u, 0x00000101u, 0x04000001u, 0x00040101u, 0x00000100u, 0x04040000u },
        { 0x00401008u, 0x10001000u, 0x00000008u, 0x10401008u, 0x00000000u, 0x10400000u, 0x10001008u, 0x00400008u, 0x10401000u, 0x10000008u, 0x10000000u, 0x00001008u, 0x10000008u, 0x00401008u, 0x00400000u, 0x10000000u, 0x10400008u, 0x00401000u, 0x00001000u, 0x00000008u, 0x00401000u, 0x10001008u, 0x10400000u, 0x00001000u, 0x00001008u, 0x00000000u, 0x00400008u, 0x10401000u, 0x10001000u, 0x10400008u, 0x10401008u, 0x00400000u, 0x10400008u, 0x00001008u, 0x00400000u, 0x10000008u, 0x00401000u, 0x10001000u, 0x00000008u, 0x10400000u, 0x10001008u, 0x00000000u, 0x00001000u, 0x00400008u, 0x00000000u, 0x10400008u, 0x10401000u, 0x00001000u, 0x10000000u, 0x10401008u, 0x00401008u, 0x00400000u, 0x10401008u, 0x00000008u, 0x10001000u, 0x00401008u, 0x00400008u, 0x00401000u, 0x10400000u, 0x10001008u, 0x00001008u, 0x10000000u, 0x10000008u, 0x10401000u },
        { 0x08000000u, 0x00010000u, 0x00000400u, 0x08010420u, 0x08010020u, 0x08000400u, 0x00010420u, 0x08010000u, 0x00010000u, 0x00000020u, 0x08000020u, 0x00010400u, 0x08000420u, 0x08010020u, 0x08010400u, 0x00000000u, 0x00010400u, 0x08000000u, 0x00010020u, 0x00000420u, 0x08000400u, 0x00010420u, 0x00000000u, 0x08000020u, 0x00000020u, 0x08000420u, 0x08010420u, 0x00010020u, 0x08010000u, 0x00000400u, 0x00000420u, 0x08010400u, 0x08010400u, 0x08000420u, 0x00010020u, 0x08010000u, 0x00010000u, 0x00000020u, 0x08000020u, 0x08000400u, 0x08000000u, 0x00010400u, 0x08010420u, 0x00000000u, 0x00010420u, 0x08000000u, 0x00000400u, 0x00010020u, 0x08000420u, 0x00000400u, 0x00000000u, 0x08010420u, 0x08010020u, 0x08010400u, 0x00000420u, 0x00010000u, 0x00010400u, 0x08010020u, 0x08000400u, 0x00000420u, 0x00000020u, 0x00010420u, 0x08010000u, 0x08000020u },
        { 0x80000040u, 0x00200040u, 0x00000000u, 0x80202000u, 0x00200040u, 0x00002000u, 0x80002040u, 0x00200000u, 0x00002040u, 0x80202040u, 0x00202000u, 0x80000000u, 0x80002000u, 0x80000040u, 0x80200000u, 0x00202040u, 0x00200000u, 0x80002040u, 0x80200040u, 0x00000000u, 0x00002000u, 0x00000040u, 0x80202000u, 0x80200040u, 0x80202040u, 0x80200000u, 0x80000000u, 0x00002040u, 0x00000040u, 0x00202000u, 0x00202040u, 0x80002000u, 0x00002040u, 0x80000000u, 0x80002000u, 0x00202040u, 0x80202000u, 0x00200040u, 0x00000000u, 0x80002000u, 0x80000000u, 0x00002000u, 0x80200040u, 0x00200000u, 0x00200040u, 0x80202040u, 0x00202000u, 0x00000040u, 0x80202040u, 0x00202000u, 0x00200000u, 0x80002040u, 0x80000040u, 0x80200000u, 0x00202040u, 0x00000000u, 0x00002000u, 0x80000040u, 0x80002040u, 0x80202000u, 0x80200000u, 0x00002040u, 0x00000040u, 0x80200040u },
        { 0x00004000u, 0x00000200u, 0x01000200u, 0x01000004u, 0x01004204u, 0x00004004u, 0x00004200u, 0x00000000u, 0x01000000u, 0x01000204u, 0x00000204u, 0x01004000u, 0x00000004u, 0x01004200u, 0x01004000u, 0x00000204u, 0x01000204u, 0x00004000u, 0x00004004u, 0x01004204u, 0x00000000u, 0x01000200u, 0x01000004u, 0x00004200u, 0x01004004u, 0x00004204u, 0x01004200u, 0x00000004u, 0x00004204u, 0x01004004u, 0x00000200u, 0x01000000u, 0x00004204u, 0x01004000u, 0x01004004u, 0x00000204u, 0x00004000u, 0x00000200u, 0x01000000u, 0x01004004u, 0x01000204u, 0x00004204u, 0x00004200u, 0x00000000u, 0x00000200u, 0x01000004u, 0x00000004u, 0x01000200u, 0x00000000u, 0x01000204u, 0x01000200u, 0x00004200u, 0x00000204u, 0x00004000u, 0x01004204u, 0x01000000u, 0x01004200u, 0x00000004u, 0x00004004u, 0x01004204u, 0x01000004u, 0x01004200u, 0x01004000u, 0x00004004u },
        { 0x20800080u, 0x20820000u, 0x00020080u, 0x00000000u, 0x20020000u, 0x00800080u, 0x20800000u, 0x20820080u, 0x00000080u, 0x20000000u, 0x00820000u, 0x00020080u, 0x00820080u, 0x20020080u, 0x20000080u, 0x20800000u, 0x00020000u, 0x00820080u, 0x00800080u, 0x20020000u, 0x20820080u, 0x20000080u, 0x00000000u, 0x00820000u, 0x20000000u, 0x00800000u, 0x20020080u, 0x20800080u, 0x00800000u, 0x00020000u, 0x20820000u, 0x00000080u, 0x00800000u, 0x00020000u, 0x20000080u, 0x20820080u, 0x00020080u, 0x20000000u, 0x00000000u, 0x00820000u, 0x20800080u, 0x20020080u, 0x20020000u, 0x00800080u, 0x20820000u, 0x00000080u, 0x00800080u, 0x20020000u, 0x20820080u, 0x00800000u, 0x20800000u, 0x20000080u, 0x00820000u, 0x00020080u, 0x20020080u, 0x20800000u, 0x00000080u, 0x20820000u, 0x00820080u, 0x00000000u, 0x20000000u, 0x20800080u, 0x00020000u, 0x00820080u }
    };


    /// <summary>Encrypts <paramref name="size"/> bytes using the legacy format.</summary>
    public static void EncryptDesNew(ReadOnlySpan<byte> input, Span<byte> output, int size, string key)
        => EncryptDesNew(input, output, size, GetLegacyAnsiBytes(key));

    /// <summary>Encrypts <paramref name="size"/> bytes using the exact key bytes.</summary>
    public static void EncryptDesNew(ReadOnlySpan<byte> input, Span<byte> output, int size, ReadOnlySpan<byte> key)
        => Transform(input, output, size, key, decrypt: false);

    /// <summary>Decrypts <paramref name="size"/> bytes using the legacy format.</summary>
    public static void DecryptDesNew(ReadOnlySpan<byte> input, Span<byte> output, int size, string key)
        => DecryptDesNew(input, output, size, GetLegacyAnsiBytes(key));

    /// <summary>Decrypts <paramref name="size"/> bytes using the exact key bytes.</summary>
    public static void DecryptDesNew(ReadOnlySpan<byte> input, Span<byte> output, int size, ReadOnlySpan<byte> key)
        => Transform(input, output, size, key, decrypt: true);

    private static void Transform(ReadOnlySpan<byte> input, Span<byte> output, int size, ReadOnlySpan<byte> key, bool decrypt)
    {
        if (size < 0)
            throw new ArgumentOutOfRangeException(nameof(size));
        if (input.Length < size)
            throw new ArgumentException("The input is shorter than size.", nameof(input));
        if (output.Length < size)
            throw new ArgumentException("The output is shorter than size.", nameof(output));
        if (size == 0)
            return;

        // The Delphi routines allow the input/output parameters to alias. A
        // snapshot also preserves their block-at-a-time behavior for overlap.
        byte[] source = input[..size].ToArray();
        byte[] desKey = DeriveDesKey(key);
        Span<byte> chain = stackalloc byte[ChainingUnitSize];
        Span<byte> cipherBlock = stackalloc byte[ChainingUnitSize];
        chain.Fill(0x8f);
        TransformDesBlock(chain[..DesBlockSize], desKey, decrypt: false, initialChain: true);

        int fullUnits = size / ChainingUnitSize;
        int tailLength = size % ChainingUnitSize;
        for (int unit = 0; unit < fullUnits; unit++)
        {
            int offset = unit * ChainingUnitSize;
            if (decrypt)
            {
                source.AsSpan(offset, ChainingUnitSize).CopyTo(output[offset..]);
                source.AsSpan(offset, ChainingUnitSize).CopyTo(cipherBlock);
                TransformDesBlock(output.Slice(offset, DesBlockSize), desKey, decrypt: true);
                Xor(output.Slice(offset, ChainingUnitSize), chain);
                cipherBlock.CopyTo(chain);
            }
            else
            {
                source.AsSpan(offset, ChainingUnitSize).CopyTo(output[offset..]);
                Xor(output.Slice(offset, ChainingUnitSize), chain);
                TransformDesBlock(output.Slice(offset, DesBlockSize), desKey, decrypt: false);
                output.Slice(offset, ChainingUnitSize).CopyTo(chain);
            }
        }

        if (tailLength != 0)
        {
            // The source encrypts Chain in place, then XORs the remaining
            // input bytes with that transformed chain. This is its historical
            // partial-unit behavior; no padding is added.
            TransformDesBlock(chain[..DesBlockSize], desKey, decrypt: false);
            int offset = fullUnits * ChainingUnitSize;
            for (int i = 0; i < tailLength; i++)
                output[offset + i] = (byte)(source[offset + i] ^ chain[i]);
        }

        CryptographicOperations.ZeroMemory(desKey);
        CryptographicOperations.ZeroMemory(chain);
    }

    private static void TransformDesBlock(Span<byte> block, byte[] key, bool decrypt, bool initialChain = false)
    {
        Span<uint> schedule = stackalloc uint[32];
        CreateSchedule(key, schedule);
        TransformBlock(block, schedule, decrypt, initialChain);
        CryptographicOperations.ZeroMemory(MemoryMarshal.AsBytes(schedule));
    }

    private static void CreateSchedule(ReadOnlySpan<byte> key, Span<uint> keyData)
    {
        uint c = BinaryPrimitives.ReadUInt32LittleEndian(key[..4]);
        uint d = BinaryPrimitives.ReadUInt32LittleEndian(key[4..8]);
        uint t;
        Permute(ref d, ref c, out t, 4, 0x0F0F0F0Fu);
        // In Delphi, the caller passes DWord(-2); (16 - n) therefore wraps
        // to 18 in 32-bit arithmetic.
        HalfPermute(ref c, out t, 18, 0xCCCC0000u);
        HalfPermute(ref d, out t, 18, 0xCCCC0000u);
        Permute(ref d, ref c, out t, 1, 0x55555555u);
        Permute(ref c, ref d, out t, 8, 0x00FF00FFu);
        Permute(ref d, ref c, out t, 1, 0x55555555u);
        d = ((d & 0xFFu) << 16) | (d & 0xFF00u) | ((d & 0xFF0000u) >> 16) | ((c & 0xF0000000u) >> 4);
        c &= 0x0FFFFFFFu;

        ReadOnlySpan<byte> shifts = [0, 0, 1, 1, 1, 1, 1, 1, 0, 1, 1, 1, 1, 1, 1, 0];
        for (int i = 0; i < 16; i++)
        {
            int shift = shifts[i] != 0 ? 2 : 1;
            c = ((c >> shift) | (c << (28 - shift))) & 0x0FFFFFFFu;
            d = ((d >> shift) | (d << (28 - shift))) & 0x0FFFFFFFu;

            uint s = DesKeySelection[0, c & 0x3Fu]
                | DesKeySelection[1, ((c >> 6) & 0x03u) | ((c >> 7) & 0x3Cu)]
                | DesKeySelection[2, ((c >> 13) & 0x0Fu) | ((c >> 14) & 0x30u)]
                | DesKeySelection[3, ((c >> 20) & 0x01u) | ((c >> 21) & 0x06u) | ((c >> 22) & 0x38u)];
            t = DesKeySelection[4, d & 0x3Fu]
                | DesKeySelection[5, ((d >> 7) & 0x03u) | ((d >> 8) & 0x3Cu)]
                | DesKeySelection[6, (d >> 15) & 0x3Fu]
                | DesKeySelection[7, ((d >> 21) & 0x0Fu) | ((d >> 22) & 0x30u)];

            uint t2 = (t << 16) | (s & 0xFFFFu);
            keyData[2 * i] = (t2 << 2) | (t2 >> 30);
            t2 = (s >> 16) | (t & 0xFFFF0000u);
            keyData[2 * i + 1] = (t2 << 6) | (t2 >> 26);
        }
    }

    private static void TransformBlock(Span<byte> block, ReadOnlySpan<uint> keyData, bool decrypt, bool initialChain)
    {
        uint outerPermutationMask = initialChain ? 0x33333333u : 0x33333331u;
        uint r = BinaryPrimitives.ReadUInt32LittleEndian(block[..4]);
        uint l = BinaryPrimitives.ReadUInt32LittleEndian(block[4..8]);
        uint t;
        t = ((l >> 4) ^ r) & 0x0F0F0F0Fu; r ^= t; l ^= t << 4;
        t = ((r >> 16) ^ l) & 0x0000FFFFu; l ^= t; r ^= t << 16;
        t = ((l >> 2) ^ r) & outerPermutationMask; r ^= t; l ^= t << 2;
        t = ((r >> 8) ^ l) & 0x00FF00FFu; l ^= t; r ^= t << 8;
        t = ((l >> 1) ^ r) & 0x55555555u; r ^= t; l ^= t << 1;
        r = (r >> 29) | (r << 3);
        l = (l >> 29) | (l << 3);

        if (!decrypt)
        {
            for (int i = 0; i < 32; i += 8)
            {
                Round(ref l, r, keyData[i], keyData[i + 1]);
                Round(ref r, l, keyData[i + 2], keyData[i + 3]);
                Round(ref l, r, keyData[i + 4], keyData[i + 5]);
                Round(ref r, l, keyData[i + 6], keyData[i + 7]);
            }
        }
        else
        {
            for (int j = 30; j > 0; j -= 8)
            {
                Round(ref l, r, keyData[j], keyData[j + 1]);
                Round(ref r, l, keyData[j - 2], keyData[j - 1]);
                Round(ref l, r, keyData[j - 4], keyData[j - 3]);
                Round(ref r, l, keyData[j - 6], keyData[j - 5]);
            }
        }

        r = (r >> 3) | (r << 29);
        l = (l >> 3) | (l << 29);
        t = ((r >> 1) ^ l) & 0x55555555u; l ^= t; r ^= t << 1;
        t = ((l >> 8) ^ r) & 0x00FF00FFu; r ^= t; l ^= t << 8;
        t = ((r >> 2) ^ l) & outerPermutationMask; l ^= t; r ^= t << 2;
        t = ((l >> 16) ^ r) & 0x0000FFFFu; r ^= t; l ^= t << 16;
        t = ((r >> 4) ^ l) & 0x0F0F0F0Fu; l ^= t; r ^= t << 4;
        BinaryPrimitives.WriteUInt32LittleEndian(block[..4], l);
        BinaryPrimitives.WriteUInt32LittleEndian(block[4..8], r);
    }

    private static void Round(ref uint target, uint source, uint keyEven, uint keyOdd)
    {
        uint u = source ^ keyEven;
        uint t = source ^ keyOdd;
        t = (t >> 4) | (t << 28);
        target ^= DesSBoxTransform[0, (int)((u >> 2) & 0x3Fu)]
            ^ DesSBoxTransform[2, (int)((u >> 10) & 0x3Fu)]
            ^ DesSBoxTransform[4, (int)((u >> 18) & 0x3Fu)]
            ^ DesSBoxTransform[6, (int)((u >> 26) & 0x3Fu)]
            ^ DesSBoxTransform[1, (int)((t >> 2) & 0x3Fu)]
            ^ DesSBoxTransform[3, (int)((t >> 10) & 0x3Fu)]
            ^ DesSBoxTransform[5, (int)((t >> 18) & 0x3Fu)]
            ^ DesSBoxTransform[7, (int)((t >> 26) & 0x3Fu)];
    }

    private static void Permute(ref uint a, ref uint b, out uint t, int n, uint mask)
    {
        t = ((a >> n) ^ b) & mask;
        b ^= t;
        a ^= t << n;
    }

    private static void HalfPermute(ref uint a, out uint t, int n, uint mask)
    {
        // Call-site supplies the already-wrapped 32-bit shift count (18 for
        // Delphi's unsigned expression 16 - DWord(-2)).
        t = ((a << n) ^ a) & mask;
        a ^= t ^ (t >> n);
    }

    private static void Xor(Span<byte> destination, ReadOnlySpan<byte> source)
    {
        for (int i = 0; i < destination.Length; i++)
            destination[i] ^= source[i];
    }

    private static byte[] GetLegacyAnsiBytes(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        // Delphi's `string` here is an AnsiString. Preserve every byte value
        // for Latin-1-compatible keys; callers using a different Windows code
        // page can use the ReadOnlySpan<byte> overload with those encoded bytes.
        foreach (char character in key)
        {
            if (character > byte.MaxValue)
                throw new ArgumentException("Pass the key as encoded bytes when it is outside the Latin-1 range.", nameof(key));
        }

        return Encoding.Latin1.GetBytes(key);
    }

    private static byte[] DeriveDesKey(ReadOnlySpan<byte> key)
    {
        uint keyA = 0;
        uint keyB = 0;
        if (!key.IsEmpty)
        {
            keyA = Crc32(key, 0xDBC66688u);
            keyB = JenkinsMix(key);
            keyA ^= keyB;
        }

        // The source fills Key64 as KeyA||KeyB, but passes @KeyB (rather than
        // @Key64) to DoInit. Reproduce the likely Windows Delphi local layout
        // deterministically as KeyB||KeyA; verify against the original binary
        // if supporting a different Delphi compiler/target.
        byte[] result = new byte[DesBlockSize];
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(0, 4), keyB);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4, 4), keyA);
        return result;
    }

    private static uint Crc32(ReadOnlySpan<byte> data, uint initial)
    {
        uint value = initial ^ uint.MaxValue;
        foreach (byte b in data)
        {
            value ^= b;
            for (int bit = 0; bit < 8; bit++)
                value = (value >> 1) ^ ((value & 1) != 0 ? 0xEDB88320u : 0u);
        }
        return value ^ uint.MaxValue;
    }

    private static uint JenkinsMix(ReadOnlySpan<byte> key)
    {
        unchecked
        {
            uint a = 0xAD2832E3u;
            uint b = 0x50FF46DEu;
            uint c = 0xF07BB613u;
            int position = 0;
            int remaining = key.Length;

            while (remaining >= 12)
            {
                a += (uint)(key[position] | (key[position + 1] << 8) |
                            (key[position + 2] << 16) | (key[position + 3] << 24));
                // Keep the legacy source's nonstandard byte order exactly.
                b += (uint)(key[position + 5] | (key[position + 4] << 8) |
                            (key[position + 6] << 16) | (key[position + 7] << 24));
                c += (uint)(key[position + 8] | (key[position + 9] << 8) |
                            (key[position + 10] << 16) | (key[position + 11] << 24));
                Mix(ref a, ref b, ref c, final: false);
                position += 12;
                remaining -= 12;
            }

            c += (uint)key.Length;
            if (remaining >= 11) c += (uint)key[position + 10] << 24;
            if (remaining >= 10) c += (uint)key[position + 9] << 16;
            if (remaining >= 9) c += (uint)key[position + 8] << 8;

            if (remaining >= 8) b += (uint)key[position + 7] << 24;
            if (remaining >= 7) b += (uint)key[position + 6] << 16;
            if (remaining >= 6) b += (uint)key[position + 4] << 8;
            if (remaining >= 5) b += key[position + 5];

            if (remaining >= 4) a += (uint)key[position + 3] << 24;
            if (remaining >= 3) a += (uint)key[position + 2] << 16;
            if (remaining >= 2) a += (uint)key[position + 1] << 8;
            if (remaining >= 1) a += key[position];

            Mix(ref a, ref b, ref c, final: true);
            return c;
        }
    }

    private static void Mix(ref uint a, ref uint b, ref uint c, bool final)
    {
        unchecked
        {
            a -= b; a -= c; a ^= c >> 13;
            b -= c; b -= a; b ^= a << 8;
            c -= a; c -= b; c ^= b >> (final ? 11 : 19);
            a -= b; a -= c; a ^= c >> 12;
            b -= c; b -= a; b ^= a << (final ? 17 : 11);
            c -= a; c -= b; c ^= b >> 5;
            a -= b; a -= c; a ^= c >> 3;
            b -= c; b -= a; b ^= a << 10;
            c -= a; c -= b; c ^= b >> 15;
        }
    }
}

