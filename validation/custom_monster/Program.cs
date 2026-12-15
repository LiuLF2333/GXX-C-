using System.Text;
using GameOfGeeM2.CSharp.ClientHge;

var value = new TClientCustomMonsterConfig { wMonsterAppr = 0x1234 };
value.BaseConfig.HPBgOffsetX = -123;
value.BaseConfig.Sounds[10] = "monster";
value.Actions[11].ActionType = TMonsterClientActionType.matAttack6;
value.Actions[11].ActionFile = -42;
value.AttackConfigs[5].Target_KeepAttackInterval = 77;
byte[] bytes = value.Encode(Encoding.Latin1);
if (bytes.Length != TClientCustomMonsterConfig.PackedSize) throw new Exception($"wrong packed size {bytes.Length}");
var copy = TClientCustomMonsterConfig.Decode(bytes, Encoding.Latin1);
if (copy.wMonsterAppr != 0x1234 || copy.BaseConfig.HPBgOffsetX != -123 ||
    copy.BaseConfig.Sounds[10] != "monster" || copy.Actions[11].ActionFile != -42 ||
    copy.AttackConfigs[5].Target_KeepAttackInterval != 77)
    throw new Exception("packed round trip failed");
Console.WriteLine($"ok size={bytes.Length}");
