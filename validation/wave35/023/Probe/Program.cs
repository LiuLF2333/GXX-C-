using System.Numerics;
readonly record struct B80(bool Negative, ulong Sig, int Exp)
{
    static int CmpPow2(BigInteger n, BigInteger d, int exp) => exp >= 0 ? n.CompareTo(d << exp) : (n << -exp).CompareTo(d);
    static BigInteger Round(BigInteger n, BigInteger d) { var q=BigInteger.DivRem(n,d,out var r); int c=(r*2).CompareTo(d); if(c>0 || (c==0 && !q.IsEven)) q++; return q; }
    public static B80 FromRatio(BigInteger n, BigInteger d)
    {
        if(n.IsZero) return new(false,0,0); bool neg=n.Sign<0; n=BigInteger.Abs(n);
        int e=checked((int)(n.GetBitLength()-d.GetBitLength())); if(CmpPow2(n,d,e)<0)e--;
        int ue=e-63; BigInteger sn=n, sd=d; if(ue>=0)sd<<=ue; else sn<<=-ue;
        var sig=Round(sn,sd); if(sig==(BigInteger.One<<64)){sig>>=1;ue++;}
        return new(neg,checked((ulong)sig),ue);
    }
    public B80 Mul(int v) { if(Sig==0||v==0)return new(false,0,0);BigInteger n=(BigInteger)Sig*BigInteger.Abs((long)v),d=BigInteger.One;if(Exp>=0)n<<=Exp;else d<<=-Exp;var b=FromRatio(n,d);return b with{Negative=Negative^(v<0)}; }
    public long RoundInt64(){if(Sig==0)return 0;BigInteger n=Sig;if(Exp>=0)n<<=Exp;else n=Round(n,BigInteger.One<<-Exp);var signed=Negative?-n:n;return (long)signed;}
}
static class Program { static void Main(){
 var rng=new Random(1216);int misses=0;
 for(int i=0;i<1_000_000;i++){
  int d=unchecked((int)rng.NextInt64(int.MinValue,(long)int.MaxValue+1)); int p=rng.Next(0,101);
  long n=(long)d*p; long q=n/100,r=n%100;long abs=Math.Abs(r);if(abs>50||(abs==50&&(q&1)!=0))q+=Math.Sign(n);
  long exp=B80.FromRatio(d,100).Mul(p).RoundInt64();
  if(q!=exp){if(misses<10)Console.WriteLine($"{d},{p}: exact={q} ext={exp}"); misses++;}
 }
 Console.WriteLine($"exact-vs-extended mismatches={misses}");
}}
