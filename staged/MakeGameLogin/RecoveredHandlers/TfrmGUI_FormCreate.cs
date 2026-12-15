using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

public interface ITextEdit
{
    string Text { get; set; }
}

public enum HintCheckType
{
    None = 0,
    CheckBox = 2
}

public enum HintCheckState
{
    UncheckedNormal = 0,
    CheckedNormal = 2
}

public sealed class HintNode
{
    public HintNode(int dataSize) => Data = new byte[dataSize];
    public byte[] Data { get; }
    public HintCheckType CheckType { get; set; }
    public HintCheckState CheckState { get; set; }
}

/// <summary>Virtual tree operations used by TfrmGUI.FormCreate.</summary>
public interface IHintTree
{
    int NodeDataSize { get; set; }
    HintNode AddChild();
}

public interface IHintTextList
{
    void Add(string text);
}

public interface IAlignmentCombo
{
    IHintTextList Items { get; }
    int ItemIndex { get; set; }
}

public interface IIniReader : IDisposable
{
    string ReadString(string section, string key, string defaultValue);
}

/// <summary>
/// Explicit boundary around GuiEdit.dll, the global app directory, VCL component lookup,
/// TIniFile, virtual trees, controls and page controls used during FormCreate.
/// </summary>
public interface ITfrmGuiFormCreateHost
{
    string AppDirectory { get; }
    byte[] HintTable { get; }
    byte[] HintTextTable { get; }

    void LoadGuiEditDllAndRegisterMainForm();
    IIniReader OpenIni(string path);
    ITextEdit MirDirectoryEdit { get; }
    ITextEdit FindEdit(string componentName);
    IHintTree ItemHintTree { get; }
    IHintTree ItemHintTextTree { get; }
    void SetSaveHintTextEnabled(bool enabled);
    IAlignmentCombo AlignmentAdjustCombo { get; }
    IHintTextList OtherHintAlignmentItems { get; }
    void SetPageOneActiveIndex(int index);
    void SetPageTwoActiveIndex(int index);
}

/// <summary>
/// Behavior port of MakeGameLogin/ports/GuiEdit/TfrmGUI.FormCreate.pas. Calls are kept in
/// the recovered source order, including DLL registration before opening the config file.
/// </summary>
public static class TfrmGUIFormCreate
{
    public const int HintRows = 14;
    public const int HintRowSize = 96;
    public const int HintTextRows = 208;
    public const int HintTextRowSize = 82;
    public const int HintTextNodeDataSize = 83;
    public const string ConfigFileName = "GUI_Config.ini";
    public const string DefaultImageLibrary = "D:\\热血传奇";
    public const string DefaultPassword = "GEEM2";

    private static readonly string[] AlignmentNames = ["左", "右", "中"];

    public static IReadOnlyList<string> HintAlignNames => AlignmentNames;

    public static void Initialize(ITfrmGuiFormCreateHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        // 1. Load GuiEdit.dll and register this form's HWND before any INI/UI setup.
        host.LoadGuiEditDllAndRegisterMainForm();

        // 2. Delphi concatenates gAppDir and the filename; AppDirectory is expected to
        // already include its trailing separator (do not use Path.Combine here).
        using (IIniReader ini = host.OpenIni(host.AppDirectory + ConfigFileName))
        {
            host.MirDirectoryEdit.Text = ini.ReadString("Setup", "ImageLibrary", DefaultImageLibrary);
            for (int i = 1; i <= 5; i++)
            {
                string section = $"NewUI{i}_PAK";
                host.FindEdit("edtUI" + i).Text = ini.ReadString(section, "FileName", $"NewUI{i}.PAK");
                host.FindEdit("edtUIPW" + i).Text = ini.ReadString(section, "Password", DefaultPassword);
            }
        }

        // 3. Item-hint tree: 14 checkbox nodes with a 96-byte record per node.
        RequireTableSize(host.HintTable, HintRows * HintRowSize, nameof(host.HintTable));
        IHintTree itemHintTree = host.ItemHintTree;
        itemHintTree.NodeDataSize = HintRowSize;
        for (int k = 0; k < HintRows; k++)
        {
            HintNode node = itemHintTree.AddChild();
            node.CheckType = HintCheckType.CheckBox;
            Buffer.BlockCopy(host.HintTable, k * HintRowSize, node.Data, 0, HintRowSize);
            node.CheckState = host.HintTable[k * HintRowSize + 2] != 0
                ? HintCheckState.CheckedNormal
                : HintCheckState.UncheckedNormal;
        }

        // 4. Hint-text tree: the first byte is the row ordinal; the following 82 bytes
        // are copied from the global table (the Pascal source stores the ordinal in Byte).
        RequireTableSize(host.HintTextTable, HintTextRows * HintTextRowSize, nameof(host.HintTextTable));
        IHintTree itemHintTextTree = host.ItemHintTextTree;
        itemHintTextTree.NodeDataSize = HintTextNodeDataSize;
        for (int k = 0; k < HintTextRows; k++)
        {
            HintNode node = itemHintTextTree.AddChild();
            node.Data[0] = unchecked((byte)k);
            Buffer.BlockCopy(host.HintTextTable, k * HintTextRowSize, node.Data, 1, HintTextRowSize);
        }

        // 5. Final controls and page state, preserving alternating combo insertion order.
        host.SetSaveHintTextEnabled(false);
        foreach (string name in AlignmentNames)
        {
            host.AlignmentAdjustCombo.Items.Add(name);
            host.OtherHintAlignmentItems.Add(name);
        }
        host.AlignmentAdjustCombo.ItemIndex = 0;
        host.SetPageOneActiveIndex(0);
        host.SetPageTwoActiveIndex(0);
    }

    private static void RequireTableSize(byte[] table, int expected, string name)
    {
        ArgumentNullException.ThrowIfNull(table, name);
        if (table.Length < expected)
            throw new ArgumentException($"{name} requires at least {expected} bytes; got {table.Length}.", name);
    }
}
