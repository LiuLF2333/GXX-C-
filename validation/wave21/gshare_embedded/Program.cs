using GameOfGeeM2.CSharp.GameCenter;
using System.Collections.Generic;
using System.Windows.Forms;
var cfg = new GameCenterConfig { EmbeddedWindow = false };
var host = new FakeHost(cfg);
using var form = new GameCenterMainForm(host);
if (!form.Initialize()) throw new Exception("init failed");
if (form.EmbeddedWindowEnabled) throw new Exception("embedded setting ignored");
host.EmbeddedWindowSetting = true;
form.ReloadConfig();
if (!form.EmbeddedWindowEnabled) throw new Exception("reload did not apply enabled embedded setting");
host.EmbeddedWindowSetting = false;
form.ReloadConfig();
if (form.EmbeddedWindowEnabled) throw new Exception("reload did not apply disabled embedded setting");
Console.WriteLine("GShare embedded startup checks passed");
sealed class FakeHost(GameCenterConfig cfg) : IGameCenterMainHost
{
 public bool EmbeddedWindowSetting { get; set; }
 public GameCenterConfig Config => cfg; public IGShareIniReader MainConfigReader => new Reader(EmbeddedWindowSetting); public string ExecutableDirectory=>AppContext.BaseDirectory; public string VersionText=>"v"; public IList<GameCenterBackupTask> BackupTasks{get;}=new List<GameCenterBackupTask>(); public uint GetTickCount()=>1; public void AddLog(string m){} public void RefreshConsole(){} public void LoadClearConfiguration(){} public void ToggleGameServer(){} public bool Confirm(string m,string c)=>true; public void ClearBackupTasks(){} public void CloseForm(){} public void DisposeBackupManager(){} public string DatabaseBackupDirectory=>""; public string DatabaseSourceDirectory=>""; public string LoginIdSourceDirectory=>""; public DatabasePreparationResult PrepareDatabase()=>DatabasePreparationResult.Ready; public void ShowError(string m,string c){} public void StartBackupTasks(){} public IGameCenterMainIni OpenIni(string p)=>new Ini(); public void DeleteFile(string p){}
 sealed class Reader(bool embedded):IGShareIniReader { public string ReadString(string s,string k,string d)=>d; public int ReadInteger(string s,string k,int d)=>d; public bool ReadBool(string s,string k,bool d)=>s == "GameConf" && k == "EmbeddedWindow" ? embedded : d; }
 sealed class Ini:IGameCenterMainIni { public int ReadInteger(string s,string k,int d)=>d; public bool ReadBool(string s,string k,bool d)=>d; public string ReadString(string s,string k,string d)=>d; public IReadOnlyList<string> ReadSections()=>Array.Empty<string>(); public void WriteInteger(string s,string k,int v){} public void WriteBool(string s,string k,bool v){} public void WriteString(string s,string k,string v){} }
}
