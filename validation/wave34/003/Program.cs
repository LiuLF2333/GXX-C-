using System.Text;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string sndaSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Sources", "SndaShop.pas"));
int saveStart = sndaSource.IndexOf("procedure TSndaShopList.SaveToFile;", StringComparison.Ordinal);
int loadStart = sndaSource.IndexOf("procedure TSndaShopList.LoadFromFile;", saveStart, StringComparison.Ordinal);
Check(saveStart >= 0 && loadStart > saveStart, "Delphi save and load routines exist in the source unit");
string saveSource = sndaSource[saveStart..loadStart];
int writeStart = saveSource.IndexOf("SaveList.SaveToFile(sFileName)", StringComparison.Ordinal);
Check(writeStart > 0 && saveSource.IndexOf("try", StringComparison.Ordinal) < writeStart &&
      saveSource.IndexOf("except", writeStart, StringComparison.Ordinal) > writeStart,
    "Delphi catches every exception raised by TStringList.SaveToFile");
string loadSource = sndaSource[loadStart..];
int loadCall = loadSource.IndexOf("LoadList.LoadFromFile(sFileName)", StringComparison.Ordinal);
int firstRow = loadSource.IndexOf("for I := 0 to LoadList.Count - 1", StringComparison.Ordinal);
Check(loadCall >= 0 && firstRow > loadCall,
    "Delphi fully loads the TStringList before parsing rows");
string formSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Sources", "ViewList2.pas"));
int saveHandler = formSource.IndexOf("procedure TFrmViewList2.ButtonShopSaveItemClick", StringComparison.Ordinal);
int saveHandlerEnd = formSource.IndexOf("procedure TFrmViewList2.ButtonMsgFilterSaveClick", saveHandler, StringComparison.Ordinal);
Check(saveHandler >= 0 && saveHandlerEnd > saveHandler, "Delphi shop save-button handler exists");
string handlerSource = formSource[saveHandler..saveHandlerEnd];
int listSave = handlerSource.IndexOf("g_SndaShopList.SaveToFile", StringComparison.Ordinal);
int disableButton = handlerSource.IndexOf("ButtonShopSaveItem.Enabled := False", StringComparison.Ordinal);
Check(listSave >= 0 && disableButton > listSave,
    "Delphi disables the save button after the list writer returns, including swallowed write failures");

string tempRoot = Path.Combine(Path.GetTempPath(), "wave34-snda-shop-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(tempRoot);
try
{
    string missingDirectory = Path.Combine(tempRoot, "missing") + Path.DirectorySeparatorChar;
    using (var shop = new SndaShopList(new Catalog(), () => missingDirectory, Encoding.UTF8))
    {
        Check(shop.Add(NewItem()), "shop item is accepted for failed-save test");
        shop.SaveToFile();
        Check(shop.RecordCount == 1, "swallowed write failure retains the in-memory item");
        Check(!Directory.Exists(missingDirectory),
            "SaveToFile does not create an environment directory that Delphi leaves absent");
    }

    string invalidDirectory = Path.Combine(tempRoot, "bad\0path") + Path.DirectorySeparatorChar;
    string invalidPath = invalidDirectory + SndaShopFilePathPolicy.FileName;
    bool runtimeRejectsInvalidPath = false;
    try { File.WriteAllLines(invalidPath, Array.Empty<string>(), Encoding.UTF8); }
    catch (ArgumentException) { runtimeRejectsInvalidPath = true; }
    Check(runtimeRejectsInvalidPath, "test platform rejects a NUL-containing file path with ArgumentException");
    using (var shop = new SndaShopList(new Catalog(), () => invalidDirectory, Encoding.UTF8))
    {
        Check(shop.Add(NewItem()), "shop item is accepted for non-I/O save exception test");
        shop.SaveToFile();
    }

    string readDirectory = Path.Combine(tempRoot, "read") + Path.DirectorySeparatorChar;
    Directory.CreateDirectory(readDirectory);
    string readPath = readDirectory + SndaShopFilePathPolicy.FileName;
    string validRow = "0\tPotion\t17\t25|2\t380\t1\tMemo|Text\t3\t1\t8";
    byte[] readablePrefix = Encoding.UTF8.GetBytes(validRow + "\r\n;" + new string('x', 8192) + "\r\n");
    byte[] malformedFile = [.. readablePrefix, 0xff];
    File.WriteAllBytes(readPath, malformedFile);
    using (var shop = new SndaShopList(new Catalog(), () => readDirectory,
               new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true)))
    {
        bool failed = false;
        try { shop.LoadFromFile(); }
        catch (DecoderFallbackException) { failed = true; }
        Check(failed, "a complete read failure propagates from LoadFromFile");
        Check(shop.RecordCount == 0,
            "a late decoding failure occurs before any rows are parsed, matching TStringList.LoadFromFile");
    }

    Console.WriteLine("SndaShop Delphi file-boundary checks passed.");
}
finally
{
    Directory.Delete(tempRoot, recursive: true);
}

static SndaShopItem NewItem() => new()
{
    ShopType = 0,
    StdItem = new SndaStandardItem { Name = "Potion", Looks = 17, Price = 25 },
    GameMoney = 2,
    ImageIndex = 380,
    ImageCount = 1,
    Memo1 = "Memo",
    Memo2 = "Text"
};

sealed class Catalog : ISndaShopCatalog
{
    public SndaStandardItem? GetStdItem(string name) =>
        name == "Potion" ? new SndaStandardItem { Name = name, Looks = 17 } : null;
}
