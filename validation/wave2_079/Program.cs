using GameOfGeeM2.CSharp.M2Engine.Forms;
using System.ComponentModel;
using System.Windows.Forms;
sealed class Host : IViewList2CustomMoneyHost {
 public IList<CustomMoneyEntry> CustomMoney { get; } = new List<CustomMoneyEntry> { new(){Name="Gold", Group=2, Index=7, Log=true}, new(){Name="Point", Group=3, Index=1, CanAuction=true} };
 public int Saves; public void SaveCustomMoney()=>Saves++;
}
static class Program {
 [STAThread] static void Main(){ var h=new Host(); using var f=new TFrmViewList2(h); if(f.CustomMoneyTable.Columns.Count!=8) throw new Exception("columns"); if(f.CustomMoneyTable.Columns.Cast<DataGridViewColumn>().Any(c=>c.SortMode!=DataGridViewColumnSortMode.NotSortable)) throw new Exception("unexpected sort"); f.RefreshCustomMoneyList(); if(f.DisplayedEntryCount!=2) throw new Exception("refresh rows"); var added=f.AddDefaultEntry(); if(h.CustomMoney.Count!=3||added.Name!="输入货币名称"||!f.IsDirty||!f.SaveCustomMoneyButton.Enabled) throw new Exception("insert"); f.SelectEntry(1); if(!f.DeleteSelectedEntry()||h.CustomMoney.Count!=2||f.SelectedRowIndex!=1) throw new Exception("delete selection successor"); f.SaveCustomMoney(); if(h.Saves!=1||f.IsDirty||f.SaveCustomMoneyButton.Enabled) throw new Exception("save"); f.SelectEntry(1); if(!f.DeleteSelectedEntry()||f.SelectedRowIndex!=0) throw new Exception("delete tail predecessor"); Console.WriteLine("ViewList2 custom-money checks passed"); }
}
