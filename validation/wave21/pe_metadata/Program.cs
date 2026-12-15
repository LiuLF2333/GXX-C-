using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", ".."));
var release = Path.Combine(root, "bin", "Release", "net10.0-windows");
var candidates = new[]
{
    "GameOfGeeM2.CSharpPort.Foundation.dll",
    "GameCenter.Port.dll",
    "DBServer.Setting.Port.dll",
    "GameOfGeeM2.CSharpPort.LoginSrv.dll"
};

var checkedCount = 0;
foreach (var name in candidates)
{
    var path = Path.Combine(release, name);
    Check(File.Exists(path), $"expected Release artifact is missing: {name}");
    Check(!name.Contains("ClientBass", StringComparison.OrdinalIgnoreCase), "BASS artifact entered the validation set");
    Check(!name.Contains("ProjectAudit", StringComparison.OrdinalIgnoreCase), "quarantined checker entered the validation set");

    using var stream = File.OpenRead(path);
    using var pe = new PEReader(stream);
    Check(pe.HasMetadata, $"{name} has no CLR metadata");
    var headers = pe.PEHeaders;
    Check(headers.CoffHeader.Machine is System.Reflection.PortableExecutable.Machine.I386
        or System.Reflection.PortableExecutable.Machine.Amd64
        or System.Reflection.PortableExecutable.Machine.Arm64,
        $"{name} has an unsupported machine type");
    var metadata = pe.GetMetadataReader();
    Check(metadata.IsAssembly, $"{name} is not a managed assembly");
    var assembly = metadata.GetAssemblyDefinition();
    var assemblyName = metadata.GetString(assembly.Name);
    Check(!string.IsNullOrWhiteSpace(assemblyName), $"{name} has no assembly name");

    // A normal Release build carries a CodeView entry and a sibling PDB. This is
    // a read-only provenance check; it never loads or executes the assembly.
    var hasCodeView = pe.ReadDebugDirectory().Any(entry =>
        entry.Type == DebugDirectoryEntryType.CodeView);
    Check(hasCodeView, $"{name} has no CodeView debug provenance");
    Check(File.Exists(Path.ChangeExtension(path, ".pdb")), $"{name} has no sibling PDB");

    // ObfuscationAttribute is an explicit signal that an obfuscator was applied.
    // Do not reject ordinary compiler-generated attributes or inspect executable code.
    var hasObfuscationAttribute = assembly.GetCustomAttributes().Any(handle =>
    {
        var attribute = metadata.GetCustomAttribute(handle);
        EntityHandle ctor = attribute.Constructor;
        StringHandle? typeName = null;
        if (ctor.Kind == HandleKind.MemberReference)
        {
            var member = metadata.GetMemberReference((MemberReferenceHandle)ctor);
            if (member.Parent.Kind == HandleKind.TypeReference)
            {
                var type = metadata.GetTypeReference((TypeReferenceHandle)member.Parent);
                typeName = type.Name;
            }
        }
        return typeName.HasValue && metadata.GetString(typeName.Value) == "ObfuscationAttribute";
    });
    Check(!hasObfuscationAttribute, $"{name} declares ObfuscationAttribute");

    Check(headers.CorHeader is not null, $"{name} has no CLR header");
    Check(!headers.CorHeader!.Flags.HasFlag(CorFlags.StrongNameSigned),
        $"{name} claims strong-name signing, but the staged projects have no signing-key configuration");
    checkedCount++;
}

Console.WriteLine($"PE metadata checks passed for {checkedCount} non-BASS Release artifacts.");
