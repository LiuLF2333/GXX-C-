// BASS 2.4 API declarations ported from the original Delphi unit.
// The original unit loads an embedded bass.dll through BassDllFiles and DLLLoader. Those custom
// embedded-image dependencies are not included in this file; InitializeBassDLL loads bass.dll
// from the normal Windows native-library search path instead.
using System;
using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.ClientHge.Bass;

public static class Bass
{
    public const uint BASSVERSION = 0x204;
    public const string BASSVERSIONTEXT = "2.4";
    public const uint DW_ERROR = unchecked((uint)-1);
    public const long QW_ERROR = -1L;
    public const uint BASS_OK = 0;
    public const uint BASS_ERROR_MEM = 1;
    public const uint BASS_ERROR_FILEOPEN = 2;
    public const uint BASS_ERROR_DRIVER = 3;
    public const uint BASS_ERROR_BUFLOST = 4;
    public const uint BASS_ERROR_HANDLE = 5;
    public const uint BASS_ERROR_FORMAT = 6;
    public const uint BASS_ERROR_POSITION = 7;
    public const uint BASS_ERROR_INIT = 8;
    public const uint BASS_ERROR_START = 9;
    public const uint BASS_ERROR_ALREADY = 14;
    public const uint BASS_ERROR_NOCHAN = 18;
    public const uint BASS_ERROR_ILLTYPE = 19;
    public const uint BASS_ERROR_ILLPARAM = 20;
    public const uint BASS_ERROR_NO3D = 21;
    public const uint BASS_ERROR_NOEAX = 22;
    public const uint BASS_ERROR_DEVICE = 23;
    public const uint BASS_ERROR_NOPLAY = 24;
    public const uint BASS_ERROR_FREQ = 25;
    public const uint BASS_ERROR_NOTFILE = 27;
    public const uint BASS_ERROR_NOHW = 29;
    public const uint BASS_ERROR_EMPTY = 31;
    public const uint BASS_ERROR_NONET = 32;
    public const uint BASS_ERROR_CREATE = 33;
    public const uint BASS_ERROR_NOFX = 34;
    public const uint BASS_ERROR_NOTAVAIL = 37;
    public const uint BASS_ERROR_DECODE = 38;
    public const uint BASS_ERROR_DX = 39;
    public const uint BASS_ERROR_TIMEOUT = 40;
    public const uint BASS_ERROR_FILEFORM = 41;
    public const uint BASS_ERROR_SPEAKER = 42;
    public const uint BASS_ERROR_VERSION = 43;
    public const uint BASS_ERROR_CODEC = 44;
    public const uint BASS_ERROR_ENDED = 45;
    public const uint BASS_ERROR_BUSY = 46;
    public const int BASS_ERROR_UNKNOWN = -1;
    public const uint BASS_CONFIG_BUFFER = 0;
    public const uint BASS_CONFIG_UPDATEPERIOD = 1;
    public const uint BASS_CONFIG_GVOL_SAMPLE = 4;
    public const uint BASS_CONFIG_GVOL_STREAM = 5;
    public const uint BASS_CONFIG_GVOL_MUSIC = 6;
    public const uint BASS_CONFIG_CURVE_VOL = 7;
    public const uint BASS_CONFIG_CURVE_PAN = 8;
    public const uint BASS_CONFIG_FLOATDSP = 9;
    public const uint BASS_CONFIG_3DALGORITHM = 10;
    public const uint BASS_CONFIG_NET_TIMEOUT = 11;
    public const uint BASS_CONFIG_NET_BUFFER = 12;
    public const uint BASS_CONFIG_PAUSE_NOPLAY = 13;
    public const uint BASS_CONFIG_NET_PREBUF = 15;
    public const uint BASS_CONFIG_NET_PASSIVE = 18;
    public const uint BASS_CONFIG_REC_BUFFER = 19;
    public const uint BASS_CONFIG_NET_PLAYLIST = 21;
    public const uint BASS_CONFIG_MUSIC_VIRTUAL = 22;
    public const uint BASS_CONFIG_VERIFY = 23;
    public const uint BASS_CONFIG_UPDATETHREADS = 24;
    public const uint BASS_CONFIG_DEV_BUFFER = 27;
    public const uint BASS_CONFIG_DEV_DEFAULT = 36;
    public const uint BASS_CONFIG_NET_READTIMEOUT = 37;
    public const uint BASS_CONFIG_NET_AGENT = 16;
    public const uint BASS_CONFIG_NET_PROXY = 17;
    public const uint BASS_DEVICE_8BITS = 1;
    public const uint BASS_DEVICE_MONO = 2;
    public const uint BASS_DEVICE_3D = 4;
    public const uint BASS_DEVICE_LATENCY = 256;
    public const uint BASS_DEVICE_CPSPEAKERS = 1024;
    public const uint BASS_DEVICE_SPEAKERS = 2048;
    public const uint BASS_DEVICE_NOSPEAKER = 4096;
    public const uint BASS_OBJECT_DS = 1;
    public const uint BASS_OBJECT_DS3DL = 2;
    public const uint BASS_DEVICE_ENABLED = 1;
    public const uint BASS_DEVICE_DEFAULT = 2;
    public const uint BASS_DEVICE_INIT = 4;
    public const uint DSCAPS_CONTINUOUSRATE = 0x00000010;
    public const uint DSCAPS_EMULDRIVER = 0x00000020;
    public const uint DSCAPS_CERTIFIED = 0x00000040;
    public const uint DSCAPS_SECONDARYMONO = 0x00000100;
    public const uint DSCAPS_SECONDARYSTEREO = 0x00000200;
    public const uint DSCAPS_SECONDARY8BIT = 0x00000400;
    public const uint DSCAPS_SECONDARY16BIT = 0x00000800;
    public const uint DSCCAPS_EMULDRIVER = DSCAPS_EMULDRIVER;
    public const uint DSCCAPS_CERTIFIED = DSCAPS_CERTIFIED;
    public const uint WAVE_FORMAT_1M08 = 0x00000001;
    public const uint WAVE_FORMAT_1S08 = 0x00000002;
    public const uint WAVE_FORMAT_1M16 = 0x00000004;
    public const uint WAVE_FORMAT_1S16 = 0x00000008;
    public const uint WAVE_FORMAT_2M08 = 0x00000010;
    public const uint WAVE_FORMAT_2S08 = 0x00000020;
    public const uint WAVE_FORMAT_2M16 = 0x00000040;
    public const uint WAVE_FORMAT_2S16 = 0x00000080;
    public const uint WAVE_FORMAT_4M08 = 0x00000100;
    public const uint WAVE_FORMAT_4S08 = 0x00000200;
    public const uint WAVE_FORMAT_4M16 = 0x00000400;
    public const uint WAVE_FORMAT_4S16 = 0x00000800;
    public const uint BASS_SAMPLE_8BITS = 1;
    public const uint BASS_SAMPLE_FLOAT = 256;
    public const uint BASS_SAMPLE_MONO = 2;
    public const uint BASS_SAMPLE_LOOP = 4;
    public const uint BASS_SAMPLE_3D = 8;
    public const uint BASS_SAMPLE_SOFTWARE = 16;
    public const uint BASS_SAMPLE_MUTEMAX = 32;
    public const uint BASS_SAMPLE_VAM = 64;
    public const uint BASS_SAMPLE_FX = 128;
    public const uint BASS_SAMPLE_OVER_VOL = 0x10000;
    public const uint BASS_SAMPLE_OVER_POS = 0x20000;
    public const uint BASS_SAMPLE_OVER_DIST = 0x30000;
    public const uint BASS_STREAM_PRESCAN = 0x20000;
    public const uint BASS_MP3_SETPOS = BASS_STREAM_PRESCAN;
    public const uint BASS_STREAM_AUTOFREE = 0x40000;
    public const uint BASS_STREAM_RESTRATE = 0x80000;
    public const uint BASS_STREAM_BLOCK = 0x100000;
    public const uint BASS_STREAM_DECODE = 0x200000;
    public const uint BASS_STREAM_STATUS = 0x800000;
    public const uint BASS_MUSIC_FLOAT = BASS_SAMPLE_FLOAT;
    public const uint BASS_MUSIC_MONO = BASS_SAMPLE_MONO;
    public const uint BASS_MUSIC_LOOP = BASS_SAMPLE_LOOP;
    public const uint BASS_MUSIC_3D = BASS_SAMPLE_3D;
    public const uint BASS_MUSIC_FX = BASS_SAMPLE_FX;
    public const uint BASS_MUSIC_AUTOFREE = BASS_STREAM_AUTOFREE;
    public const uint BASS_MUSIC_DECODE = BASS_STREAM_DECODE;
    public const uint BASS_MUSIC_PRESCAN = BASS_STREAM_PRESCAN;
    public const uint BASS_MUSIC_CALCLEN = BASS_MUSIC_PRESCAN;
    public const uint BASS_MUSIC_RAMP = 0x200;
    public const uint BASS_MUSIC_RAMPS = 0x400;
    public const uint BASS_MUSIC_SURROUND = 0x800;
    public const uint BASS_MUSIC_SURROUND2 = 0x1000;
    public const uint BASS_MUSIC_FT2MOD = 0x2000;
    public const uint BASS_MUSIC_PT1MOD = 0x4000;
    public const uint BASS_MUSIC_NONINTER = 0x10000;
    public const uint BASS_MUSIC_SINCINTER = 0x800000;
    public const uint BASS_MUSIC_POSRESET = 0x8000;
    public const uint BASS_MUSIC_POSRESETEX = 0x400000;
    public const uint BASS_MUSIC_STOPBACK = 0x80000;
    public const uint BASS_MUSIC_NOSAMPLE = 0x100000;
    public const uint BASS_SPEAKER_FRONT = 0x1000000;
    public const uint BASS_SPEAKER_REAR = 0x2000000;
    public const uint BASS_SPEAKER_CENLFE = 0x3000000;
    public const uint BASS_SPEAKER_REAR2 = 0x4000000;
    public const uint BASS_SPEAKER_LEFT = 0x10000000;
    public const uint BASS_SPEAKER_RIGHT = 0x20000000;
    public const uint BASS_SPEAKER_FRONTLEFT = BASS_SPEAKER_FRONT | BASS_SPEAKER_LEFT;
    public const uint BASS_SPEAKER_FRONTRIGHT = BASS_SPEAKER_FRONT | BASS_SPEAKER_RIGHT;
    public const uint BASS_SPEAKER_REARLEFT = BASS_SPEAKER_REAR | BASS_SPEAKER_LEFT;
    public const uint BASS_SPEAKER_REARRIGHT = BASS_SPEAKER_REAR | BASS_SPEAKER_RIGHT;
    public const uint BASS_SPEAKER_CENTER = BASS_SPEAKER_CENLFE | BASS_SPEAKER_LEFT;
    public const uint BASS_SPEAKER_LFE = BASS_SPEAKER_CENLFE | BASS_SPEAKER_RIGHT;
    public const uint BASS_SPEAKER_REAR2LEFT = BASS_SPEAKER_REAR2 | BASS_SPEAKER_LEFT;
    public const uint BASS_SPEAKER_REAR2RIGHT = BASS_SPEAKER_REAR2 | BASS_SPEAKER_RIGHT;
    public const uint BASS_UNICODE = 0x80000000;
    public const uint BASS_RECORD_PAUSE = 0x8000;
    public const uint BASS_VAM_HARDWARE = 1;
    public const uint BASS_VAM_SOFTWARE = 2;
    public const uint BASS_VAM_TERM_TIME = 4;
    public const uint BASS_VAM_TERM_DIST = 8;
    public const uint BASS_VAM_TERM_PRIO = 16;
    public const uint BASS_CTYPE_SAMPLE = 1;
    public const uint BASS_CTYPE_RECORD = 2;
    public const uint BASS_CTYPE_STREAM = 0x10000;
    public const uint BASS_CTYPE_STREAM_OGG = 0x10002;
    public const uint BASS_CTYPE_STREAM_MP1 = 0x10003;
    public const uint BASS_CTYPE_STREAM_MP2 = 0x10004;
    public const uint BASS_CTYPE_STREAM_MP3 = 0x10005;
    public const uint BASS_CTYPE_STREAM_AIFF = 0x10006;
    public const uint BASS_CTYPE_STREAM_WAV = 0x40000;
    public const uint BASS_CTYPE_STREAM_WAV_PCM = 0x50001;
    public const uint BASS_CTYPE_STREAM_WAV_FLOAT = 0x50003;
    public const uint BASS_CTYPE_MUSIC_MOD = 0x20000;
    public const uint BASS_CTYPE_MUSIC_MTM = 0x20001;
    public const uint BASS_CTYPE_MUSIC_S3M = 0x20002;
    public const uint BASS_CTYPE_MUSIC_XM = 0x20003;
    public const uint BASS_CTYPE_MUSIC_IT = 0x20004;
    public const uint BASS_CTYPE_MUSIC_MO3 = 0x00100;
    public const uint BASS_3DMODE_NORMAL = 0;
    public const uint BASS_3DMODE_RELATIVE = 1;
    public const uint BASS_3DMODE_OFF = 2;
    public const uint BASS_3DALG_DEFAULT = 0;
    public const uint BASS_3DALG_OFF = 1;
    public const uint BASS_3DALG_FULL = 2;
    public const uint BASS_3DALG_LIGHT = 3;
    public const uint EAX_ENVIRONMENT_GENERIC = 0;
    public const uint EAX_ENVIRONMENT_PADDEDCELL = 1;
    public const uint EAX_ENVIRONMENT_ROOM = 2;
    public const uint EAX_ENVIRONMENT_BATHROOM = 3;
    public const uint EAX_ENVIRONMENT_LIVINGROOM = 4;
    public const uint EAX_ENVIRONMENT_STONEROOM = 5;
    public const uint EAX_ENVIRONMENT_AUDITORIUM = 6;
    public const uint EAX_ENVIRONMENT_CONCERTHALL = 7;
    public const uint EAX_ENVIRONMENT_CAVE = 8;
    public const uint EAX_ENVIRONMENT_ARENA = 9;
    public const uint EAX_ENVIRONMENT_HANGAR = 10;
    public const uint EAX_ENVIRONMENT_CARPETEDHALLWAY = 11;
    public const uint EAX_ENVIRONMENT_HALLWAY = 12;
    public const uint EAX_ENVIRONMENT_STONECORRIDOR = 13;
    public const uint EAX_ENVIRONMENT_ALLEY = 14;
    public const uint EAX_ENVIRONMENT_FOREST = 15;
    public const uint EAX_ENVIRONMENT_CITY = 16;
    public const uint EAX_ENVIRONMENT_MOUNTAINS = 17;
    public const uint EAX_ENVIRONMENT_QUARRY = 18;
    public const uint EAX_ENVIRONMENT_PLAIN = 19;
    public const uint EAX_ENVIRONMENT_PARKINGLOT = 20;
    public const uint EAX_ENVIRONMENT_SEWERPIPE = 21;
    public const uint EAX_ENVIRONMENT_UNDERWATER = 22;
    public const uint EAX_ENVIRONMENT_DRUGGED = 23;
    public const uint EAX_ENVIRONMENT_DIZZY = 24;
    public const uint EAX_ENVIRONMENT_PSYCHOTIC = 25;
    public const uint EAX_ENVIRONMENT_COUNT = 26;
    public const uint BASS_STREAMPROC_END = 0x80000000;
    public const uint STREAMFILE_NOBUFFER = 0;
    public const uint STREAMFILE_BUFFER = 1;
    public const uint STREAMFILE_BUFFERPUSH = 2;
    public const uint BASS_FILEDATA_END = 0;
    public const uint BASS_FILEPOS_CURRENT = 0;
    public const uint BASS_FILEPOS_DECODE = BASS_FILEPOS_CURRENT;
    public const uint BASS_FILEPOS_DOWNLOAD = 1;
    public const uint BASS_FILEPOS_END = 2;
    public const uint BASS_FILEPOS_START = 3;
    public const uint BASS_FILEPOS_CONNECTED = 4;
    public const uint BASS_FILEPOS_BUFFER = 5;
    public const uint BASS_SYNC_POS = 0;
    public const uint BASS_SYNC_END = 2;
    public const uint BASS_SYNC_META = 4;
    public const uint BASS_SYNC_SLIDE = 5;
    public const uint BASS_SYNC_STALL = 6;
    public const uint BASS_SYNC_DOWNLOAD = 7;
    public const uint BASS_SYNC_FREE = 8;
    public const uint BASS_SYNC_SETPOS = 11;
    public const uint BASS_SYNC_MUSICPOS = 10;
    public const uint BASS_SYNC_MUSICINST = 1;
    public const uint BASS_SYNC_MUSICFX = 3;
    public const uint BASS_SYNC_OGG_CHANGE = 12;
    public const uint BASS_SYNC_MIXTIME = 0x40000000;
    public const uint BASS_SYNC_ONETIME = 0x80000000;
    public const uint BASS_ACTIVE_STOPPED = 0;
    public const uint BASS_ACTIVE_PLAYING = 1;
    public const uint BASS_ACTIVE_STALLED = 2;
    public const uint BASS_ACTIVE_PAUSED = 3;
    public const uint BASS_ATTRIB_FREQ = 1;
    public const uint BASS_ATTRIB_VOL = 2;
    public const uint BASS_ATTRIB_PAN = 3;
    public const uint BASS_ATTRIB_EAXMIX = 4;
    public const uint BASS_ATTRIB_NOBUFFER = 5;
    public const uint BASS_ATTRIB_MUSIC_AMPLIFY = 0x100;
    public const uint BASS_ATTRIB_MUSIC_PANSEP = 0x101;
    public const uint BASS_ATTRIB_MUSIC_PSCALER = 0x102;
    public const uint BASS_ATTRIB_MUSIC_BPM = 0x103;
    public const uint BASS_ATTRIB_MUSIC_SPEED = 0x104;
    public const uint BASS_ATTRIB_MUSIC_VOL_GLOBAL = 0x105;
    public const uint BASS_ATTRIB_MUSIC_VOL_CHAN = 0x200;
    public const uint BASS_ATTRIB_MUSIC_VOL_INST = 0x300;
    public const uint BASS_DATA_AVAILABLE = 0;
    public const uint BASS_DATA_FLOAT = 0x40000000;
    public const uint BASS_DATA_FFT256 = 0x80000000;
    public const uint BASS_DATA_FFT512 = 0x80000001;
    public const uint BASS_DATA_FFT1024 = 0x80000002;
    public const uint BASS_DATA_FFT2048 = 0x80000003;
    public const uint BASS_DATA_FFT4096 = 0x80000004;
    public const uint BASS_DATA_FFT8192 = 0x80000005;
    public const uint BASS_DATA_FFT16384 = 0x80000006;
    public const uint BASS_DATA_FFT_INDIVIDUAL = 0x10;
    public const uint BASS_DATA_FFT_NOWINDOW = 0x20;
    public const uint BASS_DATA_FFT_REMOVEDC = 0x40;
    public const uint BASS_TAG_ID3 = 0;
    public const uint BASS_TAG_ID3V2 = 1;
    public const uint BASS_TAG_OGG = 2;
    public const uint BASS_TAG_HTTP = 3;
    public const uint BASS_TAG_ICY = 4;
    public const uint BASS_TAG_META = 5;
    public const uint BASS_TAG_APE = 6;
    public const uint BASS_TAG_VENDOR = 9;
    public const uint BASS_TAG_LYRICS3 = 10;
    public const uint BASS_TAG_RIFF_INFO = 0x100;
    public const uint BASS_TAG_RIFF_BEXT = 0x101;
    public const uint BASS_TAG_RIFF_CART = 0x102;
    public const uint BASS_TAG_RIFF_DISP = 0x103;
    public const uint BASS_TAG_APE_BINARY = 0x1000;
    public const uint BASS_TAG_MUSIC_NAME = 0x10000;
    public const uint BASS_TAG_MUSIC_MESSAGE = 0x10001;
    public const uint BASS_TAG_MUSIC_ORDERS = 0x10002;
    public const uint BASS_TAG_MUSIC_INST = 0x10100;
    public const uint BASS_TAG_MUSIC_SAMPLE = 0x10300;
    public const uint BASS_POS_BYTE = 0;
    public const uint BASS_POS_MUSIC_ORDER = 1;
    public const uint BASS_POS_DECODE = 0x10000000;
    public const uint BASS_POS_DECODETO = 0x20000000;
    public const uint BASS_INPUT_OFF = 0x10000;
    public const uint BASS_INPUT_ON = 0x20000;
    public const uint BASS_INPUT_TYPE_MASK = 0xFF000000;
    public const uint BASS_INPUT_TYPE_UNDEF = 0x00000000;
    public const uint BASS_INPUT_TYPE_DIGITAL = 0x01000000;
    public const uint BASS_INPUT_TYPE_LINE = 0x02000000;
    public const uint BASS_INPUT_TYPE_MIC = 0x03000000;
    public const uint BASS_INPUT_TYPE_SYNTH = 0x04000000;
    public const uint BASS_INPUT_TYPE_CD = 0x05000000;
    public const uint BASS_INPUT_TYPE_PHONE = 0x06000000;
    public const uint BASS_INPUT_TYPE_SPEAKER = 0x07000000;
    public const uint BASS_INPUT_TYPE_WAVE = 0x08000000;
    public const uint BASS_INPUT_TYPE_AUX = 0x09000000;
    public const uint BASS_INPUT_TYPE_ANALOG = 0x0A000000;
    public const uint BASS_FX_DX8_CHORUS = 0;
    public const uint BASS_FX_DX8_COMPRESSOR = 1;
    public const uint BASS_FX_DX8_DISTORTION = 2;
    public const uint BASS_FX_DX8_ECHO = 3;
    public const uint BASS_FX_DX8_FLANGER = 4;
    public const uint BASS_FX_DX8_GARGLE = 5;
    public const uint BASS_FX_DX8_I3DL2REVERB = 6;
    public const uint BASS_FX_DX8_PARAMEQ = 7;
    public const uint BASS_FX_DX8_REVERB = 8;
    public const uint BASS_DX8_PHASE_NEG_180 = 0;
    public const uint BASS_DX8_PHASE_NEG_90 = 1;
    public const uint BASS_DX8_PHASE_ZERO = 2;
    public const uint BASS_DX8_PHASE_90 = 3;
    public const uint BASS_DX8_PHASE_180 = 4;
    public static readonly IntPtr STREAMPROC_DUMMY = IntPtr.Zero;
    public static readonly IntPtr STREAMPROC_PUSH = new(-1);


    [StructLayout(LayoutKind.Sequential)]
    public struct BASS_DEVICEINFO { public IntPtr name; public IntPtr driver; public uint flags; }

    [StructLayout(LayoutKind.Sequential)]
    public struct BASS_INFO
    {
        public uint flags, hwsize, hwfree, freesam, free3d, minrate, maxrate;
        [MarshalAs(UnmanagedType.Bool)] public bool eax;
        public uint minbuf, dsver, latency, initflags, speakers, freq;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BASS_RECORDINFO
    {
        public uint flags, formats, inputs;
        [MarshalAs(UnmanagedType.Bool)] public bool singlein;
        public uint freq;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BASS_SAMPLE
    {
        public uint freq;
        public float volume, pan;
        public uint flags, length, max, origres, chans, mingap, mode3d;
        public float mindist, maxdist;
        public uint iangle, oangle;
        public float outvol;
        public uint vam, priority;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BASS_CHANNELINFO
    {
        public uint freq, chans, flags, ctype, origres, plugin, sample;
        public IntPtr filename;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BASS_PLUGINFORM { public uint ctype; public IntPtr name; public IntPtr exts; }
    [StructLayout(LayoutKind.Sequential)]
    public struct BASS_PLUGININFO { public uint version, formatc; public IntPtr formats; }
    [StructLayout(LayoutKind.Sequential)]
    public struct BASS_3DVECTOR { public float x, y, z; }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void FILECLOSEPROC(IntPtr user);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate long FILELENPROC(IntPtr user);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate uint FILEREADPROC(IntPtr buffer, uint length, IntPtr user);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)] public delegate bool FILESEEKPROC(long offset, IntPtr user);
    [StructLayout(LayoutKind.Sequential)] public struct BASS_FILEPROCS { public FILECLOSEPROC? close; public FILELENPROC? length; public FILEREADPROC? read; public FILESEEKPROC? seek; }

    [StructLayout(LayoutKind.Sequential)]
    public struct TAG_ID3
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst=3)] public byte[] id;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst=30)] public byte[] title;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst=30)] public byte[] artist;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst=30)] public byte[] album;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst=4)] public byte[] year;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst=30)] public byte[] comment;
        public byte genre;
    }
    [StructLayout(LayoutKind.Sequential)] public struct TAG_APE_BINARY { public IntPtr key, data; public uint length; }

    // TAG_BEXT has a variable-length coding history tail in Delphi; callers should marshal its fixed header from native memory.
    [StructLayout(LayoutKind.Sequential, Pack=1)]
    public struct TAG_BEXT
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst=256)] public byte[] Description;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst=32)] public byte[] Originator;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst=32)] public byte[] OriginatorReference;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst=10)] public byte[] OriginationDate;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst=8)] public byte[] OriginationTime;
        public ulong TimeReference;
        public ushort Version;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst=64)] public byte[] UMID;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst=190)] public byte[] Reserved;
        public IntPtr CodingHistory;
    }

    [StructLayout(LayoutKind.Sequential)] public struct BASS_DX8_CHORUS { public float fWetDryMix, fDepth, fFeedback, fFrequency; public uint lWaveform; public float fDelay; public uint lPhase; }
    [StructLayout(LayoutKind.Sequential)] public struct BASS_DX8_COMPRESSOR { public float fGain, fAttack, fRelease, fThreshold, fRatio, fPredelay; }
    [StructLayout(LayoutKind.Sequential)] public struct BASS_DX8_DISTORTION { public float fGain, fEdge, fPostEQCenterFrequency, fPostEQBandwidth, fPreLowpassCutoff; }
    [StructLayout(LayoutKind.Sequential)] public struct BASS_DX8_ECHO { public float fWetDryMix, fFeedback, fLeftDelay, fRightDelay; [MarshalAs(UnmanagedType.Bool)] public bool lPanDelay; }
    [StructLayout(LayoutKind.Sequential)] public struct BASS_DX8_FLANGER { public float fWetDryMix, fDepth, fFeedback, fFrequency; public uint lWaveform; public float fDelay; public uint lPhase; }
    [StructLayout(LayoutKind.Sequential)] public struct BASS_DX8_GARGLE { public uint dwRateHz, dwWaveShape; }
    [StructLayout(LayoutKind.Sequential)] public struct BASS_DX8_I3DL2REVERB { public int lRoom, lRoomHF; public float flRoomRolloffFactor, flDecayTime, flDecayHFRatio; public int lReflections; public float flReflectionsDelay; public int lReverb; public float flReverbDelay, flDiffusion, flDensity, flHFReference; }
    [StructLayout(LayoutKind.Sequential)] public struct BASS_DX8_PARAMEQ { public float fCenter, fBandwidth, fGain; }
    [StructLayout(LayoutKind.Sequential)] public struct BASS_DX8_REVERB { public float fInGain, fReverbMix, fReverbTime, fHighFreqRTRatio; }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate uint STREAMPROC(uint handle, IntPtr buffer, uint length, IntPtr user);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void DOWNLOADPROC(IntPtr buffer, uint length, IntPtr user);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void SYNCPROC(uint handle, uint channel, uint data, IntPtr user);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void DSPPROC(uint handle, uint channel, IntPtr buffer, uint length, IntPtr user);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)] public delegate bool RECORDPROC(uint handle, IntPtr buffer, uint length, IntPtr user);

    private static IntPtr _bassHandle;
    public static IntPtr BassHandle => _bassHandle;
    public static bool InitializeBassDLLOK { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_SetConfigDelegate(uint option, uint value);
    public static BASS_SetConfigDelegate? BASS_SetConfig { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_GetConfigDelegate(uint option);
    public static BASS_GetConfigDelegate? BASS_GetConfig { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_SetConfigPtrDelegate(uint option, IntPtr value);
    public static BASS_SetConfigPtrDelegate? BASS_SetConfigPtr { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate IntPtr BASS_GetConfigPtrDelegate(uint option);
    public static BASS_GetConfigPtrDelegate? BASS_GetConfigPtr { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_GetVersionDelegate();
    public static BASS_GetVersionDelegate? BASS_GetVersion { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate int BASS_ErrorGetCodeDelegate();
    public static BASS_ErrorGetCodeDelegate? BASS_ErrorGetCode { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_GetDeviceInfoDelegate(uint device, out BASS_DEVICEINFO info);
    public static BASS_GetDeviceInfoDelegate? BASS_GetDeviceInfo { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_InitDelegate(int device, uint freq, uint flags, IntPtr win, IntPtr clsid);
    public static BASS_InitDelegate? BASS_Init { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_SetDeviceDelegate(uint device);
    public static BASS_SetDeviceDelegate? BASS_SetDevice { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_GetDeviceDelegate();
    public static BASS_GetDeviceDelegate? BASS_GetDevice { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_FreeDelegate();
    public static BASS_FreeDelegate? BASS_Free { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate IntPtr BASS_GetDSoundObjectDelegate(uint obj);
    public static BASS_GetDSoundObjectDelegate? BASS_GetDSoundObject { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_GetInfoDelegate(out BASS_INFO info);
    public static BASS_GetInfoDelegate? BASS_GetInfo { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_UpdateDelegate(uint length);
    public static BASS_UpdateDelegate? BASS_Update { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate float BASS_GetCPUDelegate();
    public static BASS_GetCPUDelegate? BASS_GetCPU { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_StartDelegate();
    public static BASS_StartDelegate? BASS_Start { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_StopDelegate();
    public static BASS_StopDelegate? BASS_Stop { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_PauseDelegate();
    public static BASS_PauseDelegate? BASS_Pause { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_SetVolumeDelegate(float volume);
    public static BASS_SetVolumeDelegate? BASS_SetVolume { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate float BASS_GetVolumeDelegate();
    public static BASS_GetVolumeDelegate? BASS_GetVolume { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_PluginLoadDelegate(IntPtr filename, uint flags);
    public static BASS_PluginLoadDelegate? BASS_PluginLoad { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_PluginFreeDelegate(uint handle);
    public static BASS_PluginFreeDelegate? BASS_PluginFree { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate IntPtr BASS_PluginGetInfoDelegate(uint handle);
    public static BASS_PluginGetInfoDelegate? BASS_PluginGetInfo { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_Set3DFactorsDelegate(float distf, float rollf, float doppf);
    public static BASS_Set3DFactorsDelegate? BASS_Set3DFactors { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_Get3DFactorsDelegate(out float distf, out float rollf, out float doppf);
    public static BASS_Get3DFactorsDelegate? BASS_Get3DFactors { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_Set3DPositionDelegate(out BASS_3DVECTOR pos, out BASS_3DVECTOR vel, out BASS_3DVECTOR front, out BASS_3DVECTOR top);
    public static BASS_Set3DPositionDelegate? BASS_Set3DPosition { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_Get3DPositionDelegate(out BASS_3DVECTOR pos, out BASS_3DVECTOR vel, out BASS_3DVECTOR front, out BASS_3DVECTOR top);
    public static BASS_Get3DPositionDelegate? BASS_Get3DPosition { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate void BASS_Apply3DDelegate();
    public static BASS_Apply3DDelegate? BASS_Apply3D { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_SetEAXParametersDelegate(int env, float vol, float decay, float damp);
    public static BASS_SetEAXParametersDelegate? BASS_SetEAXParameters { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_GetEAXParametersDelegate(out uint env, out float vol, out float decay, out float damp);
    public static BASS_GetEAXParametersDelegate? BASS_GetEAXParameters { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_MusicLoadDelegate(bool mem, IntPtr f, long offset, uint length, uint flags, uint freq);
    public static BASS_MusicLoadDelegate? BASS_MusicLoad { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_MusicFreeDelegate(uint handle);
    public static BASS_MusicFreeDelegate? BASS_MusicFree { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_SampleLoadDelegate(bool mem, IntPtr f, long offset, uint length, uint max, uint flags);
    public static BASS_SampleLoadDelegate? BASS_SampleLoad { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_SampleCreateDelegate(uint length, uint freq, uint chans, uint max, uint flags);
    public static BASS_SampleCreateDelegate? BASS_SampleCreate { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_SampleFreeDelegate(uint handle);
    public static BASS_SampleFreeDelegate? BASS_SampleFree { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_SampleSetDataDelegate(uint handle, IntPtr buffer);
    public static BASS_SampleSetDataDelegate? BASS_SampleSetData { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_SampleGetDataDelegate(uint handle, IntPtr buffer);
    public static BASS_SampleGetDataDelegate? BASS_SampleGetData { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_SampleGetInfoDelegate(uint handle, out BASS_SAMPLE info);
    public static BASS_SampleGetInfoDelegate? BASS_SampleGetInfo { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_SampleSetInfoDelegate(uint handle, out BASS_SAMPLE info);
    public static BASS_SampleSetInfoDelegate? BASS_SampleSetInfo { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_SampleGetChannelDelegate(uint handle, bool onlynew);
    public static BASS_SampleGetChannelDelegate? BASS_SampleGetChannel { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_SampleGetChannelsDelegate(uint handle, IntPtr channels);
    public static BASS_SampleGetChannelsDelegate? BASS_SampleGetChannels { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_SampleStopDelegate(uint handle);
    public static BASS_SampleStopDelegate? BASS_SampleStop { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_StreamCreateDelegate(uint freq, uint chans, uint flags, STREAMPROC? proc, IntPtr user);
    public static BASS_StreamCreateDelegate? BASS_StreamCreate { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_StreamCreateFileDelegate(bool mem, IntPtr f, long offset, long length, uint flags);
    public static BASS_StreamCreateFileDelegate? BASS_StreamCreateFile { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_StreamCreateURLDelegate(IntPtr url, uint offset, uint flags, DOWNLOADPROC? proc, IntPtr user);
    public static BASS_StreamCreateURLDelegate? BASS_StreamCreateURL { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_StreamCreateFileUserDelegate(uint system, uint flags, out BASS_FILEPROCS procs, IntPtr user);
    public static BASS_StreamCreateFileUserDelegate? BASS_StreamCreateFileUser { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_StreamFreeDelegate(uint handle);
    public static BASS_StreamFreeDelegate? BASS_StreamFree { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate long BASS_StreamGetFilePositionDelegate(uint handle, uint mode);
    public static BASS_StreamGetFilePositionDelegate? BASS_StreamGetFilePosition { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_StreamPutDataDelegate(uint handle, IntPtr buffer, uint length);
    public static BASS_StreamPutDataDelegate? BASS_StreamPutData { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_StreamPutFileDataDelegate(uint handle, IntPtr buffer, uint length);
    public static BASS_StreamPutFileDataDelegate? BASS_StreamPutFileData { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_RecordGetDeviceInfoDelegate(uint device, out BASS_DEVICEINFO info);
    public static BASS_RecordGetDeviceInfoDelegate? BASS_RecordGetDeviceInfo { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_RecordInitDelegate(int device);
    public static BASS_RecordInitDelegate? BASS_RecordInit { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_RecordSetDeviceDelegate(uint device);
    public static BASS_RecordSetDeviceDelegate? BASS_RecordSetDevice { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_RecordGetDeviceDelegate();
    public static BASS_RecordGetDeviceDelegate? BASS_RecordGetDevice { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_RecordFreeDelegate();
    public static BASS_RecordFreeDelegate? BASS_RecordFree { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_RecordGetInfoDelegate(out BASS_RECORDINFO info);
    public static BASS_RecordGetInfoDelegate? BASS_RecordGetInfo { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate IntPtr BASS_RecordGetInputNameDelegate(int input);
    public static BASS_RecordGetInputNameDelegate? BASS_RecordGetInputName { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_RecordSetInputDelegate(int input, uint flags, float volume);
    public static BASS_RecordSetInputDelegate? BASS_RecordSetInput { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_RecordGetInputDelegate(int input, out float volume);
    public static BASS_RecordGetInputDelegate? BASS_RecordGetInput { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_RecordStartDelegate(uint freq, uint chans, uint flags, RECORDPROC? proc, IntPtr user);
    public static BASS_RecordStartDelegate? BASS_RecordStart { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate double BASS_ChannelBytes2SecondsDelegate(uint handle, long pos);
    public static BASS_ChannelBytes2SecondsDelegate? BASS_ChannelBytes2Seconds { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate long BASS_ChannelSeconds2BytesDelegate(uint handle, double pos);
    public static BASS_ChannelSeconds2BytesDelegate? BASS_ChannelSeconds2Bytes { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_ChannelGetDeviceDelegate(uint handle);
    public static BASS_ChannelGetDeviceDelegate? BASS_ChannelGetDevice { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_ChannelSetDeviceDelegate(uint handle, uint device);
    public static BASS_ChannelSetDeviceDelegate? BASS_ChannelSetDevice { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_ChannelIsActiveDelegate(uint handle);
    public static BASS_ChannelIsActiveDelegate? BASS_ChannelIsActive { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_ChannelGetInfoDelegate(uint handle, out BASS_CHANNELINFO info);
    public static BASS_ChannelGetInfoDelegate? BASS_ChannelGetInfo { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate IntPtr BASS_ChannelGetTagsDelegate(uint handle, uint tags);
    public static BASS_ChannelGetTagsDelegate? BASS_ChannelGetTags { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_ChannelFlagsDelegate(uint handle, uint flags, uint mask);
    public static BASS_ChannelFlagsDelegate? BASS_ChannelFlags { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_ChannelUpdateDelegate(uint handle, uint length);
    public static BASS_ChannelUpdateDelegate? BASS_ChannelUpdate { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_ChannelLockDelegate(uint handle, bool lockValue);
    public static BASS_ChannelLockDelegate? BASS_ChannelLock { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_ChannelPlayDelegate(uint handle, bool restart);
    public static BASS_ChannelPlayDelegate? BASS_ChannelPlay { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_ChannelStopDelegate(uint handle);
    public static BASS_ChannelStopDelegate? BASS_ChannelStop { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_ChannelPauseDelegate(uint handle);
    public static BASS_ChannelPauseDelegate? BASS_ChannelPause { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_ChannelSetAttributeDelegate(uint handle, uint attrib, float value);
    public static BASS_ChannelSetAttributeDelegate? BASS_ChannelSetAttribute { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_ChannelGetAttributeDelegate(uint handle, uint attrib, out float value);
    public static BASS_ChannelGetAttributeDelegate? BASS_ChannelGetAttribute { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_ChannelSlideAttributeDelegate(uint handle, uint attrib, float value, uint time);
    public static BASS_ChannelSlideAttributeDelegate? BASS_ChannelSlideAttribute { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_ChannelIsSlidingDelegate(uint handle, uint attrib);
    public static BASS_ChannelIsSlidingDelegate? BASS_ChannelIsSliding { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_ChannelSet3DAttributesDelegate(uint handle, int mode, float min, float max, int iangle, int oangle, int outvol);
    public static BASS_ChannelSet3DAttributesDelegate? BASS_ChannelSet3DAttributes { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_ChannelGet3DAttributesDelegate(uint handle, out uint mode, out float min, out float max, out uint iangle, out uint oangle, out uint outvol);
    public static BASS_ChannelGet3DAttributesDelegate? BASS_ChannelGet3DAttributes { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_ChannelSet3DPositionDelegate(uint handle, out BASS_3DVECTOR pos, out BASS_3DVECTOR orient, out BASS_3DVECTOR vel);
    public static BASS_ChannelSet3DPositionDelegate? BASS_ChannelSet3DPosition { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_ChannelGet3DPositionDelegate(uint handle, out BASS_3DVECTOR pos, out BASS_3DVECTOR orient, out BASS_3DVECTOR vel);
    public static BASS_ChannelGet3DPositionDelegate? BASS_ChannelGet3DPosition { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate long BASS_ChannelGetLengthDelegate(uint handle, uint mode);
    public static BASS_ChannelGetLengthDelegate? BASS_ChannelGetLength { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_ChannelSetPositionDelegate(uint handle, long pos, uint mode);
    public static BASS_ChannelSetPositionDelegate? BASS_ChannelSetPosition { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate long BASS_ChannelGetPositionDelegate(uint handle, uint mode);
    public static BASS_ChannelGetPositionDelegate? BASS_ChannelGetPosition { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_ChannelGetLevelDelegate(uint handle);
    public static BASS_ChannelGetLevelDelegate? BASS_ChannelGetLevel { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_ChannelGetDataDelegate(uint handle, IntPtr buffer, uint length);
    public static BASS_ChannelGetDataDelegate? BASS_ChannelGetData { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_ChannelSetSyncDelegate(uint handle, uint type_, long param, SYNCPROC? proc, IntPtr user);
    public static BASS_ChannelSetSyncDelegate? BASS_ChannelSetSync { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_ChannelRemoveSyncDelegate(uint handle, uint sync);
    public static BASS_ChannelRemoveSyncDelegate? BASS_ChannelRemoveSync { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_ChannelSetDSPDelegate(uint handle, DSPPROC? proc, IntPtr user, int priority);
    public static BASS_ChannelSetDSPDelegate? BASS_ChannelSetDSP { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_ChannelRemoveDSPDelegate(uint handle, uint dsp);
    public static BASS_ChannelRemoveDSPDelegate? BASS_ChannelRemoveDSP { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_ChannelSetLinkDelegate(uint handle, uint chan);
    public static BASS_ChannelSetLinkDelegate? BASS_ChannelSetLink { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_ChannelRemoveLinkDelegate(uint handle, uint chan);
    public static BASS_ChannelRemoveLinkDelegate? BASS_ChannelRemoveLink { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]  public delegate uint BASS_ChannelSetFXDelegate(uint handle, uint type_, int priority);
    public static BASS_ChannelSetFXDelegate? BASS_ChannelSetFX { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_ChannelRemoveFXDelegate(uint handle, uint fx);
    public static BASS_ChannelRemoveFXDelegate? BASS_ChannelRemoveFX { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_FXSetParametersDelegate(uint handle, IntPtr par);
    public static BASS_FXSetParametersDelegate? BASS_FXSetParameters { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_FXGetParametersDelegate(uint handle, IntPtr par);
    public static BASS_FXGetParametersDelegate? BASS_FXGetParameters { get; private set; }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] [return: MarshalAs(UnmanagedType.Bool)]  public delegate bool BASS_FXResetDelegate(uint handle);
    public static BASS_FXResetDelegate? BASS_FXReset { get; private set; }

    private static T Load<T>(string exportName) where T : Delegate
    {
        if (!NativeLibrary.TryGetExport(_bassHandle, exportName, out var address))
            throw new EntryPointNotFoundException($"BASS export '{exportName}' was not found.");
        return Marshal.GetDelegateForFunctionPointer<T>(address);
    }

    /// <summary>Load bass.dll and resolve the BASS 2.4 API exports.</summary>
    public static bool InitializeBassDLL()
    {
        if (_bassHandle != IntPtr.Zero) return true;
        try
        {
            _bassHandle = NativeLibrary.Load("bass.dll");
            BASS_SetConfig = Load<BASS_SetConfigDelegate>("BASS_SetConfig");
            BASS_GetConfig = Load<BASS_GetConfigDelegate>("BASS_GetConfig");
            BASS_SetConfigPtr = Load<BASS_SetConfigPtrDelegate>("BASS_SetConfigPtr");
            BASS_GetConfigPtr = Load<BASS_GetConfigPtrDelegate>("BASS_GetConfigPtr");
            BASS_GetVersion = Load<BASS_GetVersionDelegate>("BASS_GetVersion");
            BASS_ErrorGetCode = Load<BASS_ErrorGetCodeDelegate>("BASS_ErrorGetCode");
            BASS_GetDeviceInfo = Load<BASS_GetDeviceInfoDelegate>("BASS_GetDeviceInfo");
            BASS_Init = Load<BASS_InitDelegate>("BASS_Init");
            BASS_SetDevice = Load<BASS_SetDeviceDelegate>("BASS_SetDevice");
            BASS_GetDevice = Load<BASS_GetDeviceDelegate>("BASS_GetDevice");
            BASS_Free = Load<BASS_FreeDelegate>("BASS_Free");
            BASS_GetDSoundObject = Load<BASS_GetDSoundObjectDelegate>("BASS_GetDSoundObject");
            BASS_GetInfo = Load<BASS_GetInfoDelegate>("BASS_GetInfo");
            BASS_Update = Load<BASS_UpdateDelegate>("BASS_Update");
            BASS_GetCPU = Load<BASS_GetCPUDelegate>("BASS_GetCPU");
            BASS_Start = Load<BASS_StartDelegate>("BASS_Start");
            BASS_Stop = Load<BASS_StopDelegate>("BASS_Stop");
            BASS_Pause = Load<BASS_PauseDelegate>("BASS_Pause");
            BASS_SetVolume = Load<BASS_SetVolumeDelegate>("BASS_SetVolume");
            BASS_GetVolume = Load<BASS_GetVolumeDelegate>("BASS_GetVolume");
            BASS_PluginLoad = Load<BASS_PluginLoadDelegate>("BASS_PluginLoad");
            BASS_PluginFree = Load<BASS_PluginFreeDelegate>("BASS_PluginFree");
            BASS_PluginGetInfo = Load<BASS_PluginGetInfoDelegate>("BASS_PluginGetInfo");
            BASS_Set3DFactors = Load<BASS_Set3DFactorsDelegate>("BASS_Set3DFactors");
            BASS_Get3DFactors = Load<BASS_Get3DFactorsDelegate>("BASS_Get3DFactors");
            BASS_Set3DPosition = Load<BASS_Set3DPositionDelegate>("BASS_Set3DPosition");
            BASS_Get3DPosition = Load<BASS_Get3DPositionDelegate>("BASS_Get3DPosition");
            BASS_Apply3D = Load<BASS_Apply3DDelegate>("BASS_Apply3D");
            BASS_SetEAXParameters = Load<BASS_SetEAXParametersDelegate>("BASS_SetEAXParameters");
            BASS_GetEAXParameters = Load<BASS_GetEAXParametersDelegate>("BASS_GetEAXParameters");
            BASS_MusicLoad = Load<BASS_MusicLoadDelegate>("BASS_MusicLoad");
            BASS_MusicFree = Load<BASS_MusicFreeDelegate>("BASS_MusicFree");
            BASS_SampleLoad = Load<BASS_SampleLoadDelegate>("BASS_SampleLoad");
            BASS_SampleCreate = Load<BASS_SampleCreateDelegate>("BASS_SampleCreate");
            BASS_SampleFree = Load<BASS_SampleFreeDelegate>("BASS_SampleFree");
            BASS_SampleSetData = Load<BASS_SampleSetDataDelegate>("BASS_SampleSetData");
            BASS_SampleGetData = Load<BASS_SampleGetDataDelegate>("BASS_SampleGetData");
            BASS_SampleGetInfo = Load<BASS_SampleGetInfoDelegate>("BASS_SampleGetInfo");
            BASS_SampleSetInfo = Load<BASS_SampleSetInfoDelegate>("BASS_SampleSetInfo");
            BASS_SampleGetChannel = Load<BASS_SampleGetChannelDelegate>("BASS_SampleGetChannel");
            BASS_SampleGetChannels = Load<BASS_SampleGetChannelsDelegate>("BASS_SampleGetChannels");
            BASS_SampleStop = Load<BASS_SampleStopDelegate>("BASS_SampleStop");
            BASS_StreamCreate = Load<BASS_StreamCreateDelegate>("BASS_StreamCreate");
            BASS_StreamCreateFile = Load<BASS_StreamCreateFileDelegate>("BASS_StreamCreateFile");
            BASS_StreamCreateURL = Load<BASS_StreamCreateURLDelegate>("BASS_StreamCreateURL");
            BASS_StreamCreateFileUser = Load<BASS_StreamCreateFileUserDelegate>("BASS_StreamCreateFileUser");
            BASS_StreamFree = Load<BASS_StreamFreeDelegate>("BASS_StreamFree");
            BASS_StreamGetFilePosition = Load<BASS_StreamGetFilePositionDelegate>("BASS_StreamGetFilePosition");
            BASS_StreamPutData = Load<BASS_StreamPutDataDelegate>("BASS_StreamPutData");
            BASS_StreamPutFileData = Load<BASS_StreamPutFileDataDelegate>("BASS_StreamPutFileData");
            BASS_RecordGetDeviceInfo = Load<BASS_RecordGetDeviceInfoDelegate>("BASS_RecordGetDeviceInfo");
            BASS_RecordInit = Load<BASS_RecordInitDelegate>("BASS_RecordInit");
            BASS_RecordSetDevice = Load<BASS_RecordSetDeviceDelegate>("BASS_RecordSetDevice");
            BASS_RecordGetDevice = Load<BASS_RecordGetDeviceDelegate>("BASS_RecordGetDevice");
            BASS_RecordFree = Load<BASS_RecordFreeDelegate>("BASS_RecordFree");
            BASS_RecordGetInfo = Load<BASS_RecordGetInfoDelegate>("BASS_RecordGetInfo");
            BASS_RecordGetInputName = Load<BASS_RecordGetInputNameDelegate>("BASS_RecordGetInputName");
            BASS_RecordSetInput = Load<BASS_RecordSetInputDelegate>("BASS_RecordSetInput");
            BASS_RecordGetInput = Load<BASS_RecordGetInputDelegate>("BASS_RecordGetInput");
            BASS_RecordStart = Load<BASS_RecordStartDelegate>("BASS_RecordStart");
            BASS_ChannelBytes2Seconds = Load<BASS_ChannelBytes2SecondsDelegate>("BASS_ChannelBytes2Seconds");
            BASS_ChannelSeconds2Bytes = Load<BASS_ChannelSeconds2BytesDelegate>("BASS_ChannelSeconds2Bytes");
            BASS_ChannelGetDevice = Load<BASS_ChannelGetDeviceDelegate>("BASS_ChannelGetDevice");
            BASS_ChannelSetDevice = Load<BASS_ChannelSetDeviceDelegate>("BASS_ChannelSetDevice");
            BASS_ChannelIsActive = Load<BASS_ChannelIsActiveDelegate>("BASS_ChannelIsActive");
            BASS_ChannelGetInfo = Load<BASS_ChannelGetInfoDelegate>("BASS_ChannelGetInfo");
            BASS_ChannelGetTags = Load<BASS_ChannelGetTagsDelegate>("BASS_ChannelGetTags");
            BASS_ChannelFlags = Load<BASS_ChannelFlagsDelegate>("BASS_ChannelFlags");
            BASS_ChannelUpdate = Load<BASS_ChannelUpdateDelegate>("BASS_ChannelUpdate");
            BASS_ChannelLock = Load<BASS_ChannelLockDelegate>("BASS_ChannelLock");
            BASS_ChannelPlay = Load<BASS_ChannelPlayDelegate>("BASS_ChannelPlay");
            BASS_ChannelStop = Load<BASS_ChannelStopDelegate>("BASS_ChannelStop");
            BASS_ChannelPause = Load<BASS_ChannelPauseDelegate>("BASS_ChannelPause");
            BASS_ChannelSetAttribute = Load<BASS_ChannelSetAttributeDelegate>("BASS_ChannelSetAttribute");
            BASS_ChannelGetAttribute = Load<BASS_ChannelGetAttributeDelegate>("BASS_ChannelGetAttribute");
            BASS_ChannelSlideAttribute = Load<BASS_ChannelSlideAttributeDelegate>("BASS_ChannelSlideAttribute");
            BASS_ChannelIsSliding = Load<BASS_ChannelIsSlidingDelegate>("BASS_ChannelIsSliding");
            BASS_ChannelSet3DAttributes = Load<BASS_ChannelSet3DAttributesDelegate>("BASS_ChannelSet3DAttributes");
            BASS_ChannelGet3DAttributes = Load<BASS_ChannelGet3DAttributesDelegate>("BASS_ChannelGet3DAttributes");
            BASS_ChannelSet3DPosition = Load<BASS_ChannelSet3DPositionDelegate>("BASS_ChannelSet3DPosition");
            BASS_ChannelGet3DPosition = Load<BASS_ChannelGet3DPositionDelegate>("BASS_ChannelGet3DPosition");
            BASS_ChannelGetLength = Load<BASS_ChannelGetLengthDelegate>("BASS_ChannelGetLength");
            BASS_ChannelSetPosition = Load<BASS_ChannelSetPositionDelegate>("BASS_ChannelSetPosition");
            BASS_ChannelGetPosition = Load<BASS_ChannelGetPositionDelegate>("BASS_ChannelGetPosition");
            BASS_ChannelGetLevel = Load<BASS_ChannelGetLevelDelegate>("BASS_ChannelGetLevel");
            BASS_ChannelGetData = Load<BASS_ChannelGetDataDelegate>("BASS_ChannelGetData");
            BASS_ChannelSetSync = Load<BASS_ChannelSetSyncDelegate>("BASS_ChannelSetSync");
            BASS_ChannelRemoveSync = Load<BASS_ChannelRemoveSyncDelegate>("BASS_ChannelRemoveSync");
            BASS_ChannelSetDSP = Load<BASS_ChannelSetDSPDelegate>("BASS_ChannelSetDSP");
            BASS_ChannelRemoveDSP = Load<BASS_ChannelRemoveDSPDelegate>("BASS_ChannelRemoveDSP");
            BASS_ChannelSetLink = Load<BASS_ChannelSetLinkDelegate>("BASS_ChannelSetLink");
            BASS_ChannelRemoveLink = Load<BASS_ChannelRemoveLinkDelegate>("BASS_ChannelRemoveLink");
            BASS_ChannelSetFX = Load<BASS_ChannelSetFXDelegate>("BASS_ChannelSetFX");
            BASS_ChannelRemoveFX = Load<BASS_ChannelRemoveFXDelegate>("BASS_ChannelRemoveFX");
            BASS_FXSetParameters = Load<BASS_FXSetParametersDelegate>("BASS_FXSetParameters");
            BASS_FXGetParameters = Load<BASS_FXGetParametersDelegate>("BASS_FXGetParameters");
            BASS_FXReset = Load<BASS_FXResetDelegate>("BASS_FXReset");
            InitializeBassDLLOK = true;
            return true;
        }
        catch (DllNotFoundException)
        {
            ReleaseLibrary();
            return false;
        }
        catch (EntryPointNotFoundException)
        {
            ReleaseLibrary();
            return false;
        }
        catch (BadImageFormatException)
        {
            ReleaseLibrary();
            return false;
        }
    }

    private static void ReleaseLibrary()
    {
        BASS_SetConfig = null;
        BASS_GetConfig = null;
        BASS_SetConfigPtr = null;
        BASS_GetConfigPtr = null;
        BASS_GetVersion = null;
        BASS_ErrorGetCode = null;
        BASS_GetDeviceInfo = null;
        BASS_Init = null;
        BASS_SetDevice = null;
        BASS_GetDevice = null;
        BASS_Free = null;
        BASS_GetDSoundObject = null;
        BASS_GetInfo = null;
        BASS_Update = null;
        BASS_GetCPU = null;
        BASS_Start = null;
        BASS_Stop = null;
        BASS_Pause = null;
        BASS_SetVolume = null;
        BASS_GetVolume = null;
        BASS_PluginLoad = null;
        BASS_PluginFree = null;
        BASS_PluginGetInfo = null;
        BASS_Set3DFactors = null;
        BASS_Get3DFactors = null;
        BASS_Set3DPosition = null;
        BASS_Get3DPosition = null;
        BASS_Apply3D = null;
        BASS_SetEAXParameters = null;
        BASS_GetEAXParameters = null;
        BASS_MusicLoad = null;
        BASS_MusicFree = null;
        BASS_SampleLoad = null;
        BASS_SampleCreate = null;
        BASS_SampleFree = null;
        BASS_SampleSetData = null;
        BASS_SampleGetData = null;
        BASS_SampleGetInfo = null;
        BASS_SampleSetInfo = null;
        BASS_SampleGetChannel = null;
        BASS_SampleGetChannels = null;
        BASS_SampleStop = null;
        BASS_StreamCreate = null;
        BASS_StreamCreateFile = null;
        BASS_StreamCreateURL = null;
        BASS_StreamCreateFileUser = null;
        BASS_StreamFree = null;
        BASS_StreamGetFilePosition = null;
        BASS_StreamPutData = null;
        BASS_StreamPutFileData = null;
        BASS_RecordGetDeviceInfo = null;
        BASS_RecordInit = null;
        BASS_RecordSetDevice = null;
        BASS_RecordGetDevice = null;
        BASS_RecordFree = null;
        BASS_RecordGetInfo = null;
        BASS_RecordGetInputName = null;
        BASS_RecordSetInput = null;
        BASS_RecordGetInput = null;
        BASS_RecordStart = null;
        BASS_ChannelBytes2Seconds = null;
        BASS_ChannelSeconds2Bytes = null;
        BASS_ChannelGetDevice = null;
        BASS_ChannelSetDevice = null;
        BASS_ChannelIsActive = null;
        BASS_ChannelGetInfo = null;
        BASS_ChannelGetTags = null;
        BASS_ChannelFlags = null;
        BASS_ChannelUpdate = null;
        BASS_ChannelLock = null;
        BASS_ChannelPlay = null;
        BASS_ChannelStop = null;
        BASS_ChannelPause = null;
        BASS_ChannelSetAttribute = null;
        BASS_ChannelGetAttribute = null;
        BASS_ChannelSlideAttribute = null;
        BASS_ChannelIsSliding = null;
        BASS_ChannelSet3DAttributes = null;
        BASS_ChannelGet3DAttributes = null;
        BASS_ChannelSet3DPosition = null;
        BASS_ChannelGet3DPosition = null;
        BASS_ChannelGetLength = null;
        BASS_ChannelSetPosition = null;
        BASS_ChannelGetPosition = null;
        BASS_ChannelGetLevel = null;
        BASS_ChannelGetData = null;
        BASS_ChannelSetSync = null;
        BASS_ChannelRemoveSync = null;
        BASS_ChannelSetDSP = null;
        BASS_ChannelRemoveDSP = null;
        BASS_ChannelSetLink = null;
        BASS_ChannelRemoveLink = null;
        BASS_ChannelSetFX = null;
        BASS_ChannelRemoveFX = null;
        BASS_FXSetParameters = null;
        BASS_FXGetParameters = null;
        BASS_FXReset = null;
        InitializeBassDLLOK = false;
        if (_bassHandle != IntPtr.Zero)
        {
            NativeLibrary.Free(_bassHandle);
            _bassHandle = IntPtr.Zero;
        }
    }

    public static void FinalizeBassDLL()
    {
        if (_bassHandle != IntPtr.Zero)
        {
            try { BASS_Stop?.Invoke(); } catch { /* Native library shutdown is best-effort, matching Delphi finalization. */ }
            try { BASS_Free?.Invoke(); } catch { /* Native library shutdown is best-effort, matching Delphi finalization. */ }
        }
        ReleaseLibrary();
    }

    public static uint BASS_SPEAKER_N(uint n) => unchecked(n << 24);

    public static bool BASS_SetEAXPreset(int env)
    {
        var set = BASS_SetEAXParameters;
        if (set is null) return false;
        return env switch
        {
            0 => set(0, 0.5f, 1.493f, 0.5f),
            1 => set(1, 0.25f, 0.1f, 0f),
            2 => set(2, 0.417f, 0.4f, 0.666f),
            3 => set(3, 0.653f, 1.499f, 0.166f),
            4 => set(4, 0.208f, 0.478f, 0f),
            5 => set(5, 0.5f, 2.309f, 0.888f),
            6 => set(6, 0.403f, 4.279f, 0.5f),
            7 => set(7, 0.5f, 3.961f, 0.5f),
            8 => set(8, 0.5f, 2.886f, 1.304f),
            9 => set(9, 0.361f, 7.284f, 0.332f),
            10 => set(10, 0.5f, 10f, 0.3f),
            11 => set(11, 0.153f, 0.259f, 2f),
            12 => set(12, 0.361f, 1.493f, 0f),
            13 => set(13, 0.444f, 2.697f, 0.638f),
            14 => set(14, 0.25f, 1.752f, 0.776f),
            15 => set(15, 0.111f, 3.145f, 0.472f),
            16 => set(16, 0.111f, 2.767f, 0.224f),
            17 => set(17, 0.194f, 7.841f, 0.472f),
            18 => set(18, 1f, 1.499f, 0.5f),
            19 => set(19, 0.097f, 2.767f, 0.224f),
            20 => set(20, 0.208f, 1.652f, 1.5f),
            21 => set(21, 0.652f, 2.886f, 0.25f),
            22 => set(22, 1f, 1.499f, 0f),
            23 => set(23, 0.875f, 8.392f, 1.388f),
            24 => set(24, 0.139f, 17.234f, 0.666f),
            25 => set(25, 0.486f, 7.563f, 0.806f),
            _ => false
        };
    }

    static Bass() => InitializeBassDLL();
}
