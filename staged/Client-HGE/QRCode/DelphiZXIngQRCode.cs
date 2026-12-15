using System.Text;
using System.Collections.Generic;
using System.Linq;
using System;
using System.Drawing;

namespace GameOfGeeM2.CSharp.ClientHge.QRCode;

/// <summary>DelphiZXingQRCode-compatible QR encoder. Returned matrices include the configured quiet zone.</summary>
public sealed class DelphiZXingQRCode
{
    private string data = string.Empty;
    private int quietZone = 1;
    private bool[][] elements = Array.Empty<bool[]>();
    private QrCodeEncoding encoding = QrCodeEncoding.Auto;

    public DelphiZXingQRCode() { }

    public string Data
    {
        get => data;
        set { value ??= string.Empty; if (data != value) { data = value; Update(); } }
    }

    public QrCodeEncoding Encoding
    {
        get => encoding;
        set { if (encoding != value) { encoding = value; Update(); } }
    }

    public int QuietZone
    {
        get => quietZone;
        set { if (value is >= 0 and <= 100 && quietZone != value) { quietZone = value; Update(); } }
    }

    public int Rows => elements.Length == 0 ? 0 : elements.Length + 2 * quietZone;
    public int Columns => Rows;
    public bool[][] Elements => elements.Select(row => row.ToArray()).ToArray();

    public bool IsBlack(int row, int column)
    {
        row -= quietZone;
        column -= quietZone;
        return row >= 0 && column >= 0 && row < elements.Length && column < elements.Length && elements[column][row];
    }

    public bool[][] EncodeMatrix(string content)
    {
        Data = content ?? string.Empty;
        return Elements;
    }

    public byte[] EncodeToPbm(string content)
    {
        Data = content ?? string.Empty;
        if (Rows == 0) return Array.Empty<byte>();
        var header = global::System.Text.Encoding.ASCII.GetBytes($"P4\n{Columns} {Rows}\n");
        var rowBytes = (Columns + 7) / 8;
        var result = new byte[header.Length + Rows * rowBytes];
        header.CopyTo(result, 0);
        for (var y = 0; y < Rows; y++)
            for (var x = 0; x < Columns; x++)
                if (IsBlack(y, x)) result[header.Length + y * rowBytes + x / 8] |= (byte)(0x80 >> (x & 7));
        return result;
    }

    public Bitmap? EncodeToBitmap(string content, int dotSize = 1, Color? foreground = null, Color? background = null)
    {
        Data = content ?? string.Empty;
        if (Rows == 0 || Columns == 0) return null;
        dotSize = Math.Clamp(dotSize, 1, 16);
        var bitmap = new Bitmap(Columns * dotSize, Rows * dotSize, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
        using var graphics = Graphics.FromImage(bitmap);
        FillBackground(graphics, Columns, Rows, background ?? Color.White);
        using var brush = new SolidBrush(foreground ?? Color.Black);
        for (var y = 0; y < Rows; y++)
            for (var x = 0; x < Columns; x++)
                if (IsBlack(x, y)) graphics.FillRectangle(brush, x * dotSize, y * dotSize, dotSize, dotSize);
        return bitmap;
    }

    /// <summary>
    /// Matches the legacy Delphi routine, which fills Rect(0, 0, Columns, Rows)
    /// even when the bitmap dimensions have been multiplied by dotSize.
    /// </summary>
    internal static void FillBackground(Graphics graphics, int columns, int rows, Color background)
    {
        using var brush = new SolidBrush(background);
        graphics.FillRectangle(brush, 0, 0, columns, rows);
    }

    private void Update()
    {
        var payload = MakePayload(data, Encoding);
        var matrix = QrEncoder.Encode(payload.bytes, payload.mode, payload.count, payload.utf8Eci);
        elements = Enumerable.Range(0, matrix.Length).Select(y => Enumerable.Range(0, matrix.Length).Select(x => matrix[x][y]).ToArray()).ToArray();
    }

    private static (byte[] bytes, int mode, int count, bool utf8Eci) MakePayload(string text, QrCodeEncoding encoding)
    {
        static bool Numeric(string s) => s.Length > 0 && s.All(c => c is >= '0' and <= '9');
        static bool Alpha(string s) => s.Length > 0 && s.All(c => QrEncoder.AlphanumericValue(c) >= 0);
        if (encoding == QrCodeEncoding.Auto && text.Length == 0) encoding = QrCodeEncoding.UTF8NoBOM;
        if (encoding == QrCodeEncoding.Auto)
        {
            if (Numeric(text)) return (global::System.Text.Encoding.ASCII.GetBytes(text), 1, text.Length, false);
            if (Alpha(text))
            {
                var filtered = new string(text.Where(c => QrEncoder.AlphanumericValue(c) > 0).ToArray());
                return (global::System.Text.Encoding.ASCII.GetBytes(filtered), 2, filtered.Length, false);
            }
            if (text.All(c => c <= 255)) encoding = QrCodeEncoding.ISO88591;
            else encoding = QrCodeEncoding.UTF8NoBOM;
        }
        if (encoding == QrCodeEncoding.Numeric)
        {
            var filtered = new string(text.Where(c => c is >= '0' and <= '9').ToArray());
            return (global::System.Text.Encoding.ASCII.GetBytes(filtered), 1, filtered.Length, false);
        }
        if (encoding == QrCodeEncoding.Alphanumeric)
        {
            var filtered = new string(text.Where(c => QrEncoder.AlphanumericValue(c) > 0).ToArray());
            return (global::System.Text.Encoding.ASCII.GetBytes(filtered), 2, filtered.Length, false);
        }
        if (encoding == QrCodeEncoding.ISO88591)
        {
            var filtered = text.Where(c => c <= 255).Select(c => (byte)c).ToArray();
            return (filtered, 4, filtered.Length, false);
        }
        var utf8 = new UTF8Encoding(false).GetBytes(text);
        if (encoding == QrCodeEncoding.UTF8NoBOM)
            return (new byte[] { 0xEF, 0xBB, 0xBF }.Concat(utf8).ToArray(), 4, utf8.Length + 3, false);
        return (utf8, 4, utf8.Length, false);
    }
}

public enum QrCodeEncoding
{
    Auto = 0,
    Numeric = 1,
    Alphanumeric = 2,
    ISO88591 = 3,
    UTF8NoBOM = 4,
    UTF8BOM = 5
}

internal static class QrEncoder
{
    private const string AlphaTable = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";
    // Flattened Version.ECBlocks table, grouped per version as L/M/Q/H.
    private static readonly int[][] Blocks = {
        new[]{7,1,19,0,0,10,1,16,0,0,13,1,13,0,0,17,1,9,0,0},
        new[]{10,1,34,0,0,16,1,28,0,0,22,1,22,0,0,28,1,16,0,0},
        new[]{15,1,55,0,0,26,1,44,0,0,18,2,17,0,0,22,2,13,0,0},
        new[]{20,1,80,0,0,18,2,32,0,0,26,2,24,0,0,16,4,9,0,0},
        new[]{26,1,108,0,0,24,2,43,0,0,18,2,15,2,16,22,2,11,2,12},
        new[]{18,2,68,0,0,16,4,27,0,0,24,4,19,0,0,28,4,15,0,0},
        new[]{20,2,78,0,0,18,4,31,0,0,18,2,14,4,15,26,4,13,1,14},
        new[]{24,2,97,0,0,22,2,38,2,39,22,4,18,2,19,26,4,14,2,15},
        new[]{30,2,116,0,0,22,3,36,2,37,20,4,16,4,17,24,4,12,4,13},
        new[]{18,2,68,2,69,26,4,43,1,44,24,6,19,2,20,28,6,15,2,16},
        new[]{20,4,81,0,0,30,1,50,4,51,28,4,22,4,23,24,3,12,8,13},
        new[]{24,2,92,2,93,22,6,36,2,37,26,4,20,6,21,28,7,14,4,15},
        new[]{26,4,107,0,0,22,8,37,1,38,24,8,20,4,21,22,12,11,4,12},
        new[]{30,3,115,1,116,24,4,40,5,41,20,11,16,5,17,24,11,12,5,13},
        new[]{22,5,87,1,88,24,5,41,5,42,30,5,24,7,25,24,11,12,7,13},
        new[]{24,5,98,1,99,28,7,45,3,46,24,15,19,2,20,30,3,15,13,16},
        new[]{28,1,107,5,108,28,10,46,1,47,28,1,22,15,23,28,2,14,17,15},
        new[]{30,5,120,1,121,26,9,43,4,44,28,17,22,1,23,28,2,14,19,15},
        new[]{28,3,113,4,114,26,3,44,11,45,26,17,21,4,22,26,9,13,16,14},
        new[]{28,3,107,5,108,26,3,41,13,42,30,15,24,5,25,28,15,15,10,16},
        new[]{28,4,116,4,117,26,17,42,0,0,28,17,22,6,23,30,19,16,6,17},
        new[]{28,2,111,7,112,28,17,46,0,0,30,7,24,16,25,24,34,13,0,0},
        new[]{30,4,121,5,122,28,4,47,14,48,30,11,24,14,25,30,16,15,14,16},
        new[]{30,6,117,4,118,28,6,45,14,46,30,11,24,16,25,30,30,16,2,17},
        new[]{26,8,106,4,107,28,8,47,13,48,30,7,24,22,25,30,22,15,13,16},
        new[]{28,10,114,2,115,28,19,46,4,47,28,28,22,6,23,30,33,16,4,17},
        new[]{30,8,122,4,123,28,22,45,3,46,30,8,23,26,24,30,12,15,28,16},
        new[]{30,3,117,10,118,28,3,45,23,46,30,4,24,31,25,30,11,15,31,16},
        new[]{30,7,116,7,117,28,21,45,7,46,30,1,23,37,24,30,19,15,26,16},
        new[]{30,5,115,10,116,28,19,47,10,48,30,15,24,25,25,30,23,15,25,16},
        new[]{30,13,115,3,116,28,2,46,29,47,30,42,24,1,25,30,23,15,28,16},
        new[]{30,17,115,0,0,28,10,46,23,47,30,10,24,35,25,30,19,15,35,16},
        new[]{30,17,115,1,116,28,14,46,21,47,30,29,24,19,25,30,11,15,46,16},
        new[]{30,13,115,6,116,28,14,46,23,47,30,44,24,7,25,30,59,16,1,17},
        new[]{30,12,121,7,122,28,12,47,26,48,30,39,24,14,25,30,22,15,41,16},
        new[]{30,6,121,14,122,28,6,47,34,48,30,46,24,10,25,30,2,15,64,16},
        new[]{30,17,122,4,123,28,29,46,14,47,30,49,24,10,25,30,24,15,46,16},
        new[]{30,4,122,18,123,28,13,46,32,47,30,48,24,14,25,30,42,15,32,16},
        new[]{30,20,117,4,118,28,40,47,7,48,30,43,24,22,25,30,10,15,67,16},
        new[]{30,19,118,6,119,28,18,47,31,48,30,34,24,34,25,30,20,15,61,16},
    };
    private static readonly int[][] Align =
    {
        Array.Empty<int>(), new[]{6,18},new[]{6,22},new[]{6,26},new[]{6,30},new[]{6,34},new[]{6,22,38},new[]{6,24,42},new[]{6,26,46},new[]{6,28,50},
        new[]{6,30,54},new[]{6,32,58},new[]{6,34,62},new[]{6,26,46,66},new[]{6,26,48,70},new[]{6,26,50,74},new[]{6,30,54,78},new[]{6,30,56,82},new[]{6,30,58,86},new[]{6,34,62,90},
        new[]{6,28,50,72,94},new[]{6,26,50,74,98},new[]{6,30,54,78,102},new[]{6,28,54,80,106},new[]{6,32,58,84,110},new[]{6,30,58,86,114},new[]{6,34,62,90,118},new[]{6,26,50,74,98,122},new[]{6,30,54,78,102,126},new[]{6,26,52,78,104,130},
        new[]{6,30,56,82,108,134},new[]{6,34,60,86,112,138},new[]{6,30,58,86,114,142},new[]{6,34,62,90,118,146},new[]{6,30,54,78,102,126,150},new[]{6,24,50,76,102,128,154},new[]{6,28,54,80,106,132,158},new[]{6,32,58,84,110,136,162},new[]{6,26,54,82,110,138,166},new[]{6,30,58,86,114,142,170}
    };
    private sealed record Block(int Data, int Ecc);
    private sealed class Bits
    {
        private readonly List<bool> values = new();
        public int Count => values.Count;
        public bool this[int index] => values[index];
        public void Append(bool b) => values.Add(b);
        public void Append(int value, int n) { for (var i = n - 1; i >= 0; i--) values.Add(((value >> i) & 1) != 0); }
        public void Append(IEnumerable<bool> b) => values.AddRange(b);
        public byte[] ToBytes() { var result = new byte[(Count + 7) / 8]; for (var i = 0; i < Count; i++) if (values[i]) result[i / 8] |= (byte)(0x80 >> (i & 7)); return result; }
    }

    public static int AlphanumericValue(char c) => AlphaTable.IndexOf(c);

    public static bool[][] Encode(byte[] bytes, int mode, int count, bool utf8Eci)
    {
        var data = new Bits();
        if (mode == 1) AppendNumeric(new string(bytes.Select(b => (char)b).ToArray()), data);
        else if (mode == 2) AppendAlpha(new string(bytes.Select(b => (char)b).ToArray()), data);
        else foreach (var b in bytes) data.Append(b, 8);

        const int ecLevelBits = 1;
        for (var version = 1; version <= 40; version++)
        {
            var countBits = mode switch { 1 => version <= 9 ? 10 : version <= 26 ? 12 : 14, 2 => version <= 9 ? 9 : version <= 26 ? 11 : 13, _ => version <= 9 ? 8 : 16 };
            var input = new Bits();
            if (utf8Eci) { input.Append(7, 4); input.Append(26, 8); }
            input.Append(mode switch { 1 => 1, 2 => 2, _ => 4 }, 4);
            input.Append(count, countBits);
            input.Append(Enumerable.Range(0, data.Count).Select(i => data[i]));
            var capacity = DataCapacity(version, 0);
            if (input.Count > capacity * 8) continue;
            input.Append(Enumerable.Repeat(false, Math.Min(4, capacity * 8 - input.Count)));
            while ((input.Count & 7) != 0) input.Append(false);
            var pads = 0;
            while (input.Count < capacity * 8) input.Append((pads++ & 1) == 0 ? 0xEC : 0x11, 8);
            var codewords = Interleave(input.ToBytes(), version, 0);
            var dimension = 17 + 4 * version;
            var best = int.MaxValue; bool[][]? matrix = null;
            for (var mask = 0; mask < 8; mask++)
            {
                var candidate = BuildMatrix(codewords, version, ecLevelBits, mask);
                var penalty = Penalty(candidate);
                if (penalty < best) { best = penalty; matrix = candidate; }
            }
            return matrix!;
        }
        throw new ArgumentException("Data too large for QR Code.", nameof(bytes));
    }

    private static int DataCapacity(int version, int level)
    {
        var blocks = GetBlocks(version, level);
        return blocks.Sum(b => b.Data);
    }

    private static List<Block> GetBlocks(int version, int level)
    {
        var a = Blocks[version - 1]; var idx = level * 5;
        var result = new List<Block>();
        Add(a[idx + 1], a[idx + 2]); Add(a[idx + 3], a[idx + 4]);
        return result;
        void Add(int n, int data) { for (var i = 0; i < n; i++) result.Add(new Block(data, a[idx])); }
    }

    private static void AppendNumeric(string text, Bits bits)
    {
        for (var i = 0; i < text.Length;)
        {
            var n = Math.Min(3, text.Length - i);
            var value = int.Parse(text.Substring(i, n), System.Globalization.CultureInfo.InvariantCulture);
            bits.Append(value, n == 3 ? 10 : n == 2 ? 7 : 4); i += n;
        }
    }

    private static void AppendAlpha(string text, Bits bits)
    {
        for (var i = 0; i < text.Length; i += 2)
        {
            var a = AlphanumericValue(text[i]);
            if (i + 1 < text.Length) bits.Append(a * 45 + AlphanumericValue(text[i + 1]), 11); else bits.Append(a, 6);
        }
    }

    private static byte[] Interleave(byte[] data, int version, int level)
    {
        var blocks = GetBlocks(version, level); var ecPerBlock = blocks[0].Ecc;
        var dataBlocks = new List<byte[]>(); var ecBlocks = new List<byte[]>(); var offset = 0;
        foreach (var block in blocks)
        {
            var chunk = data.AsSpan(offset, block.Data).ToArray(); offset += block.Data;
            dataBlocks.Add(chunk); ecBlocks.Add(ReedSolomon(chunk, ecPerBlock));
        }
        var result = new List<byte>(data.Length + blocks.Count * ecPerBlock);
        for (var i = 0; i < dataBlocks.Max(b => b.Length); i++) foreach (var b in dataBlocks) if (i < b.Length) result.Add(b[i]);
        for (var i = 0; i < ecPerBlock; i++) foreach (var b in ecBlocks) result.Add(b[i]);
        return result.ToArray();
    }

    private static byte[] ReedSolomon(byte[] data, int degree)
    {
        byte[] multiplyPoly(byte[] a, byte[] b)
        {
            var r = new byte[a.Length + b.Length - 1];
            for (var i = 0; i < a.Length; i++) for (var j = 0; j < b.Length; j++) r[i + j] ^= GfMultiply(a[i], b[j]);
            return r;
        }
        var generator = new byte[] { 1 };
        for (var i = 0; i < degree; i++) generator = multiplyPoly(generator, new byte[] { 1, GfExp(i) });
        var message = data.Concat(new byte[degree]).ToArray();
        for (var i = 0; i < data.Length; i++) { var factor = message[i]; if (factor == 0) continue; for (var j = 0; j < generator.Length; j++) message[i + j] ^= GfMultiply(generator[j], factor); }
        return message[^degree..];
    }

    private static byte GfExp(int power) { var x = 1; for (var i = 0; i < power; i++) x = GfMultiply((byte)x, 2); return (byte)x; }
    private static byte GfMultiply(byte a, byte b) { var x = 0; var aa = (int)a; var bb = (int)b; while (bb != 0) { if ((bb & 1) != 0) x ^= aa; aa <<= 1; if ((aa & 0x100) != 0) aa ^= 0x11D; bb >>= 1; } return (byte)x; }

    private static bool[][] BuildMatrix(byte[] codewords, int version, int ecBits, int mask)
    {
        var dim = 17 + 4 * version; var m = Enumerable.Range(0, dim).Select(_ => Enumerable.Repeat(-1, dim).ToArray()).ToArray();
        void Finder(int ox,int oy) { for(var y=0;y<7;y++)for(var x=0;x<7;x++)m[oy+y][ox+x]=(x==0||x==6||y==0||y==6|| (x>=2&&x<=4&&y>=2&&y<=4))?1:0; for(var i=-1;i<=7;i++){if(ox+i>=0&&ox+i<dim&&oy-1>=0)m[oy-1][ox+i]=0;if(ox-1>=0&&oy+i>=0&&oy+i<dim)m[oy+i][ox-1]=0;if(ox+i>=0&&ox+i<dim&&oy+7<dim)m[oy+7][ox+i]=0;if(ox+7<dim&&oy+i>=0&&oy+i<dim)m[oy+i][ox+7]=0;} }
        Finder(0,0); Finder(dim-7,0); Finder(0,dim-7);
        m[dim-8][8]=1;
        foreach(var y in Align[version-1]) foreach(var x in Align[version-1]) { if(m[y][x]>=0)continue; for(var dy=-2;dy<=2;dy++)for(var dx=-2;dx<=2;dx++)m[y+dy][x+dx]=(Math.Abs(dx)==2||Math.Abs(dy)==2|| (dx==0&&dy==0))?1:0; }
        for (var i=8;i<dim-8;i++) { if(m[6][i]<0)m[6][i]=(i+1)&1; if(m[i][6]<0)m[i][6]=(i+1)&1; }
        var typeX=new[]{8,8,8,8,8,8,8,8,7,5,4,3,2,1,0};var typeY=new[]{0,1,2,3,4,5,7,8,8,8,8,8,8,8,8};
        for(var i=0;i<15;i++){var bit=TypeBit(ecBits,mask,i);m[typeY[i]][typeX[i]]=bit;if(i<8)m[8][dim-i-1]=bit;else m[dim-7+(i-8)][8]=bit;}
        if(version>=7){var vbits=Bch(version,0x1F25,12)|version<<12;for(var i=0;i<18;i++){var b=(vbits>>i)&1;var x=i/3;var y=dim-11+i%3;m[y][x]=b;m[x][y]=b;}}
        var bitIndex=0;var direction=-1;
        for(var x=dim-1;x>0;x-=2){if(x==6)x--;for(var y=direction<0?dim-1:0; y>=0&&y<dim;y+=direction)for(var k=0;k<2;k++){var xx=x-k;if(m[y][xx]>=0)continue;var bit=bitIndex<codewords.Length*8?((codewords[bitIndex/8]>>(7-(bitIndex&7)))&1):0;bitIndex++;if(Mask(mask,xx,y))bit^=1;m[y][xx]=bit;} direction=-direction;}
        return m.Select(row=>row.Select(v=>v==1).ToArray()).ToArray();
    }

    private static int TypeBit(int ec, int mask, int index) { var data=(ec<<3)|mask;var value=(data<<10)|Bch(data,0x537,10); value ^=0x5412; return (value>>index)&1; }
    private static int Bch(int value,int poly,int shift){var v=value<<shift;while(BitLength(v)>=BitLength(poly))v^=poly<<(BitLength(v)-BitLength(poly));return v;}
    private static int BitLength(int n){var l=0;while(n!=0){n>>=1;l++;}return l;}
    private static bool Mask(int mask,int x,int y)=>mask switch {0=>(x+y)%2==0,1=>y%2==0,2=>x%3==0,3=>(x+y)%3==0,4=>(y/2+x/3)%2==0,5=>x*y%2+x*y%3==0,6=>(x*y%2+x*y%3)%2==0,_=>((x*y)%3+(x+y)%2)%2==0};
    private static int Penalty(bool[][] m)
    {
        var n=m.Length;var p=0;
        void Line(IEnumerable<bool> seq){var a=seq.Select(b=>b?1:0).ToArray();var run=1;for(var i=1;i<a.Length;i++){if(a[i]==a[i-1])run++;else{if(run>=5)p+=3+run-5;run=1;}}if(run>=5)p+=3+run-5;for(var i=0;i+6<a.Length;i++){if(a[i]!=1||a[i+1]!=0||a[i+2]!=1||a[i+3]!=1||a[i+4]!=1||a[i+5]!=0||a[i+6]!=1)continue;var left=i>=4&&a[i-1]==0&&a[i-2]==0&&a[i-3]==0&&a[i-4]==0;var right=i+10<a.Length&&a[i+7]==0&&a[i+8]==0&&a[i+9]==0&&a[i+10]==0;if(left||right)p+=40;}}
        for(var y=0;y<n;y++){Line(m[y]);Line(Enumerable.Range(0,n).Select(x=>m[x][y]));}
        for(var y=0;y<n-1;y++)for(var x=0;x<n-1;x++)if(m[y][x]==m[y+1][x]&&m[y][x]==m[y][x+1]&&m[y][x]==m[y+1][x+1])p+=3;
        var dark=m.Sum(r=>r.Count(b=>b));var ratio=(double)dark/(n*n);p+=(int)Math.Round(Math.Abs(ratio*100-50)/50,MidpointRounding.ToEven);return p;
    }
}



