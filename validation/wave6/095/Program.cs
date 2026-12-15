using GameOfGeeM2.CSharp.M2Engine;

var parser = new MonsterIniDocument();
parser.WriteString("parser", "lowerHex", "0x10");
parser.WriteString("parser", "upperHex", "0Xf");
parser.WriteString("parser", "highBitHex", "0xFFFFFFFF");
parser.WriteString("parser", "trueHex", "0x1");
parser.WriteString("parser", "falseHex", "0X0");
parser.WriteString("parser", "textTrue", "True");
parser.WriteString("parser", "textFalse", "false");
parser.WriteString("parser", "invalid", "not-a-number");
if (parser.ReadInt32("parser", "lowerHex") != 16 || parser.ReadInt32("parser", "upperHex") != 15 ||
    parser.ReadInt32("parser", "highBitHex") != -1)
    throw new InvalidOperationException("Delphi-style 0x/0X integer values must be parsed as hexadecimal");
if (!parser.ReadBoolean("parser", "trueHex") || parser.ReadBoolean("parser", "falseHex"))
    throw new InvalidOperationException("hexadecimal numeric values must drive boolean reads");
if (parser.ReadBoolean("parser", "textTrue") || !parser.ReadBoolean("parser", "textFalse", fallback: true))
    throw new InvalidOperationException("boolean reads must use integer parsing and preserve the fallback for text values");
if (parser.ReadInt32("parser", "invalid", fallback: 23) != 23 ||
    !parser.ReadBoolean("parser", "invalid", fallback: true) || parser.ReadBoolean("parser", "invalid"))
    throw new InvalidOperationException("invalid integer and boolean values must preserve their supplied defaults");

var config = new CustomMonsterConfig("test", 0, 0);
for (int i = 0; i < 6; i++)
{
    string section = "ClientAttack" + i;
    if (!config.Settings.ReadBoolean(section, "Fly_CalcDir"))
        throw new InvalidOperationException($"{section}.Fly_CalcDir must default to True as in Delphi");
    if (config.Settings.ReadBoolean(section, "Self_PlayDelayAction"))
        throw new InvalidOperationException($"{section}.Self_PlayDelayAction must remain False");
}
Console.WriteLine("Custom monster INI parsing and client attack defaults match Delphi.");
