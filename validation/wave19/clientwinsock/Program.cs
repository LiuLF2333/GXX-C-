using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using GameOfGeeM2.CSharp.ClientHge;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

string pascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "WinSock2.pas"));
Check(pascal.Contains("implementation", StringComparison.OrdinalIgnoreCase),
    "the API source fixture is the Client-HGE WinSock2 unit");

(string Name, Type ReturnType, Type[] Parameters)[] additions =
[
    ("getpeername", typeof(int), [typeof(IntPtr), typeof(IntPtr), typeof(int).MakeByRefType()]),
    ("getsockname", typeof(int), [typeof(IntPtr), typeof(IntPtr), typeof(int).MakeByRefType()]),
    ("getsockopt", typeof(int), [typeof(IntPtr), typeof(int), typeof(int), typeof(IntPtr), typeof(int).MakeByRefType()]),
    ("setsockopt", typeof(int), [typeof(IntPtr), typeof(int), typeof(int), typeof(IntPtr), typeof(int)]),
    ("select", typeof(int), [typeof(int), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr)]),
    ("recvfrom", typeof(int), [typeof(IntPtr), typeof(byte[]), typeof(int), typeof(int), typeof(IntPtr), typeof(int).MakeByRefType()]),
    ("sendto", typeof(int), [typeof(IntPtr), typeof(byte[]), typeof(int), typeof(int), typeof(IntPtr), typeof(int)]),
    ("inet_addr", typeof(uint), [typeof(string)]),
    ("inet_ntoa", typeof(IntPtr), [typeof(uint)]),
    ("gethostbyname", typeof(IntPtr), [typeof(string)]),
    ("gethostname", typeof(int), [typeof(byte[]), typeof(int)]),
    ("WSAAsyncSelect", typeof(int), [typeof(IntPtr), typeof(IntPtr), typeof(uint), typeof(int)])
];

foreach (var item in additions)
{
    string escaped = Regex.Escape(item.Name);
    Check(Regex.IsMatch(pascal,
            $@"(?is)function\s+{escaped}\b.*?external\s+WINSOCK2_DLL\s+name\s+'{escaped}'"),
        $"Delphi source exports {item.Name}");
    MethodInfo method = typeof(WinSock2).GetMethod(item.Name, BindingFlags.Public | BindingFlags.Static)
        ?? throw new InvalidOperationException("Missing managed import: " + item.Name);
    Check(method.ReturnType == item.ReturnType && method.GetParameters().Select(p => p.ParameterType).SequenceEqual(item.Parameters),
        $"managed signature for {item.Name}");
    var import = method.GetCustomAttribute<DllImportAttribute>();
    Check(import is not null && import.Value == WinSock2.WINSOCK2_DLL && import.ExactSpelling,
        $"{item.Name} maps directly to ws2_32.dll without name mangling");
    Check(string.Equals(import!.EntryPoint ?? item.Name, item.Name, StringComparison.Ordinal),
        $"{item.Name} binds to the same export name as Delphi");
}

Console.WriteLine("Client-HGE WinSock2 synchronous socket import checks passed.");
