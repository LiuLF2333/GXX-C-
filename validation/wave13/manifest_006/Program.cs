using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var tokens = DxImageEditTokenParser.Parse("before{icon/42}{empty/}after");
Check(tokens.Count == 4, "plain runs and both slash forms remain separate tokens");
Check(tokens[1] == new DxImageEditToken("icon", IsItem: true, Flag: 42), "valid item flags are retained");
Check(tokens[2] == new DxImageEditToken("empty", IsItem: true, Flag: 0), "invalid item flags use Delphi StrToIntDef zero fallback");
Check(tokens[0] == new DxImageEditToken("before") && tokens[3] == new DxImageEditToken("after"), "surrounding plain runs remain intact");
var colorRun = DxImageEditTokenParser.Parse("{visible|249:200:0/extra}");
Check(colorRun.Count == 1 && colorRun[0] == new DxImageEditToken("visible"), "pipe-formatted runs take precedence over slash item parsing");

Console.WriteLine("manifest_006 DxImageEdit parser checks passed.");
