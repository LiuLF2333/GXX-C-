using GameOfGeeM2.CSharp.LoginGate;
using System.Collections.Generic;
class Transport : ILoginGateSendQueueTransport
{
 public List<byte[]> Sent = new();
 public bool PostSend(SendQueueNode q, ReadOnlyMemory<byte> b, out int e){Sent.Add(b.ToArray()); e=0; return true;}
 public void FreeSocket(object? s){}
}
class Program
{
 static void Main(){
  var t=new Transport(); using var owner=new TSendQueue(4,t); var q=owner.GetSendQueue()!;
  if(owner.GetBuffer(q)) throw new Exception("idle completion must return false");
  if(q.IsSending || t.Sent.Count != 0) throw new Exception("idle completion must not alter queue state");
  var a=Enumerable.Range(0,7000).Select(i=>(byte)(i%239)).ToArray();
  var b=Enumerable.Range(0,2000).Select(i=>(byte)(i%251)).ToArray();
  var c=Enumerable.Range(0,500).Select(i=>(byte)(i%127)).ToArray();
  if(owner.AddBuffer(q,a)!=0) throw new Exception("add a");
  // Complete one chunk to move left boundary and create the source's wrap case.
  if(!owner.GetBuffer(q)) throw new Exception("complete a first");
  if(owner.AddBuffer(q,b)!=0 || owner.AddBuffer(q,c)!=0) throw new Exception("add b/c");
  int guard=0;
  while(q.IsSending && guard++<100) if(!owner.GetBuffer(q)) throw new Exception("completion failed");
  var actual=t.Sent.SelectMany(x=>x).ToArray(); var expected=a.Concat(b).Concat(c).ToArray();
  if(!actual.SequenceEqual(expected)) throw new Exception($"FIFO mismatch actual {actual.Length} expected {expected.Length}");
  if(t.Sent.Any(x=>x.Length>TSendQueue.SEND_BLOCK_LEN)) throw new Exception("oversized chunk");
  Console.WriteLine($"PASS chunks={t.Sent.Count} bytes={actual.Length}");
 }
}
