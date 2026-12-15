using GameOfGeeM2.CSharp.M2Engine.Forms;
using System.Windows.Forms;
sealed class Host : IViewList2MessageFilterHost {
 public IList<ViewList2FilterMessage> Messages { get; } = new List<ViewList2FilterMessage>{new(){Message="bad",Replacement="***"},new(){Message="spam",Replacement=""}};
 public List<string> Errors {get;}=new(); public int Saves; public bool Allow=true;
 public bool CanFilterMessage(string message)=>Allow;
 public void SaveMessages()=>Saves++;
 public void ShowError(string message)=>Errors.Add(message);
}
static class Program {
 [STAThread] static void Main(){ var h=new Host(); using var p=new ViewList2MessageFilterPage(h); p.CreateControl(); p.MessageList.CreateControl(); if(p.MessageList.Items.Count!=2||p.MessageList.Items[0].Text!="bad"||p.MessageList.Columns.Count!=2) throw new Exception("initial/order"); p.FilterMessageEdit.Text="  new\nname  "; p.ReplacementEdit.Text=" replace "; if(!p.AddFilter()) throw new Exception("add"); if(h.Messages.Count!=3||h.Messages[2].Message!="newname"||h.Messages[2].Replacement!="replace"||!p.SaveButton.Enabled) throw new Exception("add trim/state"); p.FilterMessageEdit.Text=" BAD "; if(p.AddFilter()||h.Errors[^1]!="此过滤消息已经存在！") throw new Exception("duplicate"); p.FilterMessageEdit.Text="  "; if(p.AddFilter()||h.Errors[^1]!="请输入过滤消息！") throw new Exception("empty"); p.MessageList.Items[0].Selected=true; p.OnSelectionChanged(); if(p.FilterMessageEdit.Text!="bad"||!p.ChangeButton.Enabled||!p.DeleteButton.Enabled) throw new Exception("select"); p.FilterMessageEdit.Text="spam"; p.ReplacementEdit.Text=" changed "; if(!p.ChangeSelected()||h.Messages[0].Replacement!="changed"||!p.SaveButton.Enabled) throw new Exception("change Delphi find-selected behavior"); if(!p.DeleteSelected()||h.Messages.Count!=2||p.SelectedIndex!=0||p.DeleteButton.Enabled||p.ChangeButton.Enabled) throw new Exception("delete/index"); p.Save(); if(h.Saves!=1||p.SaveButton.Enabled) throw new Exception("save"); Console.WriteLine("ViewList2 message-filter checks passed"); }
}
