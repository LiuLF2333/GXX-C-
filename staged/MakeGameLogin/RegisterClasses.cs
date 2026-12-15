namespace GameOfGeeM2.CSharp.MakeGameLogin;

/// <summary>Origin group in the Delphi DFM runtime class registration contract.</summary>
public enum RuntimeClassGroup
{
    Vcl,
    Raize,
    Jvcl,
    VirtualTreesAndOther
}

/// <summary>
/// Metadata for a Delphi class explicitly passed to RegisterClass in
/// MakeGameLogin/DelphiSource/RegisterClasses.pas. These are names only: the
/// Delphi VCL/third-party classes are not .NET types and are deliberately not
/// represented by fabricated C# controls.
/// </summary>
public sealed record RuntimeClassRegistration(string DelphiClassName, RuntimeClassGroup Group);

/// <summary>
/// Describes the legacy DFM reader's class-name registration requirements.
/// This metadata does not perform Delphi RegisterClass or substitute for VCL.
/// </summary>
public static class RegisterClasses
{
    private static readonly RuntimeClassRegistration[] Registrations = new[]
    {
        // Standard VCL classes.
        Vcl("TImageList", "TButton", "TComboBox", "TEdit", "TGroupBox", "TLabel", "TListBox", "TMemo",
            "TRadioButton", "TBevel", "TImage", "TPanel", "TRadioGroup", "TShape", "TSplitter", "TTimer",
            "TListView", "TPageControl", "TProgressBar", "TStatusBar", "TTabSheet", "TTrackBar", "TTreeView",
            "TStringGrid", "TColorDialog", "TOpenDialog", "TSaveDialog", "TOpenPictureDialog", "TSavePictureDialog",
            "TMenuItem", "TPopupMenu", "TScrollBox", "TSpinEdit", "TXPManifest"),

        // Raize components.
        Raize("TRzEdit", "TRzColorEdit", "TRzNumericEdit", "TRzHotKeyEdit", "TRzButtonEdit", "TRzButtonPair",
            "TRzCheckGroup", "TRzCheckBox", "TRzPageControl", "TRzBmpButton", "TRzSelectFolderDialog"),

        // JVCL components.
        Jvcl("TJvDesignPanel", "TJvInspector", "TJvSplitter", "TJvCaptionPanel"),

        // VirtualTrees and project-specific/other registered controls.
        Other("TVirtualStringTree", "TSpinEditEx", "TBmpProgressBar", "TColorIndexEdit", "TPaintPanel",
            "TPictureButton", "THtmlLabel", "TVCLZip")
    }.SelectMany(group => group).ToArray();

    /// <summary>Ordered metadata matching the 57 active RegisterClass calls.</summary>
    public static IReadOnlyList<RuntimeClassRegistration> RequiredClasses { get; } = Array.AsReadOnly(Registrations);

    /// <summary>Returns the registration metadata for a Delphi class name, ignoring case.</summary>
    public static RuntimeClassRegistration? Find(string? delphiClassName) =>
        Registrations.FirstOrDefault(item => string.Equals(item.DelphiClassName, delphiClassName, StringComparison.OrdinalIgnoreCase));

    /// <summary>Returns the names needed to audit the legacy DFM class references.</summary>
    public static IReadOnlyList<string> GetRequiredClassNames() =>
        Array.AsReadOnly(Registrations.Select(item => item.DelphiClassName).ToArray());

    private static RuntimeClassRegistration[] Vcl(params string[] names) => Create(RuntimeClassGroup.Vcl, names);
    private static RuntimeClassRegistration[] Raize(params string[] names) => Create(RuntimeClassGroup.Raize, names);
    private static RuntimeClassRegistration[] Jvcl(params string[] names) => Create(RuntimeClassGroup.Jvcl, names);
    private static RuntimeClassRegistration[] Other(params string[] names) => Create(RuntimeClassGroup.VirtualTreesAndOther, names);

    private static RuntimeClassRegistration[] Create(RuntimeClassGroup group, IEnumerable<string> names) =>
        names.Select(name => new RuntimeClassRegistration(name, group)).ToArray();

    static RegisterClasses()
    {
        string[] names = Registrations.Select(item => item.DelphiClassName).ToArray();
        if (names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Length)
            throw new InvalidOperationException("The Delphi DFM registration metadata contains duplicate class names.");
    }
}
