// Port of the Delphi IMM API declarations in Client-HGE/imm.pas.
// IMM is Windows-only. HWND, HKL, and HIMC use pointer-sized handles for x64 support.
// Raw nint buffer parameters retain the API caller-owned pointer contract.
using System.Runtime.InteropServices;
namespace GameOfGeeM2.CSharp.ClientHge;
[StructLayout(LayoutKind.Sequential)] public struct POINT { public int X; public int Y; }
[StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
[StructLayout(LayoutKind.Sequential)] public struct COMPOSITIONFORM { public uint Style; public POINT CurrentPosition; public RECT Area; }
[StructLayout(LayoutKind.Sequential)] public struct CANDIDATEFORM { public uint Index; public uint Style; public POINT CurrentPosition; public RECT Area; }
// This header is followed by a variable-length DWORD offset list in native memory.
[StructLayout(LayoutKind.Sequential)] public struct CANDIDATELIST { public uint Size; public uint Style; public uint Count; public uint Selection; public uint PageStart; public uint PageSize; public uint FirstOffset; }
[StructLayout(LayoutKind.Sequential)] public struct REGISTERWORDA { public nint Reading; public nint Word; }
[StructLayout(LayoutKind.Sequential)] public struct REGISTERWORDW { public nint Reading; public nint Word; }
[StructLayout(LayoutKind.Sequential)] public struct STYLEBUFA { public uint Style; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] Description; }
[StructLayout(LayoutKind.Sequential)] public struct STYLEBUFW { public uint Style; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public char[] Description; }
[UnmanagedFunctionPointer(CallingConvention.Winapi)] public delegate int RegisterWordEnumProcA(nint reading, uint style, nint word, nint userData);
[UnmanagedFunctionPointer(CallingConvention.Winapi)] public delegate int RegisterWordEnumProcW(nint reading, uint style, nint word, nint userData);
public static class Imm
{
    public const uint VK_PROCESSKEY = 0xE5U;
    public const uint STYLE_DESCRIPTION_SIZE = 32U;
    public const uint WM_CONVERTREQUESTEX = 0x0108U;
    public const uint WM_IME_STARTCOMPOSITION = 0x010DU;
    public const uint WM_IME_ENDCOMPOSITION = 0x010EU;
    public const uint WM_IME_COMPOSITION = 0x010FU;
    public const uint WM_IME_KEYLAST = 0x010FU;
    public const uint WM_IME_SETCONTEXT = 0x0281U;
    public const uint WM_IME_NOTIFY = 0x0282U;
    public const uint WM_IME_CONTROL = 0x0283U;
    public const uint WM_IME_COMPOSITIONFULL = 0x0284U;
    public const uint WM_IME_SELECT = 0x0285U;
    public const uint WM_IME_CHAR = 0x0286U;
    public const uint WM_IME_KEYDOWN = 0x0290U;
    public const uint WM_IME_KEYUP = 0x0291U;
    public const uint IMC_GETCANDIDATEPOS = 0x0007U;
    public const uint IMC_SETCANDIDATEPOS = 0x0008U;
    public const uint IMC_GETCOMPOSITIONFONT = 0x0009U;
    public const uint IMC_SETCOMPOSITIONFONT = 0x000AU;
    public const uint IMC_GETCOMPOSITIONWINDOW = 0x000BU;
    public const uint IMC_SETCOMPOSITIONWINDOW = 0x000CU;
    public const uint IMC_GETSTATUSWINDOWPOS = 0x000FU;
    public const uint IMC_SETSTATUSWINDOWPOS = 0x0010U;
    public const uint IMC_CLOSESTATUSWINDOW = 0x0021U;
    public const uint IMC_OPENSTATUSWINDOW = 0x0022U;
    public const uint NI_OPENCANDIDATE = 0x0010U;
    public const uint NI_CLOSECANDIDATE = 0x0011U;
    public const uint NI_SELECTCANDIDATESTR = 0x0012U;
    public const uint NI_CHANGECANDIDATELIST = 0x0013U;
    public const uint NI_FINALIZECONVERSIONRESULT = 0x0014U;
    public const uint NI_COMPOSITIONSTR = 0x0015U;
    public const uint NI_SETCANDIDATE_PAGESTART = 0x0016U;
    public const uint NI_SETCANDIDATE_PAGESIZE = 0x0017U;
    public const uint ISC_SHOWUICANDIDATEWINDOW = 0x00000001U;
    public const uint ISC_SHOWUICOMPOSITIONWINDOW = 0x80000000U;
    public const uint ISC_SHOWUIGUIDELINE = 0x40000000U;
    public const uint ISC_SHOWUIALLCANDIDATEWINDOW = 0x0000000FU;
    public const uint ISC_SHOWUIALL = 0xC000000FU;
    public const uint CPS_COMPLETE = 0x0001U;
    public const uint CPS_CONVERT = 0x0002U;
    public const uint CPS_REVERT = 0x0003U;
    public const uint CPS_CANCEL = 0x0004U;
    public const uint MOD_ALT = 0x0001U;
    public const uint MOD_CONTROL = 0x0002U;
    public const uint MOD_SHIFT = 0x0004U;
    public const uint MOD_LEFT = 0x8000U;
    public const uint MOD_RIGHT = 0x4000U;
    public const uint MOD_ON_KEYUP = 0x0800U;
    public const uint MOD_IGNORE_ALL_MODIFIER = 0x0400U;
    public const uint IME_CHOTKEY_IME_NONIME_TOGGLE = 0x10U;
    public const uint IME_CHOTKEY_SHAPE_TOGGLE = 0x11U;
    public const uint IME_CHOTKEY_SYMBOL_TOGGLE = 0x12U;
    public const uint IME_JHOTKEY_CLOSE_OPEN = 0x30U;
    public const uint IME_KHOTKEY_SHAPE_TOGGLE = 0x50U;
    public const uint IME_KHOTKEY_HANJACONVERT = 0x51U;
    public const uint IME_KHOTKEY_ENGLISH = 0x52U;
    public const uint IME_THOTKEY_IME_NONIME_TOGGLE = 0x70U;
    public const uint IME_THOTKEY_SHAPE_TOGGLE = 0x71U;
    public const uint IME_THOTKEY_SYMBOL_TOGGLE = 0x72U;
    public const uint IME_HOTKEY_DSWITCH_FIRST = 0x100U;
    public const uint IME_HOTKEY_DSWITCH_LAST = 0x11FU;
    public const uint IME_HOTKEY_PRIVATE_FIRST = 0x200U;
    public const uint IME_ITHOTKEY_RESEND_RESULTSTR = 0x200U;
    public const uint IME_ITHOTKEY_PREVIOUS_COMPOSITION = 0x201U;
    public const uint IME_ITHOTKEY_UISTYLE_TOGGLE = 0x202U;
    public const uint IME_HOTKEY_PRIVATE_LAST = 0x21FU;
    public const uint GCS_COMPREADSTR = 0x0001U;
    public const uint GCS_COMPREADATTR = 0x0002U;
    public const uint GCS_COMPREADCLAUSE = 0x0004U;
    public const uint GCS_COMPSTR = 0x0008U;
    public const uint GCS_COMPATTR = 0x0010U;
    public const uint GCS_COMPCLAUSE = 0x0020U;
    public const uint GCS_CURSORPOS = 0x0080U;
    public const uint GCS_DELTASTART = 0x0100U;
    public const uint GCS_RESULTREADSTR = 0x0200U;
    public const uint GCS_RESULTREADCLAUSE = 0x0400U;
    public const uint GCS_RESULTSTR = 0x0800U;
    public const uint GCS_RESULTCLAUSE = 0x1000U;
    public const uint CS_INSERTCHAR = 0x2000U;
    public const uint CS_NOMOVECARET = 0x4000U;
    public const uint IMEVER_0310 = 0x0003000AU;
    public const uint IMEVER_0400 = 0x00040000U;
    public const uint IME_PROP_AT_CARET = 0x00010000U;
    public const uint IME_PROP_SPECIAL_UI = 0x00020000U;
    public const uint IME_PROP_CANDLIST_START_FROM_1 = 0x00040000U;
    public const uint IME_PROP_UNICODE = 0x00080000U;
    public const uint UI_CAP_2700 = 0x00000001U;
    public const uint UI_CAP_ROT90 = 0x00000002U;
    public const uint UI_CAP_ROTANY = 0x00000004U;
    public const uint SCS_CAP_COMPSTR = 0x00000001U;
    public const uint SCS_CAP_MAKEREAD = 0x00000002U;
    public const uint SELECT_CAP_CONVERSION = 0x00000001U;
    public const uint SELECT_CAP_SENTENCE = 0x00000002U;
    public const uint GGL_LEVEL = 0x00000001U;
    public const uint GGL_INDEX = 0x00000002U;
    public const uint GGL_STRING = 0x00000003U;
    public const uint GGL_PRIVATE = 0x00000004U;
    public const uint GL_LEVEL_NOGUIDELINE = 0x00000000U;
    public const uint GL_LEVEL_FATAL = 0x00000001U;
    public const uint GL_LEVEL_ERROR = 0x00000002U;
    public const uint GL_LEVEL_WARNING = 0x00000003U;
    public const uint GL_LEVEL_INFORMATION = 0x00000004U;
    public const uint GL_ID_UNKNOWN = 0x00000000U;
    public const uint GL_ID_NOMODULE = 0x00000001U;
    public const uint GL_ID_NODICTIONARY = 0x00000010U;
    public const uint GL_ID_CANNOTSAVE = 0x00000011U;
    public const uint GL_ID_NOCONVERT = 0x00000020U;
    public const uint GL_ID_TYPINGERROR = 0x00000021U;
    public const uint GL_ID_TOOMANYSTROKE = 0x00000022U;
    public const uint GL_ID_READINGCONFLICT = 0x00000023U;
    public const uint GL_ID_INPUTREADING = 0x00000024U;
    public const uint GL_ID_INPUTRADICAL = 0x00000025U;
    public const uint GL_ID_INPUTCODE = 0x00000026U;
    public const uint GL_ID_INPUTSYMBOL = 0x00000027U;
    public const uint GL_ID_CHOOSECANDIDATE = 0x00000028U;
    public const uint GL_ID_REVERSECONVERSION = 0x00000029U;
    public const uint GL_ID_PRIVATE_FIRST = 0x00008000U;
    public const uint GL_ID_PRIVATE_LAST = 0x0000FFFFU;
    public const uint IGP_GETIMEVERSION = 4U;
    public const uint IGP_PROPERTY = 0x00000004U;
    public const uint IGP_CONVERSION = 0x00000008U;
    public const uint IGP_SENTENCE = 0x0000000CU;
    public const uint IGP_UI = 0x00000010U;
    public const uint IGP_SETCOMPSTR = 0x00000014U;
    public const uint IGP_SELECT = 0x00000018U;
    public const uint SCS_SETSTR = (GCS_COMPREADSTR | GCS_COMPSTR);
    public const uint SCS_CHANGEATTR = (GCS_COMPREADATTR | GCS_COMPATTR);
    public const uint SCS_CHANGECLAUSE = (GCS_COMPREADCLAUSE | GCS_COMPCLAUSE);
    public const uint ATTR_INPUT = 0x00U;
    public const uint ATTR_TARGET_CONVERTED = 0x01U;
    public const uint ATTR_CONVERTED = 0x02U;
    public const uint ATTR_TARGET_NOTCONVERTED = 0x03U;
    public const uint ATTR_INPUT_ERROR = 0x04U;
    public const uint CFS_DEFAULT = 0x0000U;
    public const uint CFS_RECT = 0x0001U;
    public const uint CFS_POINT = 0x0002U;
    public const uint CFS_SCREEN = 0x0004U;
    public const uint CFS_FORCE_POSITION = 0x0020U;
    public const uint CFS_CANDIDATEPOS = 0x0040U;
    public const uint CFS_EXCLUDE = 0x0080U;
    public const uint GCL_CONVERSION = 0x0001U;
    public const uint GCL_REVERSECONVERSION = 0x0002U;
    public const uint GCL_REVERSE_LENGTH = 0x0003U;
    public const uint IME_CMODE_ALPHANUMERIC = 0x0000U;
    public const uint IME_CMODE_NATIVE = 0x0001U;
    public const uint IME_CMODE_CHINESE = IME_CMODE_NATIVE;
    public const uint IME_CMODE_HANGEUL = IME_CMODE_NATIVE;
    public const uint IME_CMODE_HANGUL = IME_CMODE_NATIVE;
    public const uint IME_CMODE_JAPANESE = IME_CMODE_NATIVE;
    public const uint IME_CMODE_KATAKANA = 0x0002U;
    public const uint IME_CMODE_LANGUAGE = 0x0003U;
    public const uint IME_CMODE_FULLSHAPE = 0x0008U;
    public const uint IME_CMODE_ROMAN = 0x0010U;
    public const uint IME_CMODE_CHARCODE = 0x0020U;
    public const uint IME_CMODE_HANJACONVERT = 0x0040U;
    public const uint IME_CMODE_SOFTKBD = 0x0080U;
    public const uint IME_CMODE_NOCONVERSION = 0x0100U;
    public const uint IME_CMODE_EUDC = 0x0200U;
    public const uint IME_CMODE_SYMBOL = 0x0400U;
    public const uint IME_SMODE_NONE = 0x0000U;
    public const uint IME_SMODE_PLAURALCLAUSE = 0x0001U;
    public const uint IME_SMODE_SINGLECONVERT = 0x0002U;
    public const uint IME_SMODE_AUTOMATIC = 0x0004U;
    public const uint IME_SMODE_PHRASEPREDICT = 0x0008U;
    public const uint IME_CAND_UNKNOWN = 0x0000U;
    public const uint IME_CAND_READ = 0x0001U;
    public const uint IME_CAND_CODE = 0x0002U;
    public const uint IME_CAND_MEANING = 0x0003U;
    public const uint IME_CAND_RADICAL = 0x0004U;
    public const uint IME_CAND_STROKE = 0x0005U;
    public const uint IMN_CLOSESTATUSWINDOW = 0x0001U;
    public const uint IMN_OPENSTATUSWINDOW = 0x0002U;
    public const uint IMN_CHANGECANDIDATE = 0x0003U;
    public const uint IMN_CLOSECANDIDATE = 0x0004U;
    public const uint IMN_OPENCANDIDATE = 0x0005U;
    public const uint IMN_SETCONVERSIONMODE = 0x0006U;
    public const uint IMN_SETSENTENCEMODE = 0x0007U;
    public const uint IMN_SETOPENSTATUS = 0x0008U;
    public const uint IMN_SETCANDIDATEPOS = 0x0009U;
    public const uint IMN_SETCOMPOSITIONFONT = 0x000AU;
    public const uint IMN_SETCOMPOSITIONWINDOW = 0x000BU;
    public const uint IMN_SETSTATUSWINDOWPOS = 0x000CU;
    public const uint IMN_GUIDELINE = 0x000DU;
    public const uint IMN_PRIVATE = 0x000EU;
    public const int IMM_ERROR_NODATA = -1;
    public const int IMM_ERROR_GENERAL = -2;
    public const uint IME_CONFIG_GENERAL = 1U;
    public const uint IME_CONFIG_REGISTERWORD = 2U;
    public const uint IME_CONFIG_SELECTDICTIONARY = 3U;
    public const uint IME_ESC_QUERY_SUPPORT = 0x0003U;
    public const uint IME_ESC_RESERVED_FIRST = 0x0004U;
    public const uint IME_ESC_RESERVED_LAST = 0x07FFU;
    public const uint IME_ESC_PRIVATE_FIRST = 0x0800U;
    public const uint IME_ESC_PRIVATE_LAST = 0x0FFFU;
    public const uint IME_ESC_SEQUENCE_TO_INTERNAL = 0x1001U;
    public const uint IME_ESC_GET_EUDC_DICTIONARY = 0x1003U;
    public const uint IME_ESC_SET_EUDC_DICTIONARY = 0x1004U;
    public const uint IME_ESC_MAX_KEY = 0x1005U;
    public const uint IME_ESC_IME_NAME = 0x1006U;
    public const uint IME_ESC_SYNC_HOTKEY = 0x1007U;
    public const uint IME_ESC_HANJA_MODE = 0x1008U;
    public const uint IME_ESC_AUTOMATA = 0x1009U;
    public const uint IME_ESC_PRIVATE_HOTKEY = 0x100AU;
    public const uint IME_REGWORD_STYLE_EUDC = 0x00000001U;
    public const uint IME_REGWORD_STYLE_USER_FIRST = 0x80000000U;
    public const uint IME_REGWORD_STYLE_USER_LAST = 0xFFFFFFFFU;
    public const uint SOFTKEYBOARD_TYPE_T1 = 0x0001U;
    public const uint SOFTKEYBOARD_TYPE_C1 = 0x0002U;

    [DllImport("imm32.dll", EntryPoint = "ImmInstallIMEA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern nint ImmInstallIME(nint lpszIMEFileName, nint lpszLayoutText);

    [DllImport("imm32.dll", EntryPoint = "ImmInstallIMEA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern nint ImmInstallIMEA(nint lpszIMEFileName, nint lpszLayoutText);

    [DllImport("imm32.dll", EntryPoint = "ImmInstallIMEW", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern nint ImmInstallIMEW(nint lpszIMEFileName, nint lpszLayoutText);

    [DllImport("imm32.dll", EntryPoint = "ImmGetDefaultIMEWnd", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern nint ImmGetDefaultIMEWnd(nint hWnd);

    [DllImport("imm32.dll", EntryPoint = "ImmGetDescriptionA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmGetDescription(nint hKl, nint PChar, uint uBufLen);

    [DllImport("imm32.dll", EntryPoint = "ImmGetDescriptionA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmGetDescriptionA(nint hKl, nint PAnsiChar, uint uBufLen);

    [DllImport("imm32.dll", EntryPoint = "ImmGetDescriptionW", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmGetDescriptionW(nint hKl, nint PWideChar, uint uBufLen);

    [DllImport("imm32.dll", EntryPoint = "ImmGetIMEFileNameA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmGetIMEFileName(nint hKl, nint PChar, uint uBufLen);

    [DllImport("imm32.dll", EntryPoint = "ImmGetIMEFileNameA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmGetIMEFileNameA(nint hKl, nint PAnsiChar, uint uBufLen);

    [DllImport("imm32.dll", EntryPoint = "ImmGetIMEFileNameW", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmGetIMEFileNameW(nint hKl, nint PWideChar, uint uBufLen);

    [DllImport("imm32.dll", EntryPoint = "ImmGetProperty", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmGetProperty(nint hKl, uint dWord);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmIsIME", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmIsIME(nint hKl);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmSimulateHotKey", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmSimulateHotKey(nint hWnd, uint dWord);

    [DllImport("imm32.dll", EntryPoint = "ImmCreateContext", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern nint ImmCreateContext();

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmDestroyContext", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmDestroyContext(nint hImc);

    [DllImport("imm32.dll", EntryPoint = "ImmGetContext", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern nint ImmGetContext(nint hWnd);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmReleaseContext", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmReleaseContext(nint hWnd, nint hImc);

    [DllImport("imm32.dll", EntryPoint = "ImmAssociateContext", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern nint ImmAssociateContext(nint hWnd, nint hImc);

    [DllImport("imm32.dll", EntryPoint = "ImmGetCompositionStringA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern int ImmGetCompositionString(nint hImc, uint dWord1, nint lpBuf, uint dwBufLen);

    [DllImport("imm32.dll", EntryPoint = "ImmGetCompositionStringA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern int ImmGetCompositionStringA(nint hImc, uint dWord1, nint lpBuf, uint dwBufLen);

    [DllImport("imm32.dll", EntryPoint = "ImmGetCompositionStringW", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern int ImmGetCompositionStringW(nint hImc, uint dWord1, nint lpBuf, uint dwBufLen);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmSetCompositionStringA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmSetCompositionString(nint hImc, uint dwIndex, nint lpComp, uint dwCompLen, nint lpRead, uint dwReadLen);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmSetCompositionStringA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmSetCompositionStringA(nint hImc, uint dwIndex, nint lpComp, uint dwCompLen, nint lpRead, uint dwReadLen);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmSetCompositionStringW", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmSetCompositionStringW(nint hImc, uint dwIndex, nint lpComp, uint dwCompLen, nint lpRead, uint dwReadLen);

    [DllImport("imm32.dll", EntryPoint = "ImmGetCandidateListCountA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmGetCandidateListCount(nint hImc, out uint ListCount);

    [DllImport("imm32.dll", EntryPoint = "ImmGetCandidateListCountA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmGetCandidateListCountA(nint hImc, out uint ListCount);

    [DllImport("imm32.dll", EntryPoint = "ImmGetCandidateListCountW", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmGetCandidateListCountW(nint hImc, out uint ListCount);

    [DllImport("imm32.dll", EntryPoint = "ImmGetCandidateListA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmGetCandidateList(nint hImc, uint deIndex, nint lpCandidateList, uint dwBufLen);

    [DllImport("imm32.dll", EntryPoint = "ImmGetCandidateListA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmGetCandidateListA(nint hImc, uint deIndex, nint lpCandidateList, uint dwBufLen);

    [DllImport("imm32.dll", EntryPoint = "ImmGetCandidateListW", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmGetCandidateListW(nint hImc, uint deIndex, nint lpCandidateList, uint dwBufLen);

    [DllImport("imm32.dll", EntryPoint = "ImmGetGuideLineA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmGetGuideLine(nint hImc, uint dwIndex, nint lpBuf, uint dwBufLen);

    [DllImport("imm32.dll", EntryPoint = "ImmGetGuideLineA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmGetGuideLineA(nint hImc, uint dwIndex, nint lpBuf, uint dwBufLen);

    [DllImport("imm32.dll", EntryPoint = "ImmGetGuideLineW", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmGetGuideLineW(nint hImc, uint dwIndex, nint lpBuf, uint dwBufLen);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmGetConversionStatus", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmGetConversionStatus(nint hImc, out uint Conversion, out uint Sentence);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmSetConversionStatus", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmSetConversionStatus(nint hImc, uint Conversion, uint Sentence);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmGetOpenStatus", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmGetOpenStatus(nint hImc);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmSetOpenStatus", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmSetOpenStatus(nint hImc, bool fOpen);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmGetCompositionFontA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmGetCompositionFont(nint hImc, nint lpLogfont);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmGetCompositionFontA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmGetCompositionFontA(nint hImc, nint lpLogfont);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmGetCompositionFontW", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmGetCompositionFontW(nint hImc, nint lpLogfont);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmSetCompositionFontA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmSetCompositionFont(nint hImc, nint lpLogfont);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmSetCompositionFontA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmSetCompositionFontA(nint hImc, nint lpLogfont);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmSetCompositionFontW", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmSetCompositionFontW(nint hImc, nint lpLogfont);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmConfigureIMEA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmConfigureIME(nint hKl, nint hWnd, uint dwMode, nint lpData);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmConfigureIMEA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmConfigureIMEA(nint hKl, nint hWnd, uint dwMode, nint lpData);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmConfigureIMEW", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmConfigureIMEW(nint hKl, nint hWnd, uint dwMode, nint lpData);

    [DllImport("imm32.dll", EntryPoint = "ImmEscapeA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern nint ImmEscape(nint hKl, nint hImc, uint uEscape, nint lpData);

    [DllImport("imm32.dll", EntryPoint = "ImmEscapeA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern nint ImmEscapeA(nint hKl, nint hImc, uint uEscape, nint lpData);

    [DllImport("imm32.dll", EntryPoint = "ImmEscapeW", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern nint ImmEscapeW(nint hKl, nint hImc, uint uEscape, nint lpData);

    [DllImport("imm32.dll", EntryPoint = "ImmGetConversionListA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmGetConversionList(nint hKl, nint hImc, nint lpSrc, nint lpDst, uint dwBufLen, uint uFlag);

    [DllImport("imm32.dll", EntryPoint = "ImmGetConversionListA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmGetConversionListA(nint hKl, nint hImc, nint lpSrc, nint lpDst, uint dwBufLen, uint uFlag);

    [DllImport("imm32.dll", EntryPoint = "ImmGetConversionListW", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmGetConversionListW(nint hKl, nint hImc, nint lpSrc, nint lpDst, uint dwBufLen, uint uFlag);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmNotifyIME", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmNotifyIME(nint hImc, uint dwAction, uint dwIndex, uint dwValue);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmGetStatusWindowPos", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmGetStatusWindowPos(nint hImc, out POINT lpPoint);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmSetStatusWindowPos", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmSetStatusWindowPos(nint hImc, ref POINT lpPoint);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmGetCompositionWindow", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmGetCompositionWindow(nint hImc, ref COMPOSITIONFORM lpCompForm);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmSetCompositionWindow", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmSetCompositionWindow(nint hImc, ref COMPOSITIONFORM lpCompForm);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmGetCandidateWindow", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmGetCandidateWindow(nint hImc, uint dwBufLen, ref CANDIDATEFORM lpCandidate);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmSetCandidateWindow", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmSetCandidateWindow(nint hImc, ref CANDIDATEFORM lpCandidate);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmIsUIMessageA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmIsUIMessage(nint hWnd, uint msg, nuint wParam, nint lParam);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmIsUIMessageA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmIsUIMessageA(nint hWnd, uint msg, nuint wParam, nint lParam);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmIsUIMessageW", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmIsUIMessageW(nint hWnd, uint msg, nuint wParam, nint lParam);

    [DllImport("imm32.dll", EntryPoint = "ImmGetVirtualKey", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmGetVirtualKey(nint hWnd);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmRegisterWordA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmRegisterWord(nint hKl, nint lpszReading, uint dwStyle, nint lpszRegister);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmRegisterWordA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmRegisterWordA(nint hKl, nint lpszReading, uint dwStyle, nint lpszRegister);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmRegisterWordW", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmRegisterWordW(nint hKl, nint lpszReading, uint dwStyle, nint lpszRegister);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmUnregisterWordA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmUnregisterWord(nint hKl, nint lpszReading, uint dwStyle, nint lpszUnregister);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmUnregisterWordA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmUnregisterWordA(nint hKl, nint lpszReading, uint dwStyle, nint lpszUnregister);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmUnregisterWordW", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmUnregisterWordW(nint hKl, nint lpszReading, uint dwStyle, nint lpszUnregister);

    [DllImport("imm32.dll", EntryPoint = "ImmGetRegisterWordStyleA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmGetRegisterWordStyle(nint hKl, uint nItem, nint lpStyleBuf);

    [DllImport("imm32.dll", EntryPoint = "ImmGetRegisterWordStyleA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmGetRegisterWordStyleA(nint hKl, uint nItem, nint lpStyleBuf);

    [DllImport("imm32.dll", EntryPoint = "ImmGetRegisterWordStyleW", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmGetRegisterWordStyleW(nint hKl, uint nItem, nint lpStyleBuf);

    [DllImport("imm32.dll", EntryPoint = "ImmEnumRegisterWordA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmEnumRegisterWord(nint hKl, RegisterWordEnumProcA lpfnEnumProc, nint lpszReading, uint dwStyle, nint lpszRegister, nint lpData);

    [DllImport("imm32.dll", EntryPoint = "ImmEnumRegisterWordA", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmEnumRegisterWordA(nint hKl, RegisterWordEnumProcA lpfnEnumProc, nint lpszReading, uint dwStyle, nint lpszRegister, nint lpData);

    [DllImport("imm32.dll", EntryPoint = "ImmEnumRegisterWordW", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern uint ImmEnumRegisterWordW(nint hKl, RegisterWordEnumProcW lpfnEnumProc, nint lpszReading, uint dwStyle, nint lpszRegister, nint lpData);

    [return: MarshalAs(UnmanagedType.Bool)]
    [DllImport("imm32.dll", EntryPoint = "ImmAssociateContextEx", ExactSpelling = true, CallingConvention = CallingConvention.Winapi)]
    public static extern bool ImmAssociateContextEx(nint hWnd, nint hImc, uint dwFlag);
}
