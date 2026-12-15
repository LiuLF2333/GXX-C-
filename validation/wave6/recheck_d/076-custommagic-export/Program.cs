using System.Buffers.Binary;
using GameOfGeeM2.CSharp.M2Engine;
static void Check(bool b,string m){if(!b)throw new Exception(m);}
var dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
try {
 var warrior=new CustomMagicConfig("war",7,true,dir); warrior.SetInteger("ServerConfig","AttackNearRange",4); warrior.SetInteger("ServerConfig","NeedItem",3); warrior.SetInteger("ServerConfig","NeedItemCount",8); warrior.SetString("ServerConfig","NeedItemCustomItemName","药"); warrior.SetBoolean("ServerConfig","NeedItemUseBagItem",true); warrior.SetBoolean("ServerConfig","IsAttackUseNG",true);
 var checkVar=new CustomMagicConfig("check",8,false,dir); checkVar.SetBoolean("ServerConfig","IsCheckVarValue",true); checkVar.SetInteger("ServerConfig","NeedItem",2); checkVar.SetInteger("ServerConfig","NeedItemCount",9); checkVar.SetString("ServerConfig","NeedItemCustomItemName","ignored"); checkVar.SetBoolean("ServerConfig","NeedItemUseBagItem",true); checkVar.SetBoolean("ServerConfig","NoChangeDir",true);
 var codec=new Codec(); byte[]? crcInput=null; string path=Path.Combine(dir,"out.dat");
 CustomMagicClientConfigWriter.SaveCustomMagicClientConfigs(new[]{warrior,checkVar},path,codec,b=>{crcInput=b.ToArray(); return 0x12345678;});
 Check(codec.Records.Count==2,"two codec calls"); var a=codec.Records[0]; Check(a.IsMagicWarrior&&a.NearAttackRange==4&&a.NeedItem==3&&a.NeedItemCount==8&&a.NeedItemCustomItemName=="药"&&a.NeedItemUseBagItem&&a.IsAttackUseNG,"warrior projected fields"); var b=codec.Records[1]; Check(!b.IsMagicWarrior&&b.NearAttackRange==1&&b.NeedItem==0&&b.NeedItemCount==0&&b.NeedItemCustomItemName==""&&!b.NeedItemUseBagItem&&b.NoChangeDir,"checkvar clears item gates, non-warrior range=1");
 byte[] file=File.ReadAllBytes(path); Check(file.Length==28+2*4,"header plus 2 fixed-size records"); Check(new Guid(file.AsSpan(0,16))==CustomMagicMetadata.ClientCustomMagicConfigFlag,"header GUID"); Check(BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(16))==2&&BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(20))==4,"header count and record size"); Check(crcInput!=null&&crcInput.Length==8&&BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(24))==0x12345678,"CRC is over body and stored in header");
 string preserved=Path.Combine(dir,"preserved.dat"); File.WriteAllBytes(preserved,new byte[]{1,2,3}); var bad=new Codec{Throw=true}; try{CustomMagicClientConfigWriter.SaveCustomMagicClientConfigs(new[]{warrior},preserved,bad,_=>0);throw new Exception("expected codec throw");}catch(InvalidOperationException e) when(e.Message=="encode"){} Check(File.ReadAllBytes(preserved).SequenceEqual(new byte[]{1,2,3}),"codec failure occurs before output truncation");

 // Delphi's enum-backed ReadInteger assignments are guarded by Low/High;
 // invalid INI ordinals retain the pre-load field value while valid values apply.
 File.WriteAllText(Path.Combine(dir,"ordinals.ini"),"[ClientConfig]\r\nMagicSwitchMode=-1\r\nMagicActionType=99\r\nMagicWarrNGOption=17\r\n[ClientAttack0]\r\nFly_DrawMode=2\r\nSelf_DirCalcType=2\r\n[ServerConfig]\r\nOperateMode=2\r\nNeedItem=-1\r\nCheckVarType=99\r\nAttackMode=1\r\nAttackTarget=6\r\nAttackPowerCalc=3\r\n");
 var ordinals=new CustomMagicConfig("ordinals",9,false,dir);
 Check(ordinals.GetInteger("ClientConfig","MagicSwitchMode")==0&&ordinals.GetInteger("ClientConfig","MagicActionType")==0&&ordinals.GetInteger("ClientConfig","MagicWarrNGOption")==0,"invalid client enum ordinals retain default");
 Check(ordinals.GetInteger("ClientAttack0","Fly_DrawMode")==0&&ordinals.GetInteger("ClientAttack0","Self_DirCalcType")==2,"client effect enum ordinals are range checked");
 Check(ordinals.GetInteger("ServerConfig","OperateMode")==0&&ordinals.GetInteger("ServerConfig","NeedItem")==0&&ordinals.GetInteger("ServerConfig","CheckVarType")==0&&ordinals.GetInteger("ServerConfig","AttackTarget")==0,"invalid server enum ordinals retain default");
 Check(ordinals.GetInteger("ServerConfig","AttackMode")==1&&ordinals.GetInteger("ServerConfig","AttackPowerCalc")==3,"valid server enum ordinals are retained");
 File.WriteAllText(ordinals.IniFilePath,File.ReadAllText(ordinals.IniFilePath).Replace("AttackTarget=6","AttackTarget=5",StringComparison.Ordinal));
 ordinals.LoadFromIniFile();
 Check(ordinals.GetInteger("ServerConfig","AttackTarget")==5,"Delphi's highest valid attack-target ordinal is retained on load");
 Console.WriteLine("076 custom magic export passed");
} finally {Directory.Delete(dir,true);}
sealed class Codec:IClientCustomMagicConfigCodec {public int RecordSize=>4; public bool Throw; public List<ClientMagicConfigRecord> Records=new(); public byte[] Encode(ClientMagicConfigRecord r){if(Throw)throw new InvalidOperationException("encode");Records.Add(r);return new byte[]{1,2,3,4};}}
