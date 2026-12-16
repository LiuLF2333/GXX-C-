using System.Drawing;
using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "dlgConfirmReplace.pas"));
string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "dlgConfirmReplace.dfm"));
string csharp = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "dlgConfirmReplace.cs"));
Check(pas.Contains("lblConfirmation.Caption := Format(SAskReplaceText, [AReplaceText])", StringComparison.Ordinal),
    "Delphi assigns the replacement prompt before display");
Check(pas.Contains("nW := AEditorRect.Right - AEditorRect.Left", StringComparison.Ordinal) &&
      pas.Contains("nH := AEditorRect.Bottom - AEditorRect.Top", StringComparison.Ordinal) &&
      pas.Contains("MulDiv(nH, 2, 3)", StringComparison.Ordinal),
    "Delphi positioning derives the editor size and uses Win32 MulDiv");
Check(pas.Contains("if Y2 > AEditorRect.Top + MulDiv(nH, 2, 3) then", StringComparison.Ordinal) &&
      pas.Contains("Y2 := Y1 - Height - 4", StringComparison.Ordinal) &&
      pas.Contains("Inc(Y2, 4)", StringComparison.Ordinal),
    "Delphi positions the prompt above or below the selection using a strict threshold");
Check(dfm.Contains("ModalResult = 6", StringComparison.Ordinal) &&
      dfm.Contains("ModalResult = 7", StringComparison.Ordinal) &&
      dfm.Contains("ModalResult = 2", StringComparison.Ordinal) &&
      dfm.Contains("ModalResult = 14", StringComparison.Ordinal),
    "DFM contains Yes, No, Cancel, and Yes-to-all modal results");
Check((int)ConfirmReplaceChoice.Yes == 6 && (int)ConfirmReplaceChoice.No == 7 &&
      (int)ConfirmReplaceChoice.Cancel == 2 && (int)ConfirmReplaceChoice.YesToAll == 14,
    "C# response values match the Delphi DFM modal results");
Check(ConfirmReplaceDialogLogic.FormatPrompt("a %s {0}") == "是否要对 \"a %s {0}\" 进行替换?",
    "replacement text remains data inside the fixed prompt format");
Check(!dfm.Contains("ShowAccelChar", StringComparison.Ordinal),
    "DFM leaves TLabel.ShowAccelChar unspecified");
Check(csharp.Contains("UseMnemonic = false", StringComparison.Ordinal),
    "the staged adaptation currently preserves ampersands literally in its prompt label");
// VCL's published TLabel.ShowAccelChar defaults to True. Thus single '&' in the
// supplied replacement text is treated as an accelerator there, while this WinForms
// label intentionally shows it literally. This known third-party port difference is
// documented rather than silently changed in first-party migration work.

var sizes = new[] { -501, -3, -2, -1, 0, 1, 2, 3, 240, 241, 402653184, 5001 };
foreach (int editorHeight in sizes)
{
    for (int editorWidth = -2; editorWidth <= 502; editorWidth += 101)
    {
        var editor = new Rectangle(17, -23, editorWidth, editorHeight);
        const int dialogWidth = 173;
        const int dialogHeight = 89;
        const int requestedX = 350;
        const int y1 = 120;
        const int requestedY2 = 101;

        int expectedX = requestedX;
        int actualEditorWidth = editor.Right - editor.Left;
        if (actualEditorWidth <= dialogWidth)
            expectedX = editor.Left - (dialogWidth - actualEditorWidth) / 2;
        else if (expectedX + dialogWidth > editor.Right)
            expectedX = editor.Right - dialogWidth;

        int threshold = editor.Top + NativeMethods.MulDiv(editorHeight, 2, 3);
        int expectedY = requestedY2 > threshold ? y1 - dialogHeight - 4 : requestedY2 + 4;
        Rectangle actual = ConfirmReplaceDialogLogic.CalculateBounds(
            editor, requestedX, y1, requestedY2, new Size(dialogWidth, dialogHeight));
        Check(actual == new Rectangle(expectedX, expectedY, dialogWidth, dialogHeight),
            $"C# bounds match Delphi formula for editor {editor}");
    }
}

Console.WriteLine("ConfirmReplaceDialog source, modal-result, MulDiv, and ampersand boundary checks passed.");

static class NativeMethods
{
    [DllImport("kernel32.dll", ExactSpelling = true)]
    internal static extern int MulDiv(int number, int numerator, int denominator);
}
